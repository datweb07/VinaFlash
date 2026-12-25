namespace VinaFlash.Application.Services;

public enum LessonTopic
{
    General, Greeting, Name, Family, Home, Place, Thanks, Relatives, Age, Look, Number, Time, Calendar, Season, Routine,
    Drink, Food, Fruit, Order, Taste, Price, Clothes, Color, Market, Pay, Direction, Transport, Airport, Hotel,
    Job, Class, Office, Meeting, Phone, Body, Doctor, Weather, Sport, Weekend, Music, Future, HowAreYou
}

/// <summary>
/// Chủ đề của bài suy từ tên bài, để mỗi nút trên lộ trình có hình riêng. Mọi bài đều trộn đủ dạng câu hỏi
/// nên không gắn hình theo kỹ năng (sẽ sai sự thật).
/// </summary>
public static class LessonTopics
{
    // Xét từ trên xuống: cụm riêng đứng trước cụm chung ("sân bay" trước "đi lại")
    private static readonly (string Key, LessonTopic Topic)[] Keys =
    [
        ("sân bay", LessonTopic.Airport), ("khách sạn", LessonTopic.Hotel), ("chỉ đường", LessonTopic.Direction), ("phương tiện", LessonTopic.Transport),
        ("địa điểm", LessonTopic.Place), ("nơi chốn", LessonTopic.Place), ("quê quán", LessonTopic.Place),
        ("họ hàng", LessonTopic.Relatives), ("gia đình", LessonTopic.Family), ("người trong nhà", LessonTopic.Family), ("ngôi nhà", LessonTopic.Home), ("tuổi", LessonTopic.Age), ("ngoại hình", LessonTopic.Look),
        ("cảm ơn", LessonTopic.Thanks), ("hỏi thăm", LessonTopic.HowAreYou), ("tên của bạn", LessonTopic.Name), ("nghề", LessonTopic.Job), ("lời chào", LessonTopic.Greeting), ("chào hỏi", LessonTopic.Greeting),
        ("số đếm", LessonTopic.Number), ("giờ", LessonTopic.Time), ("thời gian", LessonTopic.Time), ("ngày trong tuần", LessonTopic.Calendar), ("lịch", LessonTopic.Calendar), ("tháng", LessonTopic.Season), ("thói quen", LessonTopic.Routine),
        ("đồ uống", LessonTopic.Drink), ("trái cây", LessonTopic.Fruit), ("gọi món", LessonTopic.Order), ("khẩu vị", LessonTopic.Taste), ("món ăn", LessonTopic.Food), ("đồ ăn", LessonTopic.Food),
        ("hỏi giá", LessonTopic.Price), ("thanh toán", LessonTopic.Pay), ("quần áo", LessonTopic.Clothes), ("màu sắc", LessonTopic.Color), ("đi chợ", LessonTopic.Market),
        ("lớp học", LessonTopic.Class), ("văn phòng", LessonTopic.Office), ("cuộc họp", LessonTopic.Meeting), ("điện thoại", LessonTopic.Phone),
        ("đi khám", LessonTopic.Doctor), ("cơ thể", LessonTopic.Body), ("sức khỏe", LessonTopic.Body), ("thời tiết", LessonTopic.Weather), ("thể thao", LessonTopic.Sport), ("cuối tuần", LessonTopic.Weekend),
        ("âm nhạc", LessonTopic.Music), ("tương lai", LessonTopic.Future)
    ];

    public static LessonTopic Of(string title)
    {
        string name = title.Normalize(System.Text.NormalizationForm.FormC).ToLowerInvariant();
        foreach (var (key, topic) in Keys)
        {
            if (name.Contains(key, StringComparison.Ordinal)) return topic;
        }

        return LessonTopic.General;
    }
}
