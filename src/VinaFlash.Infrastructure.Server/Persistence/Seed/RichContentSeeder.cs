using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VinaFlash.Application.Exercises;
using VinaFlash.Application.RichContent;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Infrastructure.Server.Persistence.Seed;

/// <summary>
/// Seed nội dung phong phú GĐ13 (idempotent):
/// - Mở rộng khóa học mẫu lên 4 chương (A1 -> A2) kèm loại bài tập ErrorCorrection & GuidedTranslation.
/// - Seed 4 bài hội thoại/đọc hiểu (A1-A2) kèm câu hỏi hiểu.
/// - Seed từ điển Anh-Việt IPA & Từ của ngày / Thành ngữ.
/// </summary>
public static class RichContentSeeder
{
    public static async Task SeedAsync(IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTime.UtcNow;

        await ExpandCourseToFourUnitsAsync(db, now, ct);
        await SeedDictionaryAsync(db, now, ct);
        await SeedStoriesAsync(db, now, ct);
        await SeedDailyWordsAndIdiomsAsync(db, now, ct);
    }

    private static async Task ExpandCourseToFourUnitsAsync(AppDbContext db, DateTime now, CancellationToken ct)
    {
        var course = await db.Courses
            .Include(c => c.Units)
            .FirstOrDefaultAsync(c => c.Status == ContentStatus.Published, ct);

        if (course is null || course.Units.Count >= 4) return;

        var extraUnits = new (int SortOrder, string Title, string Description, string LessonTitle, Exercise[] Exercises)[]
        {
            (
                3,
                "Chương 3: Du lịch & Sân bay (A2)",
                "Hỏi đường, làm thủ tục bay và đặt phòng khách sạn tự tin.",
                "Làm thủ tục tại sân bay",
                [
                    new Exercise
                    {
                        Type = ExerciseType.ErrorCorrection,
                        SortOrder = 1,
                        Prompt = "Sửa lỗi sai trong câu sau:",
                        Explanation = "Với 'Where' ở hiện tại đơn và danh từ số ít 'the gate', ta dùng 'is'.",
                        PayloadJson = JsonSerializer.Serialize(new ErrorCorrectionPayload(
                            "Where are the boarding gate?",
                            "are",
                            ["Where is the boarding gate?", "is"],
                            "Chủ ngữ 'the boarding gate' là số ít.")),
                        CreatedAt = now,
                        UpdatedAt = now
                    },
                    new Exercise
                    {
                        Type = ExerciseType.GuidedTranslation,
                        SortOrder = 2,
                        Prompt = "Dịch câu sau sang tiếng Anh (có gợi ý):",
                        Explanation = "Cấu trúc lịch sự: 'Could you show me the way to...?'",
                        PayloadJson = JsonSerializer.Serialize(new GuidedTranslationPayload(
                            "Bạn có thể chỉ đường cho tôi đến nhà ga không?",
                            ["Could you", "show me", "the way to", "the station"],
                            ["Could you show me the way to the station?", "Can you show me the way to the station?"])),
                        CreatedAt = now,
                        UpdatedAt = now
                    }
                ]
            ),
            (
                4,
                "Chương 4: Công việc & Giao tiếp công sở (A2)",
                "Lên lịch họp, viết email ngắn và trao đổi nhóm hiệu quả.",
                "Lên lịch họp cùng đồng nghiệp",
                [
                    new Exercise
                    {
                        Type = ExerciseType.ErrorCorrection,
                        SortOrder = 1,
                        Prompt = "Sửa lỗi sai về giới từ thời gian:",
                        Explanation = "Trước thứ trong tuần (Monday) ta dùng giới từ 'on', không dùng 'in'.",
                        PayloadJson = JsonSerializer.Serialize(new ErrorCorrectionPayload(
                            "The meeting starts in Monday morning.",
                            "in",
                            ["The meeting starts on Monday morning.", "on"],
                            "Dùng 'on' trước ngày và thứ trong tuần.")),
                        CreatedAt = now,
                        UpdatedAt = now
                    },
                    new Exercise
                    {
                        Type = ExerciseType.GuidedTranslation,
                        SortOrder = 2,
                        Prompt = "Dịch câu sau sang tiếng Anh:",
                        Explanation = "'Let's schedule a meeting' là cách nói tự nhiên nơi công sở.",
                        PayloadJson = JsonSerializer.Serialize(new GuidedTranslationPayload(
                            "Hãy lên lịch một cuộc họp vào ngày mai.",
                            ["Let's", "schedule", "a meeting", "tomorrow"],
                            ["Let's schedule a meeting tomorrow.", "Let us schedule a meeting tomorrow."])),
                        CreatedAt = now,
                        UpdatedAt = now
                    }
                ]
            )
        };

        foreach (var (order, title, desc, lessonTitle, exercises) in extraUnits)
        {
            if (course.Units.Any(u => u.SortOrder == order)) continue;

            var unit = new Unit
            {
                CourseId = course.Id,
                Title = title,
                Description = desc,
                SortOrder = order,
                CreatedAt = now,
                UpdatedAt = now
            };
            var lesson = new Lesson
            {
                Unit = unit,
                Title = lessonTitle,
                Description = desc,
                SortOrder = 1,
                XpReward = 20,
                CreatedAt = now,
                UpdatedAt = now
            };
            foreach (var ex in exercises)
            {
                ex.Lesson = lesson;
                lesson.Exercises.Add(ex);
            }
            unit.Lessons.Add(lesson);
            db.Units.Add(unit);
        }

        await db.SaveChangesAsync(ct);
    }

    private static async Task SeedDictionaryAsync(AppDbContext db, DateTime now, CancellationToken ct)
    {
        var entries = new DictionaryEntry[]
        {
            new() { Word = "coffee", Ipa = "/ˈkɒfi/", PartOfSpeech = "noun", MeaningVi = "cà phê", ExampleEn = "I drink coffee every morning.", ExampleVi = "Tôi uống cà phê mỗi sáng.", CefrLevel = CefrLevel.A1 },
            new() { Word = "order", Ipa = "/ˈɔːdər/", PartOfSpeech = "verb", MeaningVi = "gọi món, đặt hàng", ExampleEn = "Would you like to order now?", ExampleVi = "Bạn có muốn gọi món ngay không?", CefrLevel = CefrLevel.A1 },
            new() { Word = "iced", Ipa = "/aɪst/", PartOfSpeech = "adj", MeaningVi = "có đá, ướp lạnh", ExampleEn = "One iced milk coffee, please.", ExampleVi = "Cho một ly cà phê sữa đá nhé.", CefrLevel = CefrLevel.A1 },
            new() { Word = "sugar", Ipa = "/ˈʃʊɡər/", PartOfSpeech = "noun", MeaningVi = "đường", ExampleEn = "Less sugar, please.", ExampleVi = "Ít đường thôi nhé.", CefrLevel = CefrLevel.A1 },
            new() { Word = "station", Ipa = "/ˈsteɪʃən/", PartOfSpeech = "noun", MeaningVi = "nhà ga, trạm", ExampleEn = "The train station is nearby.", ExampleVi = "Nhà ga tàu hỏa ở gần đây.", CefrLevel = CefrLevel.A1 },
            new() { Word = "straight", Ipa = "/streɪt/", PartOfSpeech = "adv", MeaningVi = "đi thẳng", ExampleEn = "Go straight for two blocks.", ExampleVi = "Đi thẳng hai dãy phố.", CefrLevel = CefrLevel.A1 },
            new() { Word = "ticket", Ipa = "/ˈtɪkɪt/", PartOfSpeech = "noun", MeaningVi = "vé (tàu, xe, máy bay)", ExampleEn = "Where can I buy a ticket?", ExampleVi = "Tôi có thể mua vé ở đâu?", CefrLevel = CefrLevel.A1 },
            new() { Word = "hotel", Ipa = "/həʊˈtel/", PartOfSpeech = "noun", MeaningVi = "khách sạn", ExampleEn = "We booked a quiet hotel.", ExampleVi = "Chúng tôi đặt một khách sạn yên tĩnh.", CefrLevel = CefrLevel.A1 },
            new() { Word = "reservation", Ipa = "/ˌrezəˈveɪʃən/", PartOfSpeech = "noun", MeaningVi = "sự đặt trước (phòng, bàn)", ExampleEn = "I have a reservation under Minh.", ExampleVi = "Tôi có đặt trước dưới tên Minh.", CefrLevel = CefrLevel.A2 },
            new() { Word = "passport", Ipa = "/ˈpɑːspɔːt/", PartOfSpeech = "noun", MeaningVi = "hộ chiếu", ExampleEn = "Please show your passport.", ExampleVi = "Vui lòng xuất trình hộ chiếu.", CefrLevel = CefrLevel.A2 },
            new() { Word = "breakfast", Ipa = "/ˈbrekfəst/", PartOfSpeech = "noun", MeaningVi = "bữa sáng", ExampleEn = "Breakfast is included.", ExampleVi = "Bữa sáng đã được bao gồm.", CefrLevel = CefrLevel.A1 },
            new() { Word = "interview", Ipa = "/ˈɪntəvjuː/", PartOfSpeech = "noun", MeaningVi = "buổi phỏng vấn", ExampleEn = "Good luck with your interview!", ExampleVi = "Chúc bạn phỏng vấn may mắn!", CefrLevel = CefrLevel.A2 },
            new() { Word = "experience", Ipa = "/ɪkˈspɪəriəns/", PartOfSpeech = "noun", MeaningVi = "kinh nghiệm", ExampleEn = "I have two years of experience.", ExampleVi = "Tôi có hai năm kinh nghiệm.", CefrLevel = CefrLevel.A2 },
            new() { Word = "team", Ipa = "/tiːm/", PartOfSpeech = "noun", MeaningVi = "đội ngũ, nhóm", ExampleEn = "I love working in a team.", ExampleVi = "Tôi thích làm việc theo nhóm.", CefrLevel = CefrLevel.A1 },
            new() { Word = "schedule", Ipa = "/ˈʃedjuːl/", PartOfSpeech = "verb", MeaningVi = "lên lịch trình", ExampleEn = "Let's schedule a call tomorrow.", ExampleVi = "Hãy lên lịch gọi điện vào ngày mai.", CefrLevel = CefrLevel.A2 },
            new() { Word = "arrive", Ipa = "/əˈraɪv/", PartOfSpeech = "verb", MeaningVi = "đến nơi", ExampleEn = "The bus arrives at 8 AM.", ExampleVi = "Xe buýt đến lúc 8 giờ sáng.", CefrLevel = CefrLevel.A2 }
        };

        var existing = (await db.DictionaryEntries.IgnoreQueryFilters().AsNoTracking()
            .Select(d => d.Word).ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var e in entries)
        {
            if (existing.Contains(e.Word)) continue;
            e.CreatedAt = now;
            e.UpdatedAt = now;
            db.DictionaryEntries.Add(e);
        }

        await db.SaveChangesAsync(ct);
    }

    private static async Task SeedStoriesAsync(AppDbContext db, DateTime now, CancellationToken ct)
    {
        var stories = new StoryReading[]
        {
            new()
            {
                Slug = "a1-morning-coffee-hanoi",
                Title = "Gọi cà phê sáng ở Hà Nội",
                Subtitle = "Hội thoại ngắn giúp bạn tự tin gọi đồ uống và điều chỉnh độ ngọt.",
                CefrLevel = CefrLevel.A1,
                Topic = "Ẩm thực",
                IsDialogue = true,
                EstimatedMinutes = 2,
                EstimatedBytes = 14_500,
                IsPublished = true,
                LinesJson = JsonSerializer.Serialize(new StoryLineDto[]
                {
                    new("Nhân viên", "Good morning! What would you like to order?", "Chào buổi sáng! Bạn muốn gọi món gì ạ?"),
                    new("Minh", "Hi! Can I have an iced coffee with less sugar, please?", "Chào bạn! Cho mình một ly cà phê đá ít đường nhé."),
                    new("Nhân viên", "Sure! Would you like breakfast too?", "Vâng ạ! Bạn có muốn dùng thêm bữa sáng không?"),
                    new("Minh", "No, just coffee today. Thank you!", "Không, hôm nay chỉ cà phê thôi. Cảm ơn bạn!")
                }),
                QuestionsJson = JsonSerializer.Serialize(new StoryQuestionDto[]
                {
                    new("Minh đã gọi đồ uống gì?", ["Cà phê đá ít đường", "Trà sữa nóng", "Nước cam", "Cà phê nóng nhiều đường"], 0, "Minh nói: 'an iced coffee with less sugar'."),
                    new("Minh có gọi thêm bữa sáng không?", ["Không, chỉ gọi cà phê", "Có, gọi bánh mì", "Có, gọi phở", "Chưa quyết định"], 0, "Minh trả lời: 'No, just coffee today.'")
                }),
                CreatedAt = now,
                UpdatedAt = now
            },
            new()
            {
                Slug = "a1-finding-train-station",
                Title = "Hỏi đường đến nhà ga",
                Subtitle = "Mẫu câu chỉ đường cơ bản và mua vé tàu.",
                CefrLevel = CefrLevel.A1,
                Topic = "Du lịch",
                IsDialogue = true,
                EstimatedMinutes = 2,
                EstimatedBytes = 15_200,
                IsPublished = true,
                LinesJson = JsonSerializer.Serialize(new StoryLineDto[]
                {
                    new("Lan", "Excuse me, where is the train station?", "Xin lỗi, nhà ga tàu hỏa ở đâu vậy ạ?"),
                    new("Người dân", "Go straight for two minutes. It is on your left.", "Bạn đi thẳng khoảng hai phút. Nó nằm bên tay trái."),
                    new("Lan", "Great! Can I buy a ticket there?", "Tuyệt quá! Tôi có thể mua vé ở đó không?"),
                    new("Người dân", "Yes, the ticket desk is right near the entrance.", "Được chứ, quầy vé nằm ngay gần lối vào.")
                }),
                QuestionsJson = JsonSerializer.Serialize(new StoryQuestionDto[]
                {
                    new("Nhà ga nằm ở phía nào sau khi đi thẳng?", ["Bên tay trái", "Bên tay phải", "Phía sau lưng", "Tầng hai"], 0, "Người dân hướng dẫn: 'It is on your left.'")
                }),
                CreatedAt = now,
                UpdatedAt = now
            },
            new()
            {
                Slug = "a2-hotel-checkin",
                Title = "Nhận phòng khách sạn",
                Subtitle = "Giao tiếp khi làm thủ tục check-in và hỏi giờ ăn sáng.",
                CefrLevel = CefrLevel.A2,
                Topic = "Du lịch",
                IsDialogue = true,
                EstimatedMinutes = 3,
                EstimatedBytes = 19_400,
                IsPublished = true,
                LinesJson = JsonSerializer.Serialize(new StoryLineDto[]
                {
                    new("Lễ tân", "Welcome to Lotus Hotel! Do you have a reservation?", "Chào mừng đến khách sạn Lotus! Bạn có đặt phòng trước không?"),
                    new("Nam", "Yes, I booked a room under Nguyen Nam.", "Có, tôi đặt phòng dưới tên Nguyễn Nam."),
                    new("Lễ tân", "May I see your passport, please? Breakfast is included from 7 AM.", "Cho tôi xem hộ chiếu của bạn nhé? Bữa sáng đã bao gồm từ 7 giờ sáng."),
                    new("Nam", "Here it is. Thank you for the quick check-in!", "Đây ạ. Cảm ơn bạn đã làm thủ tục nhanh chóng!")
                }),
                QuestionsJson = JsonSerializer.Serialize(new StoryQuestionDto[]
                {
                    new("Lễ tân yêu cầu Nam xuất trình giấy tờ gì?", ["Hộ chiếu (Passport)", "Thẻ sinh viên", "Bằng lái xe", "Vé máy bay"], 0, "Lễ tân hỏi: 'May I see your passport, please?'"),
                    new("Bữa sáng phục vụ từ mấy giờ?", ["7 giờ sáng", "6 giờ sáng", "8 giờ sáng", "9 giờ sáng"], 0, "'Breakfast is included from 7 AM.'")
                }),
                CreatedAt = now,
                UpdatedAt = now
            },
            new()
            {
                Slug = "a2-first-job-interview",
                Title = "Buổi phỏng vấn đầu tiên",
                Subtitle = "Giới thiệu kinh nghiệm làm việc nhóm bằng tiếng Anh tự tin.",
                CefrLevel = CefrLevel.A2,
                Topic = "Công việc",
                IsDialogue = true,
                EstimatedMinutes = 3,
                EstimatedBytes = 20_800,
                IsPublished = true,
                LinesJson = JsonSerializer.Serialize(new StoryLineDto[]
                {
                    new("Nhà tuyển dụng", "Welcome to the interview! Tell me about your experience.", "Chào mừng đến buổi phỏng vấn! Hãy kể về kinh nghiệm của bạn."),
                    new("Hà", "I have two years of experience working with a mobile team.", "Em có hai năm kinh nghiệm làm việc cùng nhóm phát triển ứng dụng di động."),
                    new("Nhà tuyển dụng", "That sounds great! Let's schedule the next round next week.", "Nghe tuyệt lắm! Chúng ta hãy lên lịch vòng tiếp theo vào tuần tới.")
                }),
                QuestionsJson = JsonSerializer.Serialize(new StoryQuestionDto[]
                {
                    new("Hà có bao nhiêu năm kinh nghiệm?", ["2 năm", "1 năm", "5 năm", "Chưa có kinh nghiệm"], 0, "Hà chia sẻ: 'I have two years of experience.'")
                }),
                CreatedAt = now,
                UpdatedAt = now
            }
        };

        var existingSlugs = (await db.StoryReadings.IgnoreQueryFilters().AsNoTracking()
            .Select(s => s.Slug).ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var s in stories)
        {
            if (existingSlugs.Contains(s.Slug)) continue;
            db.StoryReadings.Add(s);
        }

        await db.SaveChangesAsync(ct);
    }

    private static async Task SeedDailyWordsAndIdiomsAsync(AppDbContext db, DateTime now, CancellationToken ct)
    {
        bool hasAny = await db.DailyWordIdioms.IgnoreQueryFilters().AsNoTracking().AnyAsync(ct);
        if (hasAny) return;

        var today = DateOnly.FromDateTime(now);
        var items = new DailyWordIdiom[]
        {
            new()
            {
                FeatureDate = today, IsIdiom = false, Expression = "resilient", Ipa = "/rɪˈzɪliənt/",
                MeaningVi = "kiên cường, bền bỉ (khả năng hồi phục nhanh sau khó khăn)",
                ExampleEn = "Resilient learners practice a little bit every single day.",
                ExampleVi = "Những người học kiên cường luyện tập một chút mỗi ngày.",
                UsageTipVi = "Thường đi kèm các danh từ như person, learner, team, mindset.",
                CefrLevel = CefrLevel.B1, CreatedAt = now, UpdatedAt = now
            },
            new()
            {
                FeatureDate = today.AddDays(1), IsIdiom = false, Expression = "fluent", Ipa = "/ˈfluːənt/",
                MeaningVi = "trôi chảy, lưu loát",
                ExampleEn = "She is fluent in both English and Vietnamese.",
                ExampleVi = "Cô ấy nói trôi chảy cả tiếng Anh lẫn tiếng Việt.",
                UsageTipVi = "Cấu trúc chuẩn: be fluent in + ngôn ngữ.",
                CefrLevel = CefrLevel.A2, CreatedAt = now, UpdatedAt = now
            },
            new()
            {
                FeatureDate = today, IsIdiom = true, Expression = "break the ice", Ipa = "/breɪk ði aɪs/",
                MeaningVi = "phá vỡ sự ngượng ngùng ban đầu khi mới gặp gỡ",
                ExampleEn = "A friendly smile is the best way to break the ice.",
                ExampleVi = "Một nụ cười thân thiện là cách tốt nhất để phá vỡ sự ngượng ngùng.",
                UsageTipVi = "Rất phổ biến trong giao tiếp công sở và buổi đầu gặp bạn mới.",
                CefrLevel = CefrLevel.B1, CreatedAt = now, UpdatedAt = now
            },
            new()
            {
                FeatureDate = today.AddDays(1), IsIdiom = true, Expression = "a piece of cake", Ipa = "/ə piːs əv keɪk/",
                MeaningVi = "dễ như ăn bánh (việc gì đó rất dễ dàng)",
                ExampleEn = "After practicing all week, the English test was a piece of cake!",
                ExampleVi = "Sau khi ôn cả tuần, bài kiểm tra tiếng Anh dễ như ăn bánh!",
                UsageTipVi = "Dùng trong giao tiếp thân mật, không dùng trong văn viết học thuật quá trang trọng.",
                CefrLevel = CefrLevel.A2, CreatedAt = now, UpdatedAt = now
            }
        };

        db.DailyWordIdioms.AddRange(items);
        await db.SaveChangesAsync(ct);
    }
}
