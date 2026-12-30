namespace VinaFlash.Mobile.Components;

/// <summary>
/// Từ điển biểu tượng: một hình chỉ mang một nghĩa. Cần nghĩa mới thì thêm hình mới, không mượn hình cũ.
/// Bảng giải nghĩa có ảnh ở docs/qua-dem/BIEU_TUONG.md; PolishGuardTests chặn hai tên trỏ chung một hình.
/// </summary>
public static class VfIcons
{
    // Thanh tab
    public const string Practice = "tab_practice.png";
    public const string Quests = "tab_quests.png";
    public const string Learn = "tab_learn.png";
    public const string League = "tab_league.png";
    public const string Friends = "tab_social.png";

    // Điều khiển
    public const string Back = "ic_prev.png";
    public const string Next = "ic_next.png";
    public const string Open = "ic_chevron.png";
    public const string Close = "ic_close.png";
    public const string CloseOnDark = "ic_close_light.png";
    public const string Done = "ic_check.png";
    public const string Locked = "ic_lock.png";
    public const string Settings = "ic_settings.png";
    public const string Reminder = "ic_bell.png";
    public const string AddFriend = "ic_add_friend.png";
    public const string Guest = "ic_profile.png";
    public const string Offline = "offline.png";
    public const string Licenses = "ic_license.png";
    public const string AppUpdate = "ic_update.png";

    // Thưởng và tiến độ
    public const string Coin = "coin.png";
    public const string Gem = "gem.png";
    public const string Xp = "xp.png";
    public const string Streak = "flame.png";
    public const string StreakOff = "flame_off.png";
    public const string StreakFreeze = "shield.png";
    public const string Gift = "ev_gift.png";
    public const string EventToken = "ev_token.png";

    /// <summary>Mỗi mùa gom một thứ khác nhau; mùa chưa có hình riêng thì dùng hình chung.</summary>
    public static string EventTokenOf(string? currencyCode) => currencyCode switch
    {
        "snowflake" => "ev_snowflake.png",
        "banh_chung" => "ev_banhchung.png",
        _ => EventToken
    };

    public const string Badges = "medal_gold.png";
    public const string BadgeLocked = "medal_silver.png";
    public const string Cup = "cup_gold.png";
    public const string Chest = "chest_ready.png";
    public const string ChestLocked = "chest_locked.png";
    public const string ChestOpened = "chest_open.png";

    // Học và luyện
    public const string Mistakes = "ic_mistake.png";
    public const string Decks = "ic_cards.png";
    public const string Story = "ic_story.png";
    public const string Dictionary = "ic_dictionary.png";
    public const string Stats = "ic_stats.png";
    public const string Skills = "ic_skills.png";
    public const string LearnedWords = "ic_words.png";
    public const string Listening = "ic_headphones.png";
    public const string Speaking = "ic_mic.png";
    public const string SpeakingOnColor = "ic_mic_light.png";
    public const string Pronunciation = "ic_pronounce.png";
    public const string SpeechSounds = "ic_sounds.png";
    public const string Tutor = "ic_tutor.png";
    public const string Speaker = "ic_speaker.png";
    public const string SpeakerOnColor = "ic_speaker_light.png";
    public const string SpeakerSlow = "ic_slow.png";
    public const string Guide = "ic_book.png";

    // Học kiểu khác
    public const string Teach = "ic_teach.png";
    public const string Diary = "ic_diary.png";
    public const string Exam = "ic_exam.png";
    public const string GrowingStory = "ic_growing.png";
    public const string RealEvent = "ic_event_day.png";
    public const string Rescue = "ic_rescue.png";
    public const string CanDo = "ic_cando.png";
    public const string RealUse = "ic_real_use.png";
    public const string Capture = "ic_capture.png";
    public const string FirstMinute = "ic_first_words.png";
    public const string HeardAs = "ic_heard_as.png";
    public const string RealEar = "ic_real_ear.png";
    public const string VoiceBox = "ic_voice_box.png";
    public const string TwoPlayers = "ic_pair.png";
    public const string SeeAll = "ic_all.png";

    // Bông
    public const string Bong = "ic_bong.png";
    public const string SendOnColor = "ic_send_light.png";
    public const string VoiceOn = "ic_voice_on.png";
    public const string VoiceOff = "ic_voice_off.png";
    public const string More = "ic_more.png";
    public const string BongMemory = "ic_memory.png";
    public const string NewChat = "ic_new_chat.png";
    public const string HandsFree = "ic_hands_free.png";
    public const string HearVietnamese = "ic_hear_vi.png";

    // Tài khoản và trang phục
    public const string Password = "ic_key.png";
    public const string Plan = "ic_plan.png";
    public const string Privacy = "ic_privacy.png";
    public const string ProfileVisibility = "ic_profile_card.png";
    public const string Outfit = "ic_shirt.png";
    public const string ProfileTitle = "ic_title.png";
    public const string AvatarFrame = "ic_frame.png";
}
