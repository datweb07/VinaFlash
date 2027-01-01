using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Domain.Entities;
using VinaFlash.Infrastructure.Server.Features;
using VinaFlash.Infrastructure.Server.Identity;

namespace VinaFlash.Infrastructure.Server.Persistence;

public sealed class AppDbContext : IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    // Flashcards & Auth (hiện có)
    public DbSet<Deck> Decks => Set<Deck>();
    public DbSet<Card> Cards => Set<Card>();
    public DbSet<ReviewLog> ReviewLogs => Set<ReviewLog>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    // Learning Content & Progress (mở rộng Giai đoạn 2)
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<Unit> Units => Set<Unit>();
    public DbSet<Lesson> Lessons => Set<Lesson>();
    public DbSet<Exercise> Exercises => Set<Exercise>();
    public DbSet<LessonAttempt> LessonAttempts => Set<LessonAttempt>();
    public DbSet<PlacementSkip> PlacementSkips => Set<PlacementSkip>();
    public DbSet<UserProfileStats> UserProfileStats => Set<UserProfileStats>();
    public DbSet<DailyActivity> DailyActivities => Set<DailyActivity>();
    public DbSet<StreakFreezeUsage> StreakFreezeUsages => Set<StreakFreezeUsage>();
    public DbSet<Achievement> Achievements => Set<Achievement>();
    public DbSet<UserAchievement> UserAchievements => Set<UserAchievement>();
    public DbSet<MediaAsset> MediaAssets => Set<MediaAsset>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<AppSetting> AppSettings => Set<AppSetting>();

    // Economy & Shop (Giai đoạn 2)
    public DbSet<Wallet> Wallets => Set<Wallet>();
    public DbSet<WalletTransaction> WalletTransactions => Set<WalletTransaction>();
    public DbSet<ShopItem> ShopItems => Set<ShopItem>();
    public DbSet<UserInventoryItem> UserInventoryItems => Set<UserInventoryItem>();

    // Nạp kim cương bằng chuyển khoản
    public DbSet<TopUpPackage> TopUpPackages => Set<TopUpPackage>();
    public DbSet<PaymentOrder> PaymentOrders => Set<PaymentOrder>();
    public DbSet<PaymentEvent> PaymentEvents => Set<PaymentEvent>();

    // Practice Center & Mistake Notebook (Giai đoạn 4)
    public DbSet<ExerciseTag> ExerciseTags => Set<ExerciseTag>();
    public DbSet<UserMistake> UserMistakes => Set<UserMistake>();
    public DbSet<LearnerItem> LearnerItems => Set<LearnerItem>();
    public DbSet<FeatureUse> FeatureUses => Set<FeatureUse>();
    public DbSet<PracticeSessionLog> PracticeSessionLogs => Set<PracticeSessionLog>();

    // Character Avatar & Profile Customization (Giai đoạn 5)
    public DbSet<AvatarPart> AvatarParts => Set<AvatarPart>();
    public DbSet<UserAvatar> UserAvatars => Set<UserAvatar>();
    public DbSet<ProfileTitle> ProfileTitles => Set<ProfileTitle>();
    public DbSet<UserProfileCustomization> UserProfileCustomizations => Set<UserProfileCustomization>();

    // Achievements 2.0, Quests & Activity Events (Giai đoạn 6)
    public DbSet<QuestDefinition> QuestDefinitions => Set<QuestDefinition>();
    public DbSet<UserQuestProgress> UserQuestProgresses => Set<UserQuestProgress>();
    public DbSet<ActivityEvent> ActivityEvents => Set<ActivityEvent>();

    // Social: Friends, Follow & Reports (Giai đoạn 7)
    public DbSet<Friendship> Friendships => Set<Friendship>();
    public DbSet<Follow> Follows => Set<Follow>();
    public DbSet<UserReport> UserReports => Set<UserReport>();
    public DbSet<UserBehaviorRestriction> UserBehaviorRestrictions => Set<UserBehaviorRestriction>();

    // System-Generated Feed Reactions (Giai đoạn 8)
    public DbSet<ActivityReaction> ActivityReactions => Set<ActivityReaction>();

    // Friend Gifts, Friend Streaks & Friends Quests (Giai đoạn 9)
    public DbSet<FriendGift> FriendGifts => Set<FriendGift>();
    public DbSet<FriendStreak> FriendStreaks => Set<FriendStreak>();
    public DbSet<FriendsQuest> FriendsQuests => Set<FriendsQuest>();

    // Seasonal Events (Giai đoạn 10)
    public DbSet<SeasonalEvent> SeasonalEvents => Set<SeasonalEvent>();
    public DbSet<EventTask> EventTasks => Set<EventTask>();
    public DbSet<EventRewardTier> EventRewardTiers => Set<EventRewardTier>();
    public DbSet<EventShopItem> EventShopItems => Set<EventShopItem>();
    public DbSet<UserEventProgress> UserEventProgresses => Set<UserEventProgress>();
    public DbSet<EventClaim> EventClaims => Set<EventClaim>();
    public DbSet<EventDailyGift> EventDailyGifts => Set<EventDailyGift>();

    // League 2.0 & Anti-Cheat Anomaly Flags (Giai đoạn 11)
    public DbSet<LeagueSeason> LeagueSeasons => Set<LeagueSeason>();
    public DbSet<LeagueGroup> LeagueGroups => Set<LeagueGroup>();
    public DbSet<LeagueMember> LeagueMembers => Set<LeagueMember>();
    public DbSet<XpAnomalyFlag> XpAnomalyFlags => Set<XpAnomalyFlag>();

    // Personalization & Proficiency (Giai đoạn 12)
    public DbSet<UserLearningGoal> UserLearningGoals => Set<UserLearningGoal>();
    public DbSet<ProficiencySnapshot> ProficiencySnapshots => Set<ProficiencySnapshot>();

    // Rich Content Library (Giai đoạn 13)
    public DbSet<StoryReading> StoryReadings => Set<StoryReading>();
    public DbSet<DictionaryEntry> DictionaryEntries => Set<DictionaryEntry>();
    public DbSet<DailyWordIdiom> DailyWordIdioms => Set<DailyWordIdiom>();

    // Notifications & Device Tokens (Giai đoạn 14)
    public DbSet<UserDeviceToken> UserDeviceTokens => Set<UserDeviceToken>();
    public DbSet<NotificationPreference> NotificationPreferences => Set<NotificationPreference>();
    public DbSet<NotificationLog> NotificationLogs => Set<NotificationLog>();
    public DbSet<PasswordResetCode> PasswordResetCodes => Set<PasswordResetCode>();

    // AI Tutor (Giai đoạn 15 - feature flag mặc định TẮT)
    public DbSet<AiTutorSession> AiTutorSessions => Set<AiTutorSession>();
    public DbSet<AiTutorMessage> AiTutorMessages => Set<AiTutorMessage>();
    public DbSet<AiTutorUsageLog> AiTutorUsageLogs => Set<AiTutorUsageLog>();
    public DbSet<AiModelDay> AiModelDays => Set<AiModelDay>();
    public DbSet<AiModelCall> AiModelCalls => Set<AiModelCall>();
    public DbSet<AiMemory> AiMemories => Set<AiMemory>();
    public DbSet<AiReport> AiReports => Set<AiReport>();

    // Admin 2.0 Campaigns (Giai đoạn 16)
    public DbSet<NotificationCampaign> NotificationCampaigns => Set<NotificationCampaign>();

    // Privacy & Compliance (Giai đoạn 17)
    public DbSet<UserPrivacyCompliance> UserPrivacyCompliances => Set<UserPrivacyCompliance>();

    // Nhật ký việc định kỳ
    // Năng lượng và gói Pro, Max
    public DbSet<EnergyAccount> EnergyAccounts => Set<EnergyAccount>();
    public DbSet<EnergyTransaction> EnergyTransactions => Set<EnergyTransaction>();
    public DbSet<PlanPeriod> PlanPeriods => Set<PlanPeriod>();
    public DbSet<PlanUsage> PlanUsages => Set<PlanUsage>();
    public DbSet<AiExplanation> AiExplanations => Set<AiExplanation>();

    public DbSet<JobRun> JobRuns => Set<JobRun>();

    // Phiên bản app, hệ điều hành được hỗ trợ và sổ theo dõi cửa hàng
    public DbSet<AppRelease> AppReleases => Set<AppRelease>();
    public DbSet<AppPlatformSupport> AppPlatformSupports => Set<AppPlatformSupport>();
    public DbSet<StoreListing> StoreListings => Set<StoreListing>();

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        bool settings = WritesSettings();
        int written = base.SaveChanges(acceptAllChangesOnSuccess);
        if (settings) SettingsStamp.Bump();
        return written;
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        bool settings = WritesSettings();
        int written = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        if (settings) SettingsStamp.Bump();
        return written;
    }

    /// <summary>Ai ghi bảng cài đặt cũng làm mới bộ nhớ công tắc, không cần nhớ gọi riêng.</summary>
    private bool WritesSettings() => ChangeTracker.Entries<AppSetting>().Any(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted);

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        bool isNpgsql = Database.ProviderName?.Contains("Npgsql", StringComparison.OrdinalIgnoreCase) == true;
        string jsonColumnType = isNpgsql ? "jsonb" : "TEXT";

        builder.Entity<AppUser>(entity =>
        {
            entity.Property(u => u.DisplayName).HasMaxLength(100).IsRequired();
            entity.Property(u => u.LockReason).HasMaxLength(300);
            entity.HasIndex(u => u.LastActiveAt);
        });

        builder.Entity<UserBehaviorRestriction>(entity =>
        {
            entity.ToTable("user_behavior_restrictions");
            entity.HasKey(r => r.Id);
            entity.Property(r => r.Reason).HasMaxLength(300).IsRequired();
            entity.Property(r => r.RevokeReason).HasMaxLength(300);
            entity.HasIndex(r => new { r.UserId, r.Behavior, r.ActiveSlot }).IsUnique();
            entity.HasIndex(r => new { r.UserId, r.IdempotencyKey }).IsUnique();
            entity.HasIndex(r => new { r.UserId, r.RevokeIdempotencyKey }).IsUnique();
            entity.HasOne<AppUser>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<RefreshToken>(entity =>
        {
            entity.ToTable("refresh_tokens");
            entity.HasKey(rt => rt.Id);
            entity.Property(rt => rt.TokenHash).HasMaxLength(128).IsRequired();
            entity.Property(rt => rt.ReplacedByTokenHash).HasMaxLength(128);
            entity.HasIndex(rt => rt.TokenHash).IsUnique();
            entity.HasIndex(rt => rt.UserId);

            entity.HasOne(rt => rt.User)
                .WithMany(u => u.RefreshTokens)
                .HasForeignKey(rt => rt.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Deck>(entity =>
        {
            entity.ToTable("decks");
            entity.HasKey(d => d.Id);
            entity.Property(d => d.Name).HasMaxLength(100).IsRequired();
            entity.Property(d => d.Description).HasMaxLength(500);
            entity.Property(d => d.IsDeleted).IsConcurrencyToken();
            entity.Property(d => d.UpdatedAt).IsConcurrencyToken();
            entity.HasIndex(d => d.UserId);
            entity.HasIndex(d => d.UpdatedAt);

            entity.HasQueryFilter(d => !d.IsDeleted);
        });

        builder.Entity<Card>(entity =>
        {
            entity.ToTable("cards");
            entity.HasKey(c => c.Id);
            entity.Property(c => c.FrontText).HasMaxLength(200).IsRequired();
            entity.Property(c => c.BackText).HasMaxLength(500).IsRequired();
            entity.Property(c => c.Phonetic).HasMaxLength(100);
            entity.Property(c => c.ExampleSentence).HasMaxLength(500);
            entity.Property(c => c.Notes).HasMaxLength(1000);
            entity.Property(c => c.IsDeleted).IsConcurrencyToken();
            entity.Property(c => c.UpdatedAt).IsConcurrencyToken();
            entity.HasIndex(c => c.DeckId);
            entity.HasIndex(c => c.NextReviewAt);
            entity.HasIndex(c => c.UpdatedAt);

            entity.HasOne(c => c.Deck)
                .WithMany(d => d.Cards)
                .HasForeignKey(c => c.DeckId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasQueryFilter(c => !c.IsDeleted);
        });

        builder.Entity<ReviewLog>(entity =>
        {
            entity.ToTable("review_logs");
            entity.HasKey(r => r.Id);
            entity.HasIndex(r => r.CardId);
            entity.HasIndex(r => r.UserId);
            entity.HasIndex(r => r.ReviewedAt);

            entity.HasOne(r => r.Card)
                .WithMany(c => c.ReviewLogs)
                .HasForeignKey(r => r.CardId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasQueryFilter(r => !r.IsDeleted);
        });

        // --- Learning Content ---

        builder.Entity<Course>(entity =>
        {
            entity.ToTable("courses");
            entity.HasKey(c => c.Id);
            entity.Property(c => c.Slug).HasMaxLength(120).IsRequired();
            entity.Property(c => c.Title).HasMaxLength(160).IsRequired();
            entity.Property(c => c.Description).HasMaxLength(1000);
            entity.Property(c => c.Level).HasMaxLength(50).IsRequired();
            entity.Property(c => c.CoverImageUrl).HasMaxLength(500);
            entity.HasIndex(c => c.Slug).IsUnique();
            entity.HasIndex(c => new { c.Status, c.SortOrder });
            entity.HasQueryFilter(c => !c.IsDeleted);
        });

        builder.Entity<Unit>(entity =>
        {
            entity.ToTable("units");
            entity.HasKey(u => u.Id);
            entity.Property(u => u.Title).HasMaxLength(160).IsRequired();
            entity.Property(u => u.Description).HasMaxLength(1000);
            entity.HasIndex(u => new { u.CourseId, u.SortOrder });

            entity.HasOne(u => u.Course)
                .WithMany(c => c.Units)
                .HasForeignKey(u => u.CourseId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasQueryFilter(u => !u.IsDeleted);
        });

        builder.Entity<Lesson>(entity =>
        {
            entity.ToTable("lessons");
            entity.HasKey(l => l.Id);
            entity.Property(l => l.Title).HasMaxLength(160).IsRequired();
            entity.Property(l => l.Description).HasMaxLength(1000);
            entity.Property(l => l.VocabularyJson).HasColumnType(jsonColumnType);
            entity.HasIndex(l => new { l.UnitId, l.SortOrder });

            entity.HasOne(l => l.Unit)
                .WithMany(u => u.Lessons)
                .HasForeignKey(l => l.UnitId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasQueryFilter(l => !l.IsDeleted);
        });

        builder.Entity<Exercise>(entity =>
        {
            entity.ToTable("exercises");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Prompt).HasMaxLength(500).IsRequired();
            entity.Property(e => e.Explanation).HasMaxLength(1000);
            entity.Property(e => e.PayloadJson).HasColumnType(jsonColumnType).IsRequired();
            entity.HasIndex(e => new { e.LessonId, e.SortOrder });

            entity.HasOne(e => e.Lesson)
                .WithMany(l => l.Exercises)
                .HasForeignKey(e => e.LessonId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasQueryFilter(e => !e.IsDeleted);
        });

        // --- Progress & Gamification ---

        builder.Entity<LessonAttempt>(entity =>
        {
            entity.ToTable("lesson_attempts");
            entity.HasKey(a => a.Id);
            entity.Property(a => a.XpAwarded).IsConcurrencyToken();
            entity.Property(a => a.UpdatedAt).IsConcurrencyToken();
            entity.HasIndex(a => new { a.UserId, a.LessonId, a.CompletedAt });
            entity.HasIndex(a => new { a.UserId, a.UpdatedAt });

            entity.HasOne(a => a.Lesson)
                .WithMany(l => l.Attempts)
                .HasForeignKey(a => a.LessonId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasQueryFilter(a => !a.IsDeleted);
        });

        builder.Entity<PlacementSkip>(entity =>
        {
            entity.ToTable("placement_skips");
            entity.HasKey(s => s.Id);
            entity.HasIndex(s => new { s.UserId, s.LessonId }).IsUnique();
            entity.HasIndex(s => new { s.UserId, s.UpdatedAt });
            entity.HasOne(s => s.Lesson).WithMany().HasForeignKey(s => s.LessonId).OnDelete(DeleteBehavior.Cascade);
            entity.HasQueryFilter(s => !s.IsDeleted);
        });

        builder.Entity<UserProfileStats>(entity =>
        {
            entity.ToTable("user_profile_stats");
            entity.HasKey(s => s.Id);
            entity.Property(s => s.TimeZoneId).HasMaxLength(100).IsRequired().IsConcurrencyToken();
            entity.Property(s => s.TotalXp).IsConcurrencyToken();
            entity.Property(s => s.UpdatedAt).IsConcurrencyToken();
            entity.HasIndex(s => s.UserId).IsUnique();
            entity.HasIndex(s => s.TotalXp);
            entity.HasQueryFilter(s => !s.IsDeleted);
        });

        builder.Entity<StreakFreezeUsage>(entity =>
        {
            entity.ToTable("streak_freeze_usages");
            entity.HasKey(u => u.Id);
            entity.HasIndex(u => new { u.UserId, u.DateLocal }).IsUnique();
            entity.HasOne<AppUser>().WithMany().HasForeignKey(u => u.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<DailyActivity>(entity =>
        {
            entity.ToTable("daily_activities");
            entity.HasKey(d => d.Id);
            entity.Property(d => d.XpEarned).IsConcurrencyToken();
            entity.Property(d => d.LessonsCompleted).IsConcurrencyToken();
            entity.Property(d => d.UpdatedAt).IsConcurrencyToken();
            entity.HasIndex(d => new { d.UserId, d.ActivityDateLocal }).IsUnique();
            entity.HasIndex(d => new { d.ActivityDateLocal, d.XpEarned });
            entity.HasQueryFilter(d => !d.IsDeleted);
        });

        builder.Entity<Achievement>(entity =>
        {
            entity.ToTable("achievements");
            entity.HasKey(a => a.Id);
            entity.Property(a => a.Code).HasMaxLength(80).IsRequired();
            entity.Property(a => a.Title).HasMaxLength(160).IsRequired();
            entity.Property(a => a.Description).HasMaxLength(500).IsRequired();
            entity.Property(a => a.IconName).HasMaxLength(80).IsRequired();
            entity.HasIndex(a => a.Code).IsUnique();
            entity.HasQueryFilter(a => !a.IsDeleted);
        });

        builder.Entity<UserAchievement>(entity =>
        {
            entity.ToTable("user_achievements");
            entity.HasKey(ua => ua.Id);
            entity.HasIndex(ua => new { ua.UserId, ua.AchievementId }).IsUnique();

            entity.HasOne(ua => ua.Achievement)
                .WithMany(a => a.UserAchievements)
                .HasForeignKey(ua => ua.AchievementId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasQueryFilter(ua => !ua.IsDeleted);
        });

        // --- Admin & System ---

        builder.Entity<MediaAsset>(entity =>
        {
            entity.ToTable("media_assets");
            entity.HasKey(m => m.Id);
            entity.Property(m => m.StorageKey).HasMaxLength(300).IsRequired();
            entity.Property(m => m.Url).HasMaxLength(1000).IsRequired();
            entity.Property(m => m.ContentType).HasMaxLength(120).IsRequired();
            entity.HasIndex(m => m.StorageKey).IsUnique();
            entity.HasQueryFilter(m => !m.IsDeleted);
        });

        builder.Entity<AuditLog>(entity =>
        {
            entity.ToTable("audit_logs");
            entity.HasKey(a => a.Id);
            entity.Property(a => a.Action).HasMaxLength(120).IsRequired();
            entity.Property(a => a.EntityType).HasMaxLength(80).IsRequired();
            entity.Property(a => a.EntityId).HasMaxLength(100);
            entity.Property(a => a.IpAddress).HasMaxLength(64);
            entity.Property(a => a.MetadataJson).HasColumnType(jsonColumnType);
            entity.HasIndex(a => a.CreatedAt);
            entity.HasIndex(a => a.ActorUserId);
            entity.HasQueryFilter(a => !a.IsDeleted);
        });

        builder.Entity<AppSetting>(entity =>
        {
            entity.ToTable("app_settings");
            entity.HasKey(s => s.Id);
            entity.Property(s => s.Key).HasMaxLength(100).IsRequired();
            entity.Property(s => s.ValueJson).HasColumnType(jsonColumnType).IsRequired();
            entity.Property(s => s.Description).HasMaxLength(500);
            entity.HasIndex(s => s.Key).IsUnique();
            entity.HasQueryFilter(s => !s.IsDeleted);
        });

        // --- Economy & Shop (Giai đoạn 2) ---

        builder.Entity<Wallet>(entity =>
        {
            entity.ToTable("wallets");
            entity.HasKey(w => w.Id);
            entity.Property(w => w.RowVersion).IsConcurrencyToken();
            entity.HasIndex(w => w.UserId).IsUnique();
            entity.HasQueryFilter(w => !w.IsDeleted);
        });

        builder.Entity<WalletTransaction>(entity =>
        {
            entity.ToTable("wallet_transactions");
            entity.HasKey(t => t.Id);
            entity.Property(t => t.ReferenceId).HasMaxLength(120);
            entity.Property(t => t.IdempotencyKey).HasMaxLength(160).IsRequired();
            entity.Property(t => t.Note).HasMaxLength(300);
            entity.HasIndex(t => t.IdempotencyKey).IsUnique();
            entity.HasIndex(t => new { t.UserId, t.CreatedAt });
            entity.HasIndex(t => new { t.UserId, t.Currency, t.CreatedAt });

            entity.HasOne(t => t.Wallet)
                .WithMany(w => w.Transactions)
                .HasForeignKey(t => t.WalletId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasQueryFilter(t => !t.IsDeleted);
        });

        builder.Entity<ShopItem>(entity =>
        {
            entity.ToTable("shop_items");
            entity.HasKey(i => i.Id);
            entity.Property(i => i.Code).HasMaxLength(80).IsRequired();
            entity.Property(i => i.Name).HasMaxLength(140).IsRequired();
            entity.Property(i => i.Description).HasMaxLength(500).IsRequired();
            entity.Property(i => i.IconKey).HasMaxLength(80).IsRequired();
            entity.HasIndex(i => i.Code).IsUnique();
            entity.HasIndex(i => new { i.IsActive, i.SortOrder });
            entity.HasQueryFilter(i => !i.IsDeleted);
        });

        builder.Entity<UserInventoryItem>(entity =>
        {
            entity.ToTable("user_inventory_items");
            entity.HasKey(u => u.Id);
            entity.Property(u => u.Quantity).IsConcurrencyToken();
            entity.Property(u => u.ExpiresAtUtc).IsConcurrencyToken();
            entity.Property(u => u.IsDeleted).IsConcurrencyToken();
            entity.Property(u => u.UpdatedAt).IsConcurrencyToken();
            entity.HasIndex(u => new { u.UserId, u.ShopItemId }).IsUnique();

            entity.HasOne(u => u.ShopItem)
                .WithMany(i => i.InventoryItems)
                .HasForeignKey(u => u.ShopItemId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasQueryFilter(u => !u.IsDeleted);
        });

        // --- Nạp kim cương bằng chuyển khoản ---

        builder.Entity<TopUpPackage>(entity =>
        {
            entity.ToTable("top_up_packages");
            entity.Property(p => p.Code).HasMaxLength(40).IsRequired();
            entity.Property(p => p.Name).HasMaxLength(80).IsRequired();
            entity.HasIndex(p => p.Code).IsUnique();
            entity.HasQueryFilter(p => !p.IsDeleted);
        });

        // Không nối khóa ngoại tới tài khoản: xóa tài khoản vẫn phải giữ sổ tiền
        builder.Entity<PaymentOrder>(entity =>
        {
            entity.ToTable("payment_orders");
            entity.Property(o => o.Code).HasMaxLength(20).IsRequired();
            entity.Property(o => o.PackageName).HasMaxLength(80).IsRequired();
            entity.Property(o => o.IdempotencyKey).HasMaxLength(80).IsRequired();
            entity.Property(o => o.AdminNote).HasMaxLength(300);
            entity.HasIndex(o => o.Code).IsUnique();
            entity.HasIndex(o => new { o.UserId, o.IdempotencyKey }).IsUnique();
            entity.HasIndex(o => new { o.UserId, o.CreatedAt });
            entity.HasIndex(o => new { o.Status, o.CreatedAt });
            entity.HasQueryFilter(o => !o.IsDeleted);
        });

        builder.Entity<PaymentEvent>(entity =>
        {
            entity.ToTable("payment_events");
            entity.Property(e => e.SepayId).HasMaxLength(80).IsRequired();
            entity.Property(e => e.Fingerprint).HasMaxLength(64).IsRequired();
            entity.Property(e => e.Gateway).HasMaxLength(60).IsRequired();
            entity.Property(e => e.Content).HasMaxLength(500).IsRequired();
            entity.Property(e => e.ReferenceCode).HasMaxLength(120).IsRequired();
            entity.Property(e => e.ResolutionNote).HasMaxLength(300);
            entity.HasIndex(e => e.SepayId).IsUnique();
            entity.HasIndex(e => e.Fingerprint).IsUnique();
            entity.HasIndex(e => new { e.NeedsAttention, e.CreatedAt });
            entity.HasOne(e => e.Order).WithMany().HasForeignKey(e => e.OrderId).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(e => !e.IsDeleted);
        });

        // --- Năng lượng và gói Pro, Max ---

        builder.Entity<EnergyAccount>(entity =>
        {
            entity.ToTable("energy_accounts");
            entity.Property(a => a.RowVersion).IsConcurrencyToken();
            entity.HasIndex(a => a.UserId).IsUnique();
            entity.HasQueryFilter(a => !a.IsDeleted);
        });

        builder.Entity<EnergyTransaction>(entity =>
        {
            entity.ToTable("energy_transactions");
            entity.Property(t => t.IdempotencyKey).HasMaxLength(160).IsRequired();
            entity.Property(t => t.Note).HasMaxLength(300);
            entity.HasIndex(t => t.IdempotencyKey).IsUnique();
            entity.HasIndex(t => new { t.UserId, t.Reason, t.DateLocal });
            entity.HasIndex(t => new { t.UserId, t.LessonId });
            entity.HasIndex(t => new { t.Reason, t.CreatedAt });
            entity.HasQueryFilter(t => !t.IsDeleted);
        });

        builder.Entity<PlanPeriod>(entity =>
        {
            entity.ToTable("plan_periods");
            entity.Property(p => p.IdempotencyKey).HasMaxLength(160).IsRequired();
            entity.Property(p => p.Note).HasMaxLength(300);
            entity.HasIndex(p => p.IdempotencyKey).IsUnique();
            entity.HasIndex(p => new { p.UserId, p.EndsAtUtc });
            entity.HasIndex(p => p.EndsAtUtc);
            entity.HasQueryFilter(p => !p.IsDeleted);
        });

        builder.Entity<PlanUsage>(entity =>
        {
            entity.ToTable("plan_usages");
            entity.Property(u => u.Kind).HasMaxLength(40).IsRequired();
            entity.Property(u => u.UniqueKey).HasMaxLength(160).IsRequired();
            entity.Property(u => u.Detail).HasMaxLength(300);
            entity.HasIndex(u => u.UniqueKey).IsUnique();
            entity.HasIndex(u => new { u.UserId, u.Kind, u.CreatedAt });
            entity.HasQueryFilter(u => !u.IsDeleted);
        });

        builder.Entity<AiExplanation>(entity =>
        {
            entity.ToTable("ai_explanations");
            entity.Property(e => e.ContentKey).HasMaxLength(64).IsRequired();
            entity.Property(e => e.TextVi).HasMaxLength(2000).IsRequired();
            entity.Property(e => e.ProviderName).HasMaxLength(60).IsRequired();
            entity.HasIndex(e => new { e.ExerciseId, e.ContentKey }).IsUnique();
            entity.HasQueryFilter(e => !e.IsDeleted);
        });

        // --- Practice Center & Mistake Notebook (Giai đoạn 4) ---

        builder.Entity<ExerciseTag>(entity =>
        {
            entity.ToTable("exercise_tags");
            entity.HasKey(t => t.Id);
            entity.Property(t => t.Topic).HasMaxLength(120).IsRequired();
            entity.Property(t => t.GrammarNoteTitle).HasMaxLength(160);
            entity.Property(t => t.GrammarNoteBody).HasMaxLength(1000);
            entity.Property(t => t.GrammarExampleEn).HasMaxLength(300);
            entity.Property(t => t.GrammarExampleVi).HasMaxLength(300);
            entity.HasIndex(t => t.ExerciseId).IsUnique();
            entity.HasIndex(t => new { t.Skill, t.CefrLevel, t.Topic });

            entity.HasOne(t => t.Exercise)
                .WithMany()
                .HasForeignKey(t => t.ExerciseId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasQueryFilter(t => !t.IsDeleted);
        });

        builder.Entity<UserMistake>(entity =>
        {
            entity.ToTable("user_mistakes");
            entity.HasKey(m => m.Id);
            entity.Property(m => m.Topic).HasMaxLength(120).IsRequired();
            entity.HasIndex(m => new { m.UserId, m.ExerciseId }).IsUnique();
            entity.HasIndex(m => new { m.UserId, m.IsResolved, m.Skill });

            entity.HasOne(m => m.Exercise)
                .WithMany()
                .HasForeignKey(m => m.ExerciseId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasQueryFilter(m => !m.IsDeleted);
        });

        builder.Entity<LearnerItem>(entity =>
        {
            entity.ToTable("learner_items");
            entity.HasKey(i => new { i.UserId, i.Kind, i.Key });
            entity.Property(i => i.Kind).HasMaxLength(20);
            entity.Property(i => i.Key).HasMaxLength(80);
            entity.Property(i => i.Json).HasColumnType(jsonColumnType).IsRequired();
            entity.HasIndex(i => new { i.UserId, i.ReceivedAt });
        });

        builder.Entity<FeatureUse>(entity =>
        {
            entity.ToTable("feature_uses");
            entity.HasKey(u => new { u.UserId, u.Feature, u.Day });
            entity.Property(u => u.Feature).HasMaxLength(40);
            entity.HasIndex(u => u.Day);
        });

        builder.Entity<PracticeSessionLog>(entity =>
        {
            entity.ToTable("practice_session_logs");
            entity.HasKey(p => p.Id);
            entity.Property(p => p.XpAwarded).IsConcurrencyToken();
            entity.Property(p => p.UpdatedAt).IsConcurrencyToken();
            entity.Property(p => p.Topic).HasMaxLength(120);
            entity.HasIndex(p => new { p.UserId, p.CompletedAtUtc });
            entity.HasQueryFilter(p => !p.IsDeleted);
        });

        // --- Character Avatar & Profile Customization (Giai đoạn 5) ---

        builder.Entity<AvatarPart>(entity =>
        {
            entity.ToTable("avatar_parts");
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Code).HasMaxLength(80).IsRequired();
            entity.Property(p => p.Name).HasMaxLength(120).IsRequired().IsConcurrencyToken();
            entity.Property(p => p.SortOrder).IsConcurrencyToken();
            entity.Property(p => p.IsActive).IsConcurrencyToken();
            entity.Property(p => p.UpdatedAt).IsConcurrencyToken();
            entity.Property(p => p.AssetKey).HasMaxLength(120).IsRequired();
            entity.Property(p => p.PrimaryColorHex).HasMaxLength(16).IsRequired();
            entity.Property(p => p.SecondaryColorHex).HasMaxLength(16).IsRequired();
            entity.Property(p => p.ShopItemCode).HasMaxLength(80);
            entity.Property(p => p.RequiredAchievementCode).HasMaxLength(80);
            entity.HasIndex(p => p.Code).IsUnique();
            entity.HasIndex(p => new { p.Layer, p.SortOrder });
            entity.HasQueryFilter(p => !p.IsDeleted);
        });

        builder.Entity<UserAvatar>(entity =>
        {
            entity.ToTable("user_avatars");
            entity.HasKey(a => a.Id);
            entity.Property(a => a.BackgroundCode).HasMaxLength(80).IsRequired().IsConcurrencyToken();
            entity.Property(a => a.BodyCode).HasMaxLength(80).IsRequired().IsConcurrencyToken();
            entity.Property(a => a.FaceCode).HasMaxLength(80).IsRequired().IsConcurrencyToken();
            entity.Property(a => a.HairCode).HasMaxLength(80).IsRequired().IsConcurrencyToken();
            entity.Property(a => a.HatCode).HasMaxLength(80).IsConcurrencyToken();
            entity.Property(a => a.AccessoryCode).HasMaxLength(80).IsConcurrencyToken();
            entity.Property(a => a.FrameCode).HasMaxLength(80).IsConcurrencyToken();
            entity.Property(a => a.UpdatedAt).IsConcurrencyToken();
            entity.HasIndex(a => a.UserId).IsUnique();
            entity.HasQueryFilter(a => !a.IsDeleted);
        });

        builder.Entity<ProfileTitle>(entity =>
        {
            entity.ToTable("profile_titles");
            entity.HasKey(t => t.Id);
            entity.Property(t => t.Code).HasMaxLength(80).IsRequired();
            entity.Property(t => t.Name).HasMaxLength(120).IsRequired().IsConcurrencyToken();
            entity.Property(t => t.Description).HasMaxLength(300).IsRequired().IsConcurrencyToken();
            entity.Property(t => t.SortOrder).IsConcurrencyToken();
            entity.Property(t => t.IsActive).IsConcurrencyToken();
            entity.Property(t => t.UpdatedAt).IsConcurrencyToken();
            entity.Property(t => t.ShopItemCode).HasMaxLength(80);
            entity.HasIndex(t => t.Code).IsUnique();
            entity.HasQueryFilter(t => !t.IsDeleted);
        });

        builder.Entity<UserProfileCustomization>(entity =>
        {
            entity.ToTable("user_profile_customizations");
            entity.HasKey(u => u.Id);
            entity.Property(u => u.Username).HasMaxLength(40).IsRequired().IsConcurrencyToken();
            entity.Property(u => u.FriendCode).HasMaxLength(16).IsRequired();
            entity.Property(u => u.SelectedTitleCode).HasMaxLength(80).IsConcurrencyToken();
            entity.Property(u => u.UpdatedAt).IsConcurrencyToken();
            entity.Property(u => u.ShowcasedAchievementIdsJson).HasColumnType(jsonColumnType).IsRequired();
            entity.HasIndex(u => u.UserId).IsUnique();
            entity.HasIndex(u => u.Username).IsUnique();
            entity.HasIndex(u => u.FriendCode).IsUnique();
            entity.HasQueryFilter(u => !u.IsDeleted);
        });

        // --- Achievements 2.0, Quests & Activity Events (Giai đoạn 6) ---

        builder.Entity<QuestDefinition>(entity =>
        {
            entity.ToTable("quest_definitions");
            entity.HasKey(q => q.Id);
            entity.Property(q => q.Code).HasMaxLength(80).IsRequired();
            entity.Property(q => q.Title).HasMaxLength(160).IsRequired().IsConcurrencyToken();
            entity.Property(q => q.Description).HasMaxLength(400).IsRequired();
            entity.Property(q => q.RewardItemCode).HasMaxLength(80);
            entity.Property(q => q.TargetValue).IsConcurrencyToken();
            entity.Property(q => q.RewardCoins).IsConcurrencyToken();
            entity.Property(q => q.RewardGems).IsConcurrencyToken();
            entity.Property(q => q.IsActive).IsConcurrencyToken();
            entity.Property(q => q.SortOrder).IsConcurrencyToken();
            entity.Property(q => q.UpdatedAt).IsConcurrencyToken();
            entity.HasIndex(q => q.Code).IsUnique();
            entity.HasIndex(q => new { q.Period, q.SortOrder });
            entity.HasQueryFilter(q => !q.IsDeleted);
        });

        builder.Entity<UserQuestProgress>(entity =>
        {
            entity.ToTable("user_quest_progresses");
            entity.HasKey(p => p.Id);
            entity.Property(p => p.PeriodKey).HasMaxLength(20).IsRequired();
            entity.HasIndex(p => new { p.UserId, p.QuestDefinitionId, p.PeriodKey }).IsUnique();

            entity.HasOne(p => p.QuestDefinition)
                .WithMany()
                .HasForeignKey(p => p.QuestDefinitionId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasQueryFilter(p => !p.IsDeleted);
        });

        builder.Entity<ActivityEvent>(entity =>
        {
            entity.ToTable("activity_events");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.PayloadJson).HasColumnType(jsonColumnType).IsRequired();
            entity.Property(e => e.DedupeKey).HasMaxLength(180).IsRequired();
            entity.HasIndex(e => e.DedupeKey).IsUnique();
            entity.HasIndex(e => new { e.UserId, e.CreatedAt });
            entity.HasQueryFilter(e => !e.IsDeleted);
        });

        // --- Social: Friends, Follow & Reports (Giai đoạn 7) ---

        builder.Entity<Friendship>(entity =>
        {
            entity.ToTable("friendships");
            entity.HasKey(f => f.Id);
            entity.HasIndex(f => new { f.UserAId, f.UserBId }).IsUnique();
            entity.HasIndex(f => new { f.UserAId, f.Status });
            entity.HasIndex(f => new { f.UserBId, f.Status });
            entity.HasQueryFilter(f => !f.IsDeleted);
        });

        builder.Entity<Follow>(entity =>
        {
            entity.ToTable("follows");
            entity.HasKey(f => f.Id);
            entity.HasIndex(f => new { f.FollowerId, f.FolloweeId }).IsUnique();
            entity.HasIndex(f => f.FolloweeId);
            entity.HasQueryFilter(f => !f.IsDeleted);
        });

        builder.Entity<UserReport>(entity =>
        {
            entity.ToTable("user_reports");
            entity.HasKey(r => r.Id);
            entity.Property(r => r.Details).HasMaxLength(500);
            entity.HasIndex(r => new { r.Status, r.CreatedAt });
            entity.HasIndex(r => new { r.ReporterUserId, r.ReportedUserId, r.CreatedAt });
            entity.HasQueryFilter(r => !r.IsDeleted);
        });

        // --- System-Generated Feed Reactions (Giai đoạn 8) ---

        builder.Entity<ActivityReaction>(entity =>
        {
            entity.ToTable("activity_reactions");
            entity.HasKey(r => r.Id);
            entity.HasIndex(r => new { r.ActivityEventId, r.UserId }).IsUnique();
            entity.HasIndex(r => r.ActivityEventId);

            entity.HasOne(r => r.ActivityEvent)
                .WithMany()
                .HasForeignKey(r => r.ActivityEventId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasQueryFilter(r => !r.IsDeleted);
        });

        // --- Friend Gifts, Friend Streaks & Friends Quests (Giai đoạn 9) ---

        builder.Entity<FriendGift>(entity =>
        {
            entity.ToTable("friend_gifts");
            entity.HasKey(g => g.Id);
            entity.Property(g => g.GiftCode).HasMaxLength(80).IsRequired();
            entity.Property(g => g.GiftName).HasMaxLength(140).IsRequired();
            entity.Property(g => g.PresetMessageCode).HasMaxLength(60).IsRequired();
            entity.Property(g => g.IdempotencyKey).HasMaxLength(160).IsRequired();
            entity.HasIndex(g => g.IdempotencyKey).IsUnique();
            entity.HasIndex(g => new { g.SenderUserId, g.CreatedAt });
            entity.HasIndex(g => new { g.ReceiverUserId, g.Status, g.CreatedAt });
            entity.HasQueryFilter(g => !g.IsDeleted);
        });

        builder.Entity<FriendStreak>(entity =>
        {
            entity.ToTable("friend_streaks");
            entity.HasKey(s => s.Id);
            entity.HasIndex(s => new { s.UserAId, s.UserBId }).IsUnique();
            entity.HasQueryFilter(s => !s.IsDeleted);
        });

        builder.Entity<FriendsQuest>(entity =>
        {
            entity.ToTable("friends_quests");
            entity.HasKey(q => q.Id);
            entity.Property(q => q.WeekKey).HasMaxLength(16).IsRequired();
            entity.Property(q => q.Title).HasMaxLength(180).IsRequired();
            entity.HasIndex(q => new { q.UserAId, q.UserBId, q.WeekKey }).IsUnique();
            entity.HasIndex(q => q.WeekKey);
            entity.HasQueryFilter(q => !q.IsDeleted);
        });

        // --- Seasonal Events (Giai đoạn 10) ---

        builder.Entity<SeasonalEvent>(entity =>
        {
            entity.ToTable("seasonal_events");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Code).HasMaxLength(80).IsRequired();
            entity.Property(e => e.Name).HasMaxLength(160).IsRequired();
            entity.Property(e => e.Description).HasMaxLength(600).IsRequired();
            entity.Property(e => e.TimeZoneId).HasMaxLength(80).IsRequired();
            entity.Property(e => e.CurrencyCode).HasMaxLength(60).IsRequired();
            entity.Property(e => e.CurrencyName).HasMaxLength(80).IsRequired();
            entity.Property(e => e.CurrencyEmoji).HasMaxLength(16).IsRequired();
            entity.Property(e => e.BannerTitle).HasMaxLength(160).IsRequired();
            entity.Property(e => e.BannerSubtitle).HasMaxLength(300).IsRequired();
            entity.Property(e => e.AccentHexLight).HasMaxLength(16).IsRequired();
            entity.Property(e => e.AccentHexDark).HasMaxLength(16).IsRequired();
            entity.Property(e => e.SurfaceTintHexLight).HasMaxLength(16).IsRequired();
            entity.Property(e => e.SurfaceTintHexDark).HasMaxLength(16).IsRequired();
            entity.Property(e => e.MascotHatKey).HasMaxLength(60).IsRequired();
            entity.Property(e => e.SoundThemeKey).HasMaxLength(60).IsRequired();
            entity.HasIndex(e => e.Code).IsUnique();
            entity.HasIndex(e => new { e.Status, e.StartsAtUtc, e.EndsAtUtc });
            entity.HasQueryFilter(e => !e.IsDeleted);
        });

        builder.Entity<EventTask>(entity =>
        {
            entity.ToTable("event_tasks");
            entity.HasKey(t => t.Id);
            entity.Property(t => t.Code).HasMaxLength(80).IsRequired();
            entity.Property(t => t.Title).HasMaxLength(160).IsRequired();
            entity.Property(t => t.Description).HasMaxLength(400).IsRequired();
            entity.HasIndex(t => new { t.SeasonalEventId, t.Code }).IsUnique();

            entity.HasOne(t => t.SeasonalEvent)
                .WithMany(e => e.Tasks)
                .HasForeignKey(t => t.SeasonalEventId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasQueryFilter(t => !t.IsDeleted);
        });

        builder.Entity<EventRewardTier>(entity =>
        {
            entity.ToTable("event_reward_tiers");
            entity.HasKey(t => t.Id);
            entity.Property(t => t.Title).HasMaxLength(160).IsRequired();
            entity.Property(t => t.RewardItemCode).HasMaxLength(80);
            entity.HasIndex(t => new { t.SeasonalEventId, t.TierOrder }).IsUnique();

            entity.HasOne(t => t.SeasonalEvent)
                .WithMany(e => e.RewardTiers)
                .HasForeignKey(t => t.SeasonalEventId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasQueryFilter(t => !t.IsDeleted);
        });

        builder.Entity<EventShopItem>(entity =>
        {
            entity.ToTable("event_shop_items");
            entity.HasKey(i => i.Id);
            entity.Property(i => i.Code).HasMaxLength(80).IsRequired();
            entity.Property(i => i.Name).HasMaxLength(160).IsRequired();
            entity.Property(i => i.Description).HasMaxLength(400).IsRequired();
            entity.Property(i => i.RewardItemCode).HasMaxLength(80);
            entity.HasIndex(i => new { i.SeasonalEventId, i.Code }).IsUnique();

            entity.HasOne(i => i.SeasonalEvent)
                .WithMany(e => e.ShopItems)
                .HasForeignKey(i => i.SeasonalEventId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasQueryFilter(i => !i.IsDeleted);
        });

        builder.Entity<UserEventProgress>(entity =>
        {
            entity.ToTable("user_event_progresses");
            entity.HasKey(p => p.Id);
            entity.Property(p => p.ClaimedTaskCodesJson).HasColumnType(jsonColumnType).IsRequired();
            entity.Property(p => p.ClaimedTierOrdersJson).HasColumnType(jsonColumnType).IsRequired();
            entity.Property(p => p.PurchasedShopCountsJson).HasColumnType(jsonColumnType).IsRequired();
            entity.HasIndex(p => new { p.UserId, p.SeasonalEventId }).IsUnique();
            entity.Property(p => p.Version).IsConcurrencyToken();

            entity.HasOne(p => p.SeasonalEvent)
                .WithMany()
                .HasForeignKey(p => p.SeasonalEventId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasQueryFilter(p => !p.IsDeleted);
        });

        builder.Entity<EventClaim>(entity =>
        {
            entity.ToTable("event_claims");
            entity.HasKey(c => c.Id);
            entity.Property(c => c.Kind).HasMaxLength(16).IsRequired();
            entity.Property(c => c.RefKey).HasMaxLength(160).IsRequired();
            entity.Property(c => c.ResponseJson).HasColumnType(jsonColumnType).IsRequired();
            entity.HasIndex(c => new { c.UserId, c.SeasonalEventId, c.Kind, c.RefKey }).IsUnique();
            entity.HasQueryFilter(c => !c.IsDeleted);
        });

        builder.Entity<EventDailyGift>(entity =>
        {
            entity.ToTable("event_daily_gifts");
            entity.HasKey(g => g.Id);
            entity.HasIndex(g => new { g.SeasonalEventId, g.Step }).IsUnique();
            entity.HasOne(g => g.SeasonalEvent)
                .WithMany(e => e.DailyGifts)
                .HasForeignKey(g => g.SeasonalEventId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasQueryFilter(g => !g.IsDeleted);
        });

        // --- League 2.0 & Anti-Cheat Anomaly Flags (Giai đoạn 11) ---

        builder.Entity<LeagueSeason>(entity =>
        {
            entity.ToTable("league_seasons");
            entity.HasKey(s => s.Id);
            entity.Property(s => s.WeekKey).HasMaxLength(16).IsRequired();
            entity.HasIndex(s => s.WeekKey).IsUnique();
            entity.HasIndex(s => new { s.IsFinalized, s.EndsAtUtc });
            entity.HasQueryFilter(s => !s.IsDeleted);
        });

        builder.Entity<LeagueGroup>(entity =>
        {
            entity.ToTable("league_groups");
            entity.HasKey(g => g.Id);
            entity.HasIndex(g => new { g.LeagueSeasonId, g.Tier, g.GroupNumber }).IsUnique();

            entity.HasOne(g => g.Season)
                .WithMany(s => s.Groups)
                .HasForeignKey(g => g.LeagueSeasonId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasQueryFilter(g => !g.IsDeleted);
        });

        builder.Entity<LeagueMember>(entity =>
        {
            entity.ToTable("league_members");
            entity.HasKey(m => m.Id);
            entity.Property(m => m.WeeklyXp).IsConcurrencyToken();
            entity.Property(m => m.RewardClaimed).IsConcurrencyToken();
            entity.Property(m => m.IsDisqualified).IsConcurrencyToken();
            entity.Property(m => m.UpdatedAt).IsConcurrencyToken();
            entity.HasIndex(m => new { m.LeagueSeasonId, m.UserId }).IsUnique();
            entity.HasIndex(m => new { m.LeagueGroupId, m.WeeklyXp });

            entity.HasOne(m => m.Group)
                .WithMany(g => g.Members)
                .HasForeignKey(m => m.LeagueGroupId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasQueryFilter(m => !m.IsDeleted);
        });

        builder.Entity<JobRun>(entity =>
        {
            entity.ToTable("job_runs");
            entity.HasKey(j => j.Id);
            entity.Property(j => j.JobName).HasMaxLength(60).IsRequired();
            entity.Property(j => j.Summary).HasMaxLength(1000);
            entity.Property(j => j.Error).HasMaxLength(1000);
            entity.HasIndex(j => j.StartedAtUtc);
            // Khóa chống chạy trùng: mỗi việc chỉ có tối đa một dòng Running (0)
            entity.HasIndex(j => j.JobName).IsUnique().HasFilter("\"Status\" = 0");
        });

        builder.Entity<AppRelease>(entity =>
        {
            entity.ToTable("app_releases");
            entity.HasKey(r => r.Id);
            entity.Property(r => r.Version).HasMaxLength(32).IsRequired();
            entity.Property(r => r.Platform).HasMaxLength(16).IsRequired();
            entity.Property(r => r.SourceNotes).HasMaxLength(20000);
            entity.Property(r => r.NotesVi).HasMaxLength(8000);
            entity.Property(r => r.NotesEn).HasMaxLength(8000);
            entity.Property(r => r.Reason).HasMaxLength(300);
            entity.Property(r => r.FilesJson).HasColumnType(jsonColumnType).IsRequired();
            entity.Property(r => r.PageUrl).HasMaxLength(500);
            entity.HasIndex(r => new { r.Version, r.Platform }).IsUnique();
        });

        builder.Entity<AppPlatformSupport>(entity =>
        {
            entity.ToTable("app_platform_supports");
            entity.HasKey(s => s.Id);
            entity.Property(s => s.Platform).HasMaxLength(16).IsRequired();
            entity.Property(s => s.MinOs).HasMaxLength(40);
            entity.Property(s => s.TestedOs).HasMaxLength(40);
            entity.Property(s => s.NoteVi).HasMaxLength(500);
            entity.Property(s => s.NoteEn).HasMaxLength(500);
            entity.Property(s => s.MinimumVersion).HasMaxLength(32);
            entity.Property(s => s.NudgeVi).HasMaxLength(240);
            entity.Property(s => s.NudgeEn).HasMaxLength(240);
            entity.HasIndex(s => s.Platform).IsUnique();
        });

        builder.Entity<StoreListing>(entity =>
        {
            entity.ToTable("store_listings");
            entity.HasKey(s => s.Id);
            entity.Property(s => s.Name).HasMaxLength(80).IsRequired();
            entity.Property(s => s.Platform).HasMaxLength(16).IsRequired();
            entity.Property(s => s.Version).HasMaxLength(32);
            entity.Property(s => s.Link).HasMaxLength(500);
            entity.Property(s => s.Note).HasMaxLength(500);
            entity.HasQueryFilter(s => !s.IsDeleted);
        });

        builder.Entity<XpAnomalyFlag>(entity =>
        {
            entity.ToTable("xp_anomaly_flags");
            entity.HasKey(f => f.Id);
            entity.Property(f => f.WeekKey).HasMaxLength(16).IsRequired();
            entity.Property(f => f.Reason).HasMaxLength(400).IsRequired();
            entity.HasIndex(f => new { f.Status, f.CreatedAt });
            entity.HasIndex(f => new { f.UserId, f.WeekKey });
            entity.HasQueryFilter(f => !f.IsDeleted);
        });

        // --- Personalization & Proficiency (Giai đoạn 12) ---

        builder.Entity<UserLearningGoal>(entity =>
        {
            entity.ToTable("user_learning_goals");
            entity.HasKey(g => g.Id);
            entity.HasIndex(g => g.UserId).IsUnique();
            entity.HasQueryFilter(g => !g.IsDeleted);
        });

        builder.Entity<ProficiencySnapshot>(entity =>
        {
            entity.ToTable("proficiency_snapshots");
            entity.HasKey(s => s.Id);
            entity.Property(s => s.Source).HasMaxLength(60).IsRequired();
            entity.HasIndex(s => new { s.UserId, s.RecordedAtUtc });
            entity.HasQueryFilter(s => !s.IsDeleted);
        });

        // --- Rich Content Library (Giai đoạn 13) ---

        builder.Entity<StoryReading>(entity =>
        {
            entity.ToTable("story_readings");
            entity.HasKey(s => s.Id);
            entity.Property(s => s.Slug).HasMaxLength(120).IsRequired();
            entity.Property(s => s.Title).HasMaxLength(180).IsRequired();
            entity.Property(s => s.Subtitle).HasMaxLength(300).IsRequired();
            entity.Property(s => s.Topic).HasMaxLength(100).IsRequired();
            entity.Property(s => s.LinesJson).HasColumnType(jsonColumnType).IsRequired();
            entity.Property(s => s.QuestionsJson).HasColumnType(jsonColumnType).IsRequired();
            entity.Property(s => s.IsPublished).IsConcurrencyToken();
            entity.Property(s => s.UpdatedAt).IsConcurrencyToken();
            entity.HasIndex(s => s.Slug).IsUnique();
            entity.HasIndex(s => new { s.IsPublished, s.CefrLevel });
            entity.HasQueryFilter(s => !s.IsDeleted);
        });

        builder.Entity<DictionaryEntry>(entity =>
        {
            entity.ToTable("dictionary_entries");
            entity.HasKey(d => d.Id);
            entity.Property(d => d.Word).HasMaxLength(100).IsRequired();
            entity.Property(d => d.Ipa).HasMaxLength(100).IsRequired();
            entity.Property(d => d.PartOfSpeech).HasMaxLength(40).IsRequired();
            entity.Property(d => d.MeaningVi).HasMaxLength(300).IsRequired();
            entity.Property(d => d.ExampleEn).HasMaxLength(400);
            entity.Property(d => d.ExampleVi).HasMaxLength(400);
            entity.Property(d => d.IsDeleted).IsConcurrencyToken();
            entity.Property(d => d.UpdatedAt).IsConcurrencyToken();
            entity.HasIndex(d => d.Word).IsUnique();
            entity.HasQueryFilter(d => !d.IsDeleted);
        });

        builder.Entity<DailyWordIdiom>(entity =>
        {
            entity.ToTable("daily_word_idioms");
            entity.HasKey(d => d.Id);
            entity.Property(d => d.Expression).HasMaxLength(160).IsRequired();
            entity.Property(d => d.Ipa).HasMaxLength(160).IsRequired();
            entity.Property(d => d.MeaningVi).HasMaxLength(300).IsRequired();
            entity.Property(d => d.ExampleEn).HasMaxLength(400).IsRequired();
            entity.Property(d => d.ExampleVi).HasMaxLength(400).IsRequired();
            entity.Property(d => d.UsageTipVi).HasMaxLength(400);
            entity.Property(d => d.IsDeleted).IsConcurrencyToken();
            entity.Property(d => d.UpdatedAt).IsConcurrencyToken();
            entity.HasIndex(d => new { d.FeatureDate, d.IsIdiom });
            entity.HasQueryFilter(d => !d.IsDeleted);
        });

        // --- Notifications & Device Tokens (Giai đoạn 14) ---

        builder.Entity<UserDeviceToken>(entity =>
        {
            entity.ToTable("user_device_tokens");
            entity.HasKey(t => t.Id);
            entity.Property(t => t.Token).HasMaxLength(512).IsRequired();
            entity.Property(t => t.DeviceName).HasMaxLength(120);
            entity.HasIndex(t => t.Token).IsUnique();
            entity.HasIndex(t => new { t.UserId, t.IsActive });
            entity.HasQueryFilter(t => !t.IsDeleted);
        });

        builder.Entity<NotificationPreference>(entity =>
        {
            entity.ToTable("notification_preferences");
            entity.HasKey(p => p.Id);
            entity.Property(p => p.DailyReminderTimeLocal).HasMaxLength(10).IsRequired();
            entity.Property(p => p.QuietHoursStartLocal).HasMaxLength(10).IsRequired();
            entity.Property(p => p.QuietHoursEndLocal).HasMaxLength(10).IsRequired();
            entity.Property(p => p.TimeZoneId).HasMaxLength(80).IsRequired();
            entity.HasIndex(p => p.UserId).IsUnique();
            entity.HasQueryFilter(p => !p.IsDeleted);
        });

        builder.Entity<PasswordResetCode>(e =>
        {
            e.ToTable("password_reset_codes");
            e.Property(x => x.CodeHash).HasMaxLength(128);
            e.HasIndex(x => new { x.UserId, x.CreatedAt });
        });

        // Null không bị tính là trùng nên chỉ chặn những thông báo có khóa
        builder.Entity<NotificationLog>().HasIndex(x => new { x.UserId, x.DedupeKey }).IsUnique();
        builder.Entity<NotificationLog>().Property(x => x.DedupeKey).HasMaxLength(120);

        builder.Entity<NotificationLog>(entity =>
        {
            entity.ToTable("notification_logs");
            entity.HasKey(l => l.Id);
            entity.Property(l => l.Title).HasMaxLength(200).IsRequired();
            entity.Property(l => l.Body).HasMaxLength(500).IsRequired();
            entity.HasIndex(l => new { l.UserId, l.SentDateLocal });
            entity.HasIndex(l => new { l.UserId, l.SentAtUtc });
            entity.HasQueryFilter(l => !l.IsDeleted);
        });

        // --- AI Tutor (Giai đoạn 15) ---

        builder.Entity<AiTutorSession>(entity =>
        {
            entity.ToTable("ai_tutor_sessions");
            entity.HasKey(s => s.Id);
            entity.Property(s => s.ScenarioCode).HasMaxLength(80).IsRequired();
            entity.Property(s => s.ScenarioTitle).HasMaxLength(200).IsRequired();
            entity.Property(s => s.PersonaName).HasMaxLength(80).IsRequired();
            entity.Property(s => s.CefrLevel).HasMaxLength(10).IsRequired();
            entity.Property(s => s.EstimatedCostUsd).HasPrecision(12, 6);
            entity.HasIndex(s => new { s.UserId, s.CreatedAt });
            entity.HasQueryFilter(s => !s.IsDeleted);
        });

        builder.Entity<AiTutorMessage>(entity =>
        {
            entity.ToTable("ai_tutor_messages");
            entity.HasKey(m => m.Id);
            entity.Property(m => m.Content).HasMaxLength(2000).IsRequired();
            entity.Property(m => m.GentleCorrectionJson).HasColumnType(jsonColumnType);
            entity.Property(m => m.EstimatedCostUsd).HasPrecision(12, 6);
            entity.Property(m => m.ProviderName).HasMaxLength(80).IsRequired();
            entity.Property(m => m.ClientIdempotencyKey).HasMaxLength(160);
            entity.HasIndex(m => new { m.SessionId, m.CreatedAt });
            entity.HasIndex(m => new { m.SessionId, m.ClientIdempotencyKey });

            entity.HasOne(m => m.Session)
                .WithMany(s => s.Messages)
                .HasForeignKey(m => m.SessionId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasQueryFilter(m => !m.IsDeleted);
        });

        builder.Entity<AiTutorUsageLog>(entity =>
        {
            entity.ToTable("ai_tutor_usage_logs");
            entity.HasKey(u => u.Id);
            entity.Property(u => u.TotalEstimatedCostUsd).HasPrecision(12, 6);
            entity.HasIndex(u => new { u.UserId, u.UsageDateUtc }).IsUnique();
            entity.HasIndex(u => u.UsageDateUtc);
            entity.HasQueryFilter(u => !u.IsDeleted);
        });

        builder.Entity<AiModelDay>(entity =>
        {
            entity.ToTable("ai_model_days");
            entity.HasKey(d => new { d.Model, d.Day });
            entity.Property(d => d.Model).HasMaxLength(80);
        });

        builder.Entity<AiModelCall>(entity =>
        {
            entity.ToTable("ai_model_calls");
            entity.HasKey(c => c.Id);
            entity.Property(c => c.Model).HasMaxLength(80).IsRequired();
            entity.Property(c => c.Outcome).HasMaxLength(20).IsRequired();
            entity.HasIndex(c => c.AtUtc);
        });

        builder.Entity<AiMemory>(entity =>
        {
            entity.ToTable("ai_memories");
            entity.HasKey(m => m.Id);
            entity.Property(m => m.Text).HasMaxLength(160).IsRequired();
            entity.HasIndex(m => new { m.UserId, m.CreatedAtUtc });
        });

        builder.Entity<AiReport>(entity =>
        {
            entity.ToTable("ai_reports");
            entity.HasKey(r => r.Id);
            entity.Property(r => r.AiText).HasMaxLength(2000).IsRequired();
            entity.Property(r => r.AskedText).HasMaxLength(2000);
            entity.HasIndex(r => new { r.Status, r.CreatedAt });
            entity.HasIndex(r => new { r.UserId, r.SubjectId });
            entity.HasQueryFilter(r => !r.IsDeleted);
        });

        // --- Admin 2.0 Notification Campaigns (Giai đoạn 16) ---

        builder.Entity<NotificationCampaign>(entity =>
        {
            entity.ToTable("notification_campaigns");
            entity.HasKey(c => c.Id);
            entity.Property(c => c.Title).HasMaxLength(200).IsRequired();
            entity.Property(c => c.Body).HasMaxLength(600).IsRequired();
            entity.Property(c => c.AudienceSegment).HasMaxLength(40).IsRequired();
            entity.Property(c => c.Status).HasMaxLength(30).IsRequired();
            entity.HasIndex(c => new { c.Status, c.CreatedAt });
            entity.HasQueryFilter(c => !c.IsDeleted);
        });

        // --- Privacy & Compliance (Giai đoạn 17) ---

        builder.Entity<UserPrivacyCompliance>(entity =>
        {
            entity.ToTable("user_privacy_compliances");
            entity.HasKey(p => p.Id);
            entity.Property(p => p.PolicyVersionAccepted).HasMaxLength(40).IsRequired();
            entity.Property(p => p.DeletionReason).HasMaxLength(400);
            entity.Property(p => p.AiConsentVersion).HasMaxLength(40);
            entity.HasIndex(p => p.UserId).IsUnique();
            entity.HasIndex(p => p.ScheduledAnonymizationAtUtc);
            entity.HasQueryFilter(p => !p.IsDeleted);
        });
    }
}
