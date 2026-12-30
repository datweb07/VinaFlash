namespace VinaFlash.Application.AiTutor;

/// <summary>
/// Nhà cung cấp AI Gia sư giả lập (deterministic, 0 chi phí, không gọi mạng) dùng cho phát triển local và kiểm thử tự động.
/// Hỗ trợ mô phỏng lỗi mạng/timeout để kiểm thử khả năng chịu lỗi của luồng hội thoại.
/// </summary>
public sealed class FakeAiTutorProvider : IAiTutor
{
    public const string Name = "FakeAiTutor";

    public string ProviderName => Name;

    /// <summary>
    /// Cho phép test cấu hình mô phỏng lỗi mạng hoặc timeout từ nhà cung cấp AI.
    /// </summary>
    public bool SimulateNetworkFailure { get; set; }

    public string? SimulatedUnsafeOutput { get; set; }

    public Task<AiTutorProviderResponse> GenerateReplyAsync(AiTutorProviderRequest request, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        if (SimulateNetworkFailure)
        {
            return Task.FromResult(new AiTutorProviderResponse(
                IsSuccess: false,
                ReplyEn: string.Empty,
                GentleCorrection: null,
                PromptTokens: 0,
                CompletionTokens: 0,
                ProviderName: ProviderName,
                ErrorCode: "AI_NETWORK_ERROR",
                ErrorMessage: "Không thể kết nối tới dịch vụ AI lúc này. Vui lòng thử lại sau ít phút."));
        }

        if (!string.IsNullOrWhiteSpace(SimulatedUnsafeOutput))
        {
            return Task.FromResult(new AiTutorProviderResponse(
                IsSuccess: true,
                ReplyEn: SimulatedUnsafeOutput,
                GentleCorrection: null,
                PromptTokens: 60,
                CompletionTokens: 20,
                ProviderName: ProviderName));
        }

        var userText = request.LatestUserMessage.Trim();
        var correction = DetectCommonMistake(userText);

        var reply = request.Scenario.Code switch
        {
            "cafe_ordering" => "Great choice! Would you like it hot or iced, and what size do you prefer?",
            "asking_directions" => "Sure! Walk straight for two blocks, then turn left at the traffic light. Would you like me to repeat that?",
            "job_interview" => "That's a solid background! Could you tell me about a challenge you solved recently?",
            "travel_hotel" => "Thank you! I have found your booking. Would you like breakfast included tomorrow morning?",
            "explain" => "Câu này sai ở cách dùng từ. Bạn xem lại đáp án rồi đọc to cả câu một lần nhé.",
            _ => "Nice! Tell me a little more about that in English."
        };

        if (request.Scenario.Code == BongPersona.Code)
        {
            reply = "FACE: excited\nREPLY: That sounds nice! What do you like most about it?\nVI: Nghe hay đấy! Bạn thích điều gì nhất ở nó?\nHINT: I like the color.\nHINT: I like everything.\nWORD: most = nhất";
        }

        // Câu trộn tiếng Việt: trả đúng khuôn mà nhà cung cấp thật được dặn, để thử được cả đường đi
        if (request.SystemPrompt.Contains("THIS TURN:", StringComparison.Ordinal))
        {
            reply = $"REPLY: {reply}\nFIX: {userText} => Can you help me with this box? | Đây là câu trọn vẹn bằng tiếng Anh. | \nWORD: help = giúp\nWORD: box = cái hộp";
            correction = null;
        }

        int promptTokens = Math.Max(40, (request.SystemPrompt.Length + userText.Length) / 4);
        int completionTokens = Math.Max(20, reply.Length / 4);

        return Task.FromResult(new AiTutorProviderResponse(
            IsSuccess: true,
            ReplyEn: reply,
            GentleCorrection: correction,
            PromptTokens: promptTokens,
            CompletionTokens: completionTokens,
            ProviderName: ProviderName));
    }

    private static AiTutorCorrectionDto? DetectCommonMistake(string userText)
    {
        var lower = userText.ToLowerInvariant();

        if (lower.Contains("i want buy", StringComparison.Ordinal))
        {
            return new AiTutorCorrectionDto(
                OriginalPhrase: userText,
                SuggestedPhrase: userText.Replace("want buy", "would like to buy", StringComparison.OrdinalIgnoreCase),
                ExplanationVi: "Sau 'want' cần có 'to' (want to buy), hoặc dùng 'would like to...' sẽ lịch sự hơn khi gọi món.",
                GrammarTipVi: "want + to V / would like + to V");
        }

        if (lower.Contains("how much is it cost", StringComparison.Ordinal))
        {
            return new AiTutorCorrectionDto(
                OriginalPhrase: userText,
                SuggestedPhrase: "How much does it cost?",
                ExplanationVi: "'cost' là động từ thường nên dùng trợ động từ 'does' thay vì 'is'.",
                GrammarTipVi: "How much does + S + cost?");
        }

        if (lower.Contains("i am interesting in", StringComparison.Ordinal))
        {
            return new AiTutorCorrectionDto(
                OriginalPhrase: userText,
                SuggestedPhrase: userText.Replace("interesting", "interested", StringComparison.OrdinalIgnoreCase),
                ExplanationVi: "Khi nói về cảm xúc/sự quan tâm của bản thân, dùng tính từ đuôi -ed ('interested in').",
                GrammarTipVi: "be interested in + N/V-ing");
        }

        if (lower.Contains("he go ", StringComparison.Ordinal) || lower.EndsWith("he go", StringComparison.Ordinal))
        {
            return new AiTutorCorrectionDto(
                OriginalPhrase: userText,
                SuggestedPhrase: userText.Replace("he go", "he goes", StringComparison.OrdinalIgnoreCase),
                ExplanationVi: "Chủ ngữ ngôi thứ ba số ít ('he') ở thì hiện tại đơn cần chia động từ 'goes'.",
                GrammarTipVi: "He/She/It + V-s/es");
        }

        return null;
    }
}
