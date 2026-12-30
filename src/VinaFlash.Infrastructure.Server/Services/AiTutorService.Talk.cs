using System.Diagnostics;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using VinaFlash.Application.AiTutor;
using VinaFlash.Application.Characters;
using VinaFlash.Application.Common;
using VinaFlash.Application.Learner;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Features;

namespace VinaFlash.Infrastructure.Server.Services;

/// <summary>Một lượt trò chuyện: kiểm tra, gọi AI, lọc, lưu. Cách cũ trả cả câu, cách mới trả từng phần.</summary>
public sealed partial class AiTutorService
{
    private const string Busy = "AI_BUSY";
    private const string BusyMessage = "Câu trước còn đang trả lời. Bạn đợi một chút nhé.";
    private static readonly TimeSpan ResumeWithin = TimeSpan.FromHours(2);

    /// <param name="Care">Người học đang rất buồn: đáp bằng lời viết sẵn, không gọi AI.</param>
    /// <param name="Replay">Câu này đã được trả lời từ lần gửi trước.</param>
    private sealed record Turn(AiTutorSession Session, string Text, bool Voice, string? Key, bool Mixed, bool Care, AiTutorUsageLog? Usage, DateOnly Today,
        AiTutorProviderRequest? Ask = null, (AiTutorMessage User, AiTutorMessage Reply)? Replay = null);

    private static bool IsBong(AiTutorSession session) => session.ScenarioCode == BongPersona.Code;

    private decimal CostOf(AiTutorProviderResponse reply) => reply.ProviderName is FakeAiTutorProvider.Name or VinaFlashName
        ? 0m
        : AiTutorPolicyAndGuardEngine.EstimateCostUsd(reply.PromptTokens, reply.CompletionTokens, _options.PriceInPerMillion, _options.PriceOutPerMillion);

    private const string VinaFlashName = "VinaFlash";

    /// <summary>Mở sẵn đường tới Google trong lúc người học còn đang gõ. Hỏng thì thôi.</summary>
    private void Warm() => _ = Task.Run(async () =>
    {
        try
        {
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(8));
            await _provider.WarmAsync(limit.Token);
        }
        catch
        {
            // Lượt đầu tự bắt tay lấy
        }
    });

    /// <summary>
    /// Mở lại màn Bông thì nói tiếp cuộc đang dở. Người chỉ có cuộc thử thì cả ngày là một cuộc, để không mất cuộc thử vì lỡ thoát ra.
    /// </summary>
    private async Task<AiTutorSession?> ResumeAsync(Guid userId, Access access, bool fresh, CancellationToken ct)
    {
        var now = _clock.UtcNow;
        var dayAgo = now.AddDays(-1);
        var last = await _db.AiTutorSessions.Include(s => s.Messages.OrderBy(m => m.CreatedAt)).AsNoTracking()
            .Where(s => s.UserId == userId && s.ScenarioCode == BongPersona.Code && s.CreatedAt > dayAgo)
            .OrderByDescending(s => s.CreatedAt).FirstOrDefaultAsync(ct);
        if (last is null) return null;
        if (last.TurnCount == 0) return last;
        return !access.Everything || !fresh && last.UpdatedAt > now - ResumeWithin ? last : null;
    }

    private async Task<string?> LevelAsync(Guid userId, CancellationToken ct) =>
        (await _db.ProficiencySnapshots.AsNoTracking().Where(p => p.UserId == userId).OrderByDescending(p => p.RecordedAtUtc)
            .Select(p => (CefrLevel?)p.EstimatedCefr).FirstOrDefaultAsync(ct))?.ToString();

    /// <summary>Bài đang học, từ sắp quên, lỗi hay gặp. Giữ vài phút vì trong một cuộc trò chuyện chúng gần như không đổi.</summary>
    private async Task<BongLearner> LearnerAsync(Guid userId, CancellationToken ct)
    {
        var known = await _cache.GetOrCreateAsync($"bong:{userId:N}", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
            entry.Size = 1;
            var lesson = await _db.LessonAttempts.AsNoTracking().Where(a => a.UserId == userId).OrderByDescending(a => a.CompletedAt).Select(a => a.Lesson!.Title).FirstOrDefaultAsync(ct);
            var words = await _db.Cards.AsNoTracking().Where(c => c.Deck!.UserId == userId && c.NextReviewAt != null).OrderBy(c => c.NextReviewAt).Select(c => c.FrontText).Take(BongPersona.MaxWords * 2).ToListAsync(ct);
            var topics = await _db.UserMistakes.AsNoTracking().Where(m => m.UserId == userId && !m.IsResolved).OrderByDescending(m => m.LastWrongAtUtc).Select(m => m.Topic).Take(30).ToListAsync(ct);
            return new BongLearner(lesson,
                [.. words.Where(Harmless).Distinct(StringComparer.OrdinalIgnoreCase).Take(BongPersona.MaxWords)],
                [.. topics.Where(Harmless).Distinct(StringComparer.OrdinalIgnoreCase).Take(BongPersona.MaxMistakes)]);
        }) ?? new BongLearner();

        bool on = await MemoryIsOnAsync(userId, ct);
        return known with { CanKeep = on, Memories = on ? [.. (await MemoriesAsync(userId, ct)).Select(m => m.Text)] : [] };

        // Mặt trước của thẻ do người học tự gõ, có thể là bất cứ gì
        static bool Harmless(string? text) => !string.IsNullOrWhiteSpace(text) && text.Length <= 60 && AiTutorPolicyAndGuardEngine.ModerateInput(text).Outcome == AiModerationOutcome.Allowed;
    }

    private async Task<Result<Turn>> PrepareAsync(Guid userId, Guid sessionId, SendAiTutorMessageRequest request, CancellationToken ct)
    {
        static Result<Turn> Fail(string code, string message) => Result<Turn>.Failure(code, message);

        var flags = await ReadFlagsAsync(ct);
        if (await BlockedAsync(userId, flags, false, ct) is { } blocked) return Fail(blocked.Code, blocked.Message);
        if (await NotAllowedAsync(userId, ct) is { } denied) return Fail(denied.Code, denied.Message);

        var session = await _db.AiTutorSessions.Include(s => s.Messages.OrderBy(m => m.CreatedAt)).FirstOrDefaultAsync(s => s.Id == sessionId && s.UserId == userId, ct);
        if (session is null) return Fail("SESSION_NOT_FOUND", "Không tìm thấy phiên hội thoại.");

        var today = DateOnly.FromDateTime(_clock.UtcNow);
        // Gửi lại cùng một mã thì trả câu cũ: không trừ lượt lần hai, không gọi AI lần hai
        if (!string.IsNullOrWhiteSpace(request.ClientIdempotencyKey)
            && session.Messages.FirstOrDefault(m => m.Role == AiTutorRole.User && m.ClientIdempotencyKey == request.ClientIdempotencyKey) is { } sent
            && session.Messages.Where(m => m.Role == AiTutorRole.Assistant && m.CreatedAt >= sent.CreatedAt).MinBy(m => m.CreatedAt) is { } answered)
        {
            return Result<Turn>.Success(new Turn(session, sent.Content, sent.UsedVoiceInput, sent.ClientIdempotencyKey, false, false, null, today, Replay: (sent, answered)));
        }

        string raw = (request.Message ?? string.Empty).Trim();
        bool care = raw.Length is > 0 and <= AiTutorPolicyAndGuardEngine.MaxUserMessageLength && BongPersona.NeedsCare(raw);
        var usage = await _db.AiTutorUsageLogs.FirstOrDefaultAsync(u => u.UserId == userId && u.UsageDateUtc == today, ct);
        // Người đang cần được lắng nghe thì không bị chặn vì hết lượt hay chưa mua gói
        if (care) return Result<Turn>.Success(new Turn(session, raw, request.UsedVoiceInput, request.ClientIdempotencyKey, false, true, usage, today));

        var input = AiTutorPolicyAndGuardEngine.ModerateInput(raw);
        if (input.Outcome != AiModerationOutcome.Allowed)
        {
            return Fail(input.Outcome == AiModerationOutcome.BlockedSensitivePii ? "MODERATION_PII_BLOCKED" : "MODERATION_INPUT_BLOCKED", input.ReasonVi ?? "Nội dung không phù hợp.");
        }

        var access = await AccessAsync(userId, flags, ct);
        if (!await CanChatAsync(userId, access, session, ct)) return Fail(PlanRequired, PlanMessage);
        if (await OverLimitAsync(usage, access, flags, today, ct) is { } over) return Fail(over.Code, over.Message);

        // Bí thì chen tiếng Việt: chỉ khi gõ, vì bộ nhận giọng tiếng Anh không nghe được câu trộn
        bool mixed = !request.UsedVoiceInput && MixedText.HasVietnamese(input.SanitizedText) && await _features.IsOnAsync(LearnerFeatures.MixedChat, userId, ct);
        var member = Cast.All.FirstOrDefault(c => c.Name == session.PersonaName);
        var scenario = AiTutorPolicyAndGuardEngine.WithCharacter(AiTutorPolicyAndGuardEngine.FindScenario(session.ScenarioCode) ?? AiTutorPolicyAndGuardEngine.GetScenarios()[0], member);
        string prompt = IsBong(session)
            ? BongPersona.BuildPrompt(session.CefrLevel, await LearnerAsync(userId, ct), mixed)
            : AiTutorPolicyAndGuardEngine.BuildSafeSystemPrompt(scenario, session.CefrLevel, member, mixed);
        var history = session.Messages.OrderBy(m => m.CreatedAt).TakeLast(10)
            .Select(m => new AiTutorConversationTurn(m.Role, m.Role == AiTutorRole.Assistant ? TutorReplyReader.Written(m.Content, ReadNotes(m.GentleCorrectionJson)) : m.Content)).ToList();
        return Result<Turn>.Success(new Turn(session, input.SanitizedText, request.UsedVoiceInput, request.ClientIdempotencyKey, mixed, false, usage, today,
            new AiTutorProviderRequest(prompt, scenario, session.CefrLevel, history, input.SanitizedText)));
    }

    public async Task<Result<AiTutorTurnResponse>> SendMessageAsync(Guid userId, Guid sessionId, SendAiTutorMessageRequest request, CancellationToken ct = default)
    {
        using var pass = await _gate.EnterAsync(userId, ct);
        if (pass is null) return Result<AiTutorTurnResponse>.Failure(Busy, BusyMessage);
        var prepared = await PrepareAsync(userId, sessionId, request, ct);
        if (!prepared.IsSuccess) return Result<AiTutorTurnResponse>.Failure(prepared.ErrorCode!, prepared.ErrorMessage!);
        var turn = prepared.Value!;
        if (turn.Replay is not null) return Result<AiTutorTurnResponse>.Success(await ReplayAsync(userId, turn, ct));

        var reply = turn.Care ? CareReply() : await _provider.GenerateReplyAsync(turn.Ask!, ct);
        if (!reply.IsSuccess) return Result<AiTutorTurnResponse>.Failure(reply.ErrorCode ?? "AI_PROVIDER_ERROR", reply.ErrorMessage ?? "Dịch vụ AI tạm thời gián đoạn. Lượt của bạn chưa bị trừ.");

        var read = new TutorReplyReader();
        var got = new TutorReplyCollector();
        foreach (var piece in read.Feed(reply.ReplyEn).Concat(read.End())) got.Add(piece);
        string spoken = AiTutorPolicyAndGuardEngine.ModerateOutput(string.Join(" ", got.Said)).SanitizedText;
        return Result<AiTutorTurnResponse>.Success(await SaveAsync(userId, turn, reply, spoken, got, charge: !turn.Care, ct));
    }

    private static AiTutorProviderResponse CareReply() =>
        new(true, $"FACE: {BongPersona.CareFace}\nREPLY: {BongPersona.CareEn}\nVI: {BongPersona.CareVi}", null, 0, 0, VinaFlashName);

    private async Task<AiTutorTurnResponse> ReplayAsync(Guid userId, Turn turn, CancellationToken ct)
    {
        var (user, reply) = turn.Replay!.Value;
        var fix = ReadNotes(reply.GentleCorrectionJson)?.Correction;
        return new AiTutorTurnResponse(MapSession(turn.Session), MapMessage(user), MapMessage(reply), fix,
            fix is null ? null : AiTutorPolicyAndGuardEngine.BuildPracticeDrillFromCorrection(fix), await GetQuotaAsync(userId, ct));
    }

    private async Task<AiTutorTurnResponse> SaveAsync(Guid userId, Turn turn, AiTutorProviderResponse reply, string spoken, TutorReplyCollector got, bool charge, CancellationToken ct)
    {
        var notes = got.Notes;
        if (reply.GentleCorrection is { } own)
        {
            notes = notes with { OriginalPhrase = own.OriginalPhrase, SuggestedPhrase = own.SuggestedPhrase, ExplanationVi = own.ExplanationVi, GrammarTipVi = own.GrammarTipVi };
        }

        var now = _clock.UtcNow;
        decimal cost = CostOf(reply);
        var userMsg = new AiTutorMessage
        {
            SessionId = turn.Session.Id, Role = AiTutorRole.User, Content = turn.Text, UsedVoiceInput = turn.Voice,
            ProviderName = reply.ProviderName, ClientIdempotencyKey = turn.Key, CreatedAt = now, UpdatedAt = now
        };
        var assistantMsg = new AiTutorMessage
        {
            SessionId = turn.Session.Id, Role = AiTutorRole.Assistant, Content = spoken.Length > 2000 ? spoken[..2000] : spoken,
            GentleCorrectionJson = notes.IsEmpty ? null : JsonSerializer.Serialize(notes, JsonOpts),
            PromptTokens = reply.PromptTokens, CompletionTokens = reply.CompletionTokens, EstimatedCostUsd = cost, ProviderName = reply.ProviderName,
            CreatedAt = now.AddMilliseconds(10), UpdatedAt = now.AddMilliseconds(10)
        };

        // EF tự nối hai tin vào session.Messages; thêm tay nữa là câu trả về bị lặp đôi
        _db.AiTutorMessages.Add(userMsg);
        _db.AiTutorMessages.Add(assistantMsg);
        turn.Session.TurnCount += 1;
        turn.Session.EstimatedCostUsd += cost;
        turn.Session.MarkUpdated(now);
        if (charge) Charge(userId, turn.Usage, turn.Today, reply, cost, now);
        if (IsBong(turn.Session) && !turn.Care) await RememberAsync(userId, got, now, ct);
        await _db.SaveChangesAsync(ct);

        var drill = !turn.Mixed && notes.Correction is { } fix ? AiTutorPolicyAndGuardEngine.BuildPracticeDrillFromCorrection(fix) : null;
        return new AiTutorTurnResponse(MapSession(turn.Session), MapMessage(userMsg), MapMessage(assistantMsg), notes.Correction, drill, await GetQuotaAsync(userId, ct));
    }

    /// <summary>Nhận chữ của AI, tách ra từng mẩu, lọc rồi đưa đi ngay.</summary>
    private sealed class Mouth(Func<AiTutorStreamEvent, Task> send, Func<Task<bool>> isKilled, Func<int> elapsed) : IAiTextSink
    {
        private TutorReplyReader _reader = new();
        private bool _faceSent;
        public TutorReplyCollector Got { get; private set; } = new();
        public List<string> Shown { get; } = [];
        public int FirstSayMs { get; private set; }
        public bool HasShown => Shown.Count > 0;
        public bool IsStopped { get; private set; }
        public bool IsKilled { get; private set; }

        public async Task TextAsync(string text)
        {
            foreach (var piece in _reader.Feed(text)) await TakeAsync(piece);
        }

        public async Task EndAsync()
        {
            foreach (var piece in _reader.End()) await TakeAsync(piece);
        }

        public void Restart()
        {
            _reader = new TutorReplyReader();
            Got = new TutorReplyCollector();
        }

        private async Task TakeAsync(TutorPiece piece)
        {
            if (IsStopped) return;
            string text = piece.Text;
            if (piece.Part == TutorPart.Say)
            {
                // Quản trị viên tắt khẩn cấp giữa câu thì câu kế tiếp không ra nữa
                if (HasShown && await isKilled())
                {
                    IsStopped = IsKilled = true;
                    return;
                }

                var check = AiTutorPolicyAndGuardEngine.ModerateOutput(text);
                if (check.Outcome != AiModerationOutcome.Allowed)
                {
                    IsStopped = true;
                    if (HasShown) return;
                    text = "Let's talk about something else. What did you do today?";
                    Got = new TutorReplyCollector();
                    Got.Add(new TutorPiece(TutorPart.Meaning, "Mình nói chuyện khác nhé. Hôm nay bạn đã làm gì?"));
                }
                else text = check.SanitizedText;
            }

            var before = Got.Notes;
            if (!Got.Add(piece with { Text = text })) return;
            switch (piece.Part)
            {
                case TutorPart.Face:
                    await FaceAsync();
                    break;
                case TutorPart.Say:
                    if (!_faceSent) await FaceAsync();
                    await send(new AiTutorStreamEvent(AiTutorStreamEvent.Say, text, Shown.Count));
                    Shown.Add(text);
                    if (Shown.Count == 1) FirstSayMs = elapsed();
                    if (IsStopped) await send(new AiTutorStreamEvent(AiTutorStreamEvent.Meaning, Got.Notes.MeaningVi));
                    break;
                case TutorPart.Meaning:
                    await send(new AiTutorStreamEvent(AiTutorStreamEvent.Meaning, Got.Notes.MeaningVi));
                    break;
                case TutorPart.Fix:
                    await send(new AiTutorStreamEvent(AiTutorStreamEvent.FixType, Fix: Got.Notes.Correction));
                    break;
                case TutorPart.Hint:
                    await send(new AiTutorStreamEvent(AiTutorStreamEvent.Hint, text, before.Hints?.Count ?? 0));
                    break;
                case TutorPart.Word:
                    await send(new AiTutorStreamEvent(AiTutorStreamEvent.WordType, Word: Got.Notes.Words![^1]));
                    break;
            }
        }

        private Task FaceAsync()
        {
            _faceSent = true;
            return Got.Face is { } face ? send(new AiTutorStreamEvent(AiTutorStreamEvent.Face, face.Code())) : Task.CompletedTask;
        }
    }

    public async Task<Result<bool>> StreamMessageAsync(Guid userId, Guid sessionId, SendAiTutorMessageRequest request, Func<AiTutorStreamEvent, Task> send, CancellationToken ct = default)
    {
        var watch = Stopwatch.StartNew();
        using var pass = await _gate.EnterAsync(userId, ct);
        if (pass is null) return Result<bool>.Failure(Busy, BusyMessage);
        var prepared = await PrepareAsync(userId, sessionId, request, ct);
        if (!prepared.IsSuccess) return Result<bool>.Failure(prepared.ErrorCode!, prepared.ErrorMessage!);
        var turn = prepared.Value!;
        await send(new AiTutorStreamEvent(AiTutorStreamEvent.Open));

        if (turn.Replay is { } old)
        {
            await RepeatAsync(MapMessage(old.Reply), send);
            await DoneAsync(await ReplayAsync(userId, turn, ct), null);
            return Result<bool>.Success(true);
        }

        var mouth = new Mouth(send, async () => (await ReadFlagsAsync(ct)).IsEmergencyDisabled, () => (int)watch.ElapsedMilliseconds);
        int asked = (int)watch.ElapsedMilliseconds;
        AiTutorProviderResponse reply;
        try
        {
            reply = turn.Care ? CareReply() : await _provider.StreamReplyAsync(turn.Ask!, mouth, ct);
            if (turn.Care)
            {
                await mouth.TextAsync(reply.ReplyEn);
                await mouth.EndAsync();
            }
        }
        catch (Exception ex) when (ct.IsCancellationRequested && ex is OperationCanceledException or IOException)
        {
            // Người học rời đi giữa câu: giữ lại phần họ đã đọc được, để gửi lại cùng mã thì không tốn thêm lượt
            if (mouth.HasShown) await SaveAsync(userId, turn, new AiTutorProviderResponse(true, string.Empty, null, 0, 0, _provider.ProviderName), string.Join(" ", mouth.Shown), mouth.Got, charge: true, CancellationToken.None);
            throw;
        }

        if (!mouth.HasShown)
        {
            await send(new AiTutorStreamEvent(AiTutorStreamEvent.Error, reply.ErrorMessage ?? "AI chưa trả lời được câu này. Bạn thử nói cách khác nhé, lượt này chưa bị trừ.", Code: reply.ErrorCode ?? "AI_PROVIDER_ERROR"));
            return Result<bool>.Success(false);
        }

        // Đứt giữa câu vì AI hay vì tắt khẩn cấp thì lưu phần đã đọc và không trừ lượt
        bool whole = reply.IsSuccess && !mouth.IsKilled;
        var saved = await SaveAsync(userId, turn, reply, string.Join(" ", mouth.Shown), mouth.Got, charge: whole && !turn.Care, CancellationToken.None);
        if (!whole)
        {
            await send(mouth.IsKilled
                ? new AiTutorStreamEvent(AiTutorStreamEvent.Error, "AI Gia sư vừa được tạm dừng. Bạn quay lại sau nhé.", Code: "AI_TUTOR_DISABLED", Turn: Slim(saved))
                : new AiTutorStreamEvent(AiTutorStreamEvent.Error, reply.ErrorMessage, Code: reply.ErrorCode ?? "AI_CUT", Turn: Slim(saved)));
            return Result<bool>.Success(false);
        }

        if (reply.GentleCorrection is not null && saved.Correction is { } late) await send(new AiTutorStreamEvent(AiTutorStreamEvent.FixType, Fix: late));
        await DoneAsync(saved, new AiTurnTimings(asked, asked + reply.FirstTextMs, mouth.FirstSayMs, (int)watch.ElapsedMilliseconds, reply.ProviderName, reply.Tries));
        return Result<bool>.Success(true);

        Task DoneAsync(AiTutorTurnResponse done, AiTurnTimings? timings) => send(new AiTutorStreamEvent(AiTutorStreamEvent.Done, Turn: Slim(done), Timings: timings));
        // App đã có các tin trước, gửi lại cả cuộc trò chuyện chỉ tốn đường truyền
        static AiTutorTurnResponse Slim(AiTutorTurnResponse t) => t with { Session = t.Session with { Messages = [] } };
    }

    private static async Task RepeatAsync(AiTutorMessageDto reply, Func<AiTutorStreamEvent, Task> send)
    {
        if (reply.Face is { } face) await send(new AiTutorStreamEvent(AiTutorStreamEvent.Face, face));
        int i = 0;
        foreach (string sentence in TutorReplyReader.Sentences(reply.Content)) await send(new AiTutorStreamEvent(AiTutorStreamEvent.Say, sentence, i++));
        if (reply.MeaningVi is { } meaning) await send(new AiTutorStreamEvent(AiTutorStreamEvent.Meaning, meaning));
        if (reply.Correction is { } fix) await send(new AiTutorStreamEvent(AiTutorStreamEvent.FixType, Fix: fix));
        i = 0;
        foreach (string hint in reply.Hints ?? []) await send(new AiTutorStreamEvent(AiTutorStreamEvent.Hint, hint, i++));
        foreach (var word in reply.Words ?? []) await send(new AiTutorStreamEvent(AiTutorStreamEvent.WordType, Word: word));
    }

    // --- Trí nhớ của Bông ---

    private async Task<bool> MemoryIsOnAsync(Guid userId, CancellationToken ct) =>
        !await _db.UserPrivacyCompliances.AsNoTracking().AnyAsync(c => c.UserId == userId && c.AiMemoryOff, ct);

    private Task<List<AiMemory>> MemoriesAsync(Guid userId, CancellationToken ct) =>
        _db.AiMemories.AsNoTracking().Where(m => m.UserId == userId).OrderBy(m => m.CreatedAtUtc).ThenBy(m => m.Id).Take(BongPersona.MaxMemories).ToListAsync(ct);

    /// <summary>Ghi điều mới, bỏ điều đã sai. Đầy thì điều cũ nhất nhường chỗ.</summary>
    private async Task RememberAsync(Guid userId, TutorReplyCollector got, DateTime now, CancellationToken ct)
    {
        if (got.Keep.Count == 0 && got.Forget.Count == 0 || !await MemoryIsOnAsync(userId, ct)) return;
        var known = await MemoriesAsync(userId, ct);
        var gone = got.Forget.Where(n => n <= known.Count).Select(n => known[n - 1]).Distinct().ToList();
        var fresh = got.Keep.Select(k => k.Trim()).Where(k => k.Length is > 2 and <= BongPersona.MaxMemoryLength && !MixedText.LostItsMarks(k) && !BongPersona.NeedsCare(k)
            && AiTutorPolicyAndGuardEngine.ModerateInput(k).Outcome == AiModerationOutcome.Allowed
            && known.All(m => !string.Equals(m.Text, k, StringComparison.OrdinalIgnoreCase))).ToList();
        var left = known.Except(gone).ToList();
        gone.AddRange(left.Take(Math.Max(0, left.Count + fresh.Count - BongPersona.MaxMemories)));
        var ids = gone.Select(m => m.Id).ToList();
        if (ids.Count > 0) await _db.AiMemories.Where(m => m.UserId == userId && ids.Contains(m.Id)).ExecuteDeleteAsync(ct);
        for (int i = 0; i < fresh.Count; i++) _db.AiMemories.Add(new AiMemory { UserId = userId, Text = fresh[i], CreatedAtUtc = now.AddMilliseconds(i) });
    }

    public async Task<AiMemoryDto> GetMemoryAsync(Guid userId, CancellationToken ct = default) =>
        new(await MemoryIsOnAsync(userId, ct), BongPersona.MaxMemories, [.. (await MemoriesAsync(userId, ct)).Select(m => new AiMemoryItemDto(m.Id, m.Text, m.CreatedAtUtc))]);

    public Task ForgetAsync(Guid userId, Guid? memoryId, CancellationToken ct = default) =>
        _db.AiMemories.Where(m => m.UserId == userId && (memoryId == null || m.Id == memoryId)).ExecuteDeleteAsync(ct);

    /// <summary>Tắt là xóa luôn những gì đã nhớ, để "tắt hẳn" đúng nghĩa.</summary>
    public async Task SetMemoryAsync(Guid userId, bool isOn, CancellationToken ct = default)
    {
        var row = await _db.UserPrivacyCompliances.FirstOrDefaultAsync(c => c.UserId == userId, ct);
        if (row is null) _db.UserPrivacyCompliances.Add(row = new UserPrivacyCompliance { UserId = userId });
        row.AiMemoryOff = !isOn;
        row.MarkUpdated(_clock.UtcNow);
        await _db.SaveChangesAsync(ct);
        if (!isOn) await ForgetAsync(userId, null, ct);
    }
}
