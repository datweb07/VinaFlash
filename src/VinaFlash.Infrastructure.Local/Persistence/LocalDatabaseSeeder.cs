using VinaFlash.Application.Interfaces;
using VinaFlash.Domain.Entities;
using VinaFlash.Infrastructure.Local.Persistence.Models;

namespace VinaFlash.Infrastructure.Local.Persistence;

public sealed class LocalDatabaseSeeder : ILocalDatabaseSeeder
{
    private readonly LocalDbContext _dbContext;
    private readonly IDeckRepository _deckRepository;
    private readonly ICardRepository _cardRepository;
    private readonly IDateTimeProvider _clock;

    public LocalDatabaseSeeder(
        LocalDbContext dbContext,
        IDeckRepository deckRepository,
        ICardRepository cardRepository,
        IDateTimeProvider clock)
    {
        _dbContext = dbContext;
        _deckRepository = deckRepository;
        _cardRepository = cardRepository;
        _clock = clock;
    }

    public async Task SeedAsync(CancellationToken ct = default)
    {
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
        var existingDeckCount = await conn.Table<DeckRecord>().CountAsync().ConfigureAwait(false);
        if (existingDeckCount > 0)
        {
            return;
        }

        var now = _clock.UtcNow;

        var ieltsDeck = new Deck
        {
            Name = "IELTS Core Vocabulary",
            Description = "10 từ học thuật thông dụng cho IELTS Reading & Writing.",
            DailyNewCardLimit = 10,
            CreatedAt = now,
            UpdatedAt = now
        };

        var itDeck = new Deck
        {
            Name = "IT & Software Engineering",
            Description = "10 thuật ngữ tiếng Anh chuyên ngành lập trình & phỏng vấn Backend.",
            DailyNewCardLimit = 10,
            CreatedAt = now,
            UpdatedAt = now
        };

        var dailyDeck = new Deck
        {
            Name = "Daily Communication",
            Description = "10 từ và cụm từ giao tiếp tự nhiên trong công việc hằng ngày.",
            DailyNewCardLimit = 10,
            CreatedAt = now,
            UpdatedAt = now
        };

        await _deckRepository.AddAsync(ieltsDeck, ct).ConfigureAwait(false);
        await _deckRepository.AddAsync(itDeck, ct).ConfigureAwait(false);
        await _deckRepository.AddAsync(dailyDeck, ct).ConfigureAwait(false);

        var cards = new List<Card>(30);
        cards.AddRange(CreateCards(ieltsDeck.Id, now, new[]
        {
            ("resilient", "kiên cường, có khả năng phục hồi nhanh", "/rɪˈzɪl.jənt/", "Small businesses proved remarkably resilient during the downturn.", "adj - hay dùng trong Writing Task 2"),
            ("ubiquitous", "có mặt ở khắp mọi nơi", "/juːˈbɪk.wɪ.təs/", "Smartphones have become ubiquitous in modern classrooms.", "adj - band 7.5+"),
            ("mitigate", "giảm nhẹ, làm dịu bớt (tác động xấu)", "/ˈmɪt.ɪ.ɡeɪt/", "Trees help mitigate the effects of urban heat.", "verb - mitigate risks / damage"),
            ("pragmatic", "thực tế, thực dụng", "/præɡˈmæt.ɪk/", "We need a pragmatic approach to solving traffic congestion.", "adj - trái nghĩa với idealistic"),
            ("unprecedented", "chưa từng có tiền lệ", "/ʌnˈpres.ɪ.den.tɪd/", "Remote work grew at an unprecedented pace.", "adj - hay đi với scale / pace / level"),
            ("coherent", "mạch lạc, chặt chẽ", "/kəʊˈhɪə.rənt/", "Her essay presented a clear and coherent argument.", "adj - tiêu chí Coherence & Cohesion"),
            ("scarce", "khan hiếm", "/skeəs/", "Clean drinking water is becoming increasingly scarce.", "adj - danh từ: scarcity"),
            ("foster", "thúc đẩy, nuôi dưỡng", "/ˈfɒs.tər/", "Group projects foster collaboration among students.", "verb - foster innovation / growth"),
            ("detrimental", "có hại, gây bất lợi", "/ˌdet.rɪˈmen.təl/", "Lack of sleep is detrimental to concentration.", "adj - đi với giới từ 'to'"),
            ("viable", "khả thi, có thể thực hiện được", "/ˈvaɪ.ə.bəl/", "Solar energy is now a financially viable alternative.", "adj - viable solution / option")
        }));

        cards.AddRange(CreateCards(itDeck.Id, now, new[]
        {
            ("idempotent", "lũy đẳng (gọi nhiều lần vẫn cho cùng kết quả)", "/ˌaɪ.demˈpəʊ.tənt/", "Saving the same form twice should not create two records.", "Backend API & Sync"),
            ("scalability", "khả năng mở rộng hệ thống", "/ˌskeɪ.ləˈbɪl.ə.ti/", "Stateless APIs improve horizontal scalability.", "System Design"),
            ("concurrency", "xử lý đồng thời", "/kənˈkʌr.ən.si/", "Use SemaphoreSlim to safely handle async concurrency.", "C# async/await"),
            ("latency", "độ trễ phản hồi", "/ˈleɪ.tən.si/", "Caching frequently accessed data reduces API latency.", "Performance"),
            ("encapsulation", "tính đóng gói", "/ɪnˌkæp.sjʊˈleɪ.ʃən/", "Encapsulation hides internal state behind clean methods.", "OOP"),
            ("dependency", "sự phụ thuộc", "/dɪˈpen.dən.si/", "Dependency Injection makes unit testing much easier.", "Clean Architecture"),
            ("deprecated", "lỗi thời, không còn khuyến nghị sử dụng", "/ˈdep.rə.keɪ.tɪd/", "Avoid deprecated APIs when starting a new .NET project.", "Maintenance"),
            ("throughput", "thông lượng (số yêu cầu xử lý mỗi giây)", "/ˈθruː.pʊt/", "Connection pooling significantly increases database throughput.", "Backend"),
            ("boilerplate", "đoạn mã lặp đi lặp lại theo khuôn mẫu", "/ˈbɔɪ.lə.pleɪt/", "CommunityToolkit.Mvvm source generators remove MVVM boilerplate.", ".NET MAUI"),
            ("resilience", "khả năng chịu lỗi và tự phục hồi của hệ thống", "/rɪˈzɪl.jəns/", "Retry policies with backoff improve microservice resilience.", "Distributed Systems")
        }));

        cards.AddRange(CreateCards(dailyDeck.Id, now, new[]
        {
            ("clarify", "làm rõ, giải thích rõ thêm", "/ˈklær.ə.faɪ/", "Could you clarify the requirements for this sprint?", "Giao tiếp trong team"),
            ("prioritize", "ưu tiên", "/praɪˈɒr.ə.taɪz/", "Let's prioritize critical bugs before adding new features.", "Quản lý công việc"),
            ("collaborate", "phối hợp, cộng tác", "/kəˈlæb.ə.reɪt/", "Backend and mobile developers collaborate closely on API contracts.", "Teamwork"),
            ("streamline", "tinh gọn, tối ưu hóa quy trình", "/ˈstriːm.laɪn/", "GitHub Actions helps streamline our build and test pipeline.", "Công việc"),
            ("feasible", "khả thi, làm được", "/ˈfiː.zə.bəl/", "Is it feasible to finish the MVP by Friday?", "Lập kế hoạch"),
            ("elaborate", "trình bày chi tiết hơn", "/ɪˈlæb.ə.reɪt/", "Could you elaborate on how spaced repetition calculates intervals?", "Phỏng vấn"),
            ("concise", "ngắn gọn, súc tích", "/kənˈsaɪs/", "Keep your pull request descriptions clear and concise.", "Code review"),
            ("proactive", "chủ động", "/ˌprəʊˈæk.tɪv/", "Interns who are proactive learn much faster.", "Thái độ làm việc"),
            ("trade-off", "sự đánh đổi giữa hai lựa chọn", "/ˈtreɪd.ɒf/", "Every architecture decision involves a trade-off.", "Phỏng vấn kỹ thuật"),
            ("milestone", "cột mốc quan trọng", "/ˈmaɪl.stəʊn/", "Completing the travel mobile app is our first major milestone.", "Dự án")
        }));

        await _cardRepository.AddRangeAsync(cards, ct).ConfigureAwait(false);
    }

    private static IEnumerable<Card> CreateCards(
        Guid deckId,
        DateTime baseTime,
        IEnumerable<(string Front, string Back, string Phonetic, string Example, string Notes)> items)
    {
        int offsetSeconds = 0;
        foreach (var item in items)
        {
            var timestamp = baseTime.AddSeconds(offsetSeconds++);
            yield return new Card
            {
                DeckId = deckId,
                FrontText = item.Front,
                BackText = item.Back,
                Phonetic = item.Phonetic,
                ExampleSentence = item.Example,
                Notes = item.Notes,
                CreatedAt = timestamp,
                UpdatedAt = timestamp
            };
        }
    }
}
