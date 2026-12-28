using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Services;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Local.Persistence;
using VinaFlash.Infrastructure.Local.Repositories;
using FluentAssertions;

namespace VinaFlash.Tests.Integration;

public sealed class SqliteLocalStorageTests : IAsyncLifetime
{
    private readonly string _dbPath = Path.Combine(
        Path.GetTempPath(),
        $"vinaflash_test_{Guid.NewGuid():N}.db3");

    private LocalDbContext _dbContext = null!;
    private FakeDateTimeProvider _clock = null!;
    private SqliteDeckRepository _deckRepo = null!;
    private SqliteCardRepository _cardRepo = null!;
    private SqliteReviewLogRepository _reviewLogRepo = null!;
    private LocalDatabaseSeeder _seeder = null!;

    public Task InitializeAsync()
    {
        _clock = new FakeDateTimeProvider(new DateTime(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc));
        _dbContext = new LocalDbContext(new LocalDatabaseOptions(_dbPath));
        _deckRepo = new SqliteDeckRepository(_dbContext, _clock);
        _cardRepo = new SqliteCardRepository(_dbContext, _clock);
        _reviewLogRepo = new SqliteReviewLogRepository(_dbContext);
        _seeder = new LocalDatabaseSeeder(_dbContext, _deckRepo, _cardRepo, _clock);
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        await _dbContext.DisposeAsync();
        if (File.Exists(_dbPath))
        {
            File.Delete(_dbPath);
        }
    }

    [Fact]
    public async Task Seeder_CreatesThreeDecksAndThirtyCards_AndIsIdempotent()
    {
        await _seeder.SeedAsync();
        await _seeder.SeedAsync(); // Gọi lại lần 2 không được nhân đôi dữ liệu

        var decks = await _deckRepo.GetAllAsync();
        decks.Should().HaveCount(3);

        int totalCards = 0;
        foreach (var deck in decks)
        {
            var cards = await _cardRepo.GetByDeckIdAsync(deck.Id);
            cards.Should().HaveCount(10);
            totalCards += cards.Count;
        }

        totalCards.Should().Be(30);
    }

    [Fact]
    public async Task DeckRepository_CrudAndSoftDelete_PreservesSyncMetadata()
    {
        var deck = new Deck
        {
            Name = "TOEIC 600",
            Description = "Từ vựng TOEIC cơ bản",
            DailyNewCardLimit = 15,
            CreatedAt = _clock.UtcNow,
            UpdatedAt = _clock.UtcNow
        };

        await _deckRepo.AddAsync(deck);

        var loaded = await _deckRepo.GetByIdAsync(deck.Id);
        loaded.Should().NotBeNull();
        loaded!.Name.Should().Be("TOEIC 600");

        var beforeDelete = _clock.UtcNow;
        _clock.Advance(TimeSpan.FromMinutes(5));
        await _deckRepo.SoftDeleteAsync(deck.Id);

        // Không xuất hiện trong query thông thường
        (await _deckRepo.GetByIdAsync(deck.Id)).Should().BeNull();
        (await _deckRepo.GetAllAsync()).Should().NotContain(d => d.Id == deck.Id);

        // Nhưng VẪN xuất hiện trong GetUpdatedSinceAsync để đồng bộ xóa lên server
        var syncDelta = await _deckRepo.GetUpdatedSinceAsync(beforeDelete);
        syncDelta.Should().ContainSingle(d => d.Id == deck.Id && d.IsDeleted);
    }

    [Fact]
    public async Task ReviewFlow_PersistsUpdatedSm2CardAndCountsNewCardsReviewedToday()
    {
        var scheduler = new Sm2Scheduler();
        var deck = new Deck { Name = "Test Deck", CreatedAt = _clock.UtcNow, UpdatedAt = _clock.UtcNow };
        await _deckRepo.AddAsync(deck);

        var card1 = new Card
        {
            DeckId = deck.Id,
            FrontText = "resilient",
            BackText = "kiên cường",
            CreatedAt = _clock.UtcNow,
            UpdatedAt = _clock.UtcNow
        };
        var card2 = new Card
        {
            DeckId = deck.Id,
            FrontText = "pragmatic",
            BackText = "thực tế",
            CreatedAt = _clock.UtcNow,
            UpdatedAt = _clock.UtcNow
        };
        await _cardRepo.AddRangeAsync(new[] { card1, card2 });

        // Ôn card1 lần đầu (thẻ mới -> PreviousIntervalDays = 0)
        var log1 = scheduler.ApplyReview(card1, ReviewRating.Good, _clock.UtcNow);
        await _cardRepo.UpdateAsync(card1);
        await _reviewLogRepo.AddAsync(log1);

        // Kiểm tra dữ liệu đọc lại từ SQLite
        var persistedCard = await _cardRepo.GetByIdAsync(card1.Id);
        persistedCard.Should().NotBeNull();
        persistedCard!.RepetitionCount.Should().Be(1);
        persistedCard.IntervalDays.Should().Be(1);
        persistedCard.NextReviewAt.Should().Be(_clock.UtcNow.AddDays(1));
        persistedCard.NextReviewAt!.Value.Kind.Should().Be(DateTimeKind.Utc);

        int newReviewedToday = await _reviewLogRepo.CountNewCardsReviewedTodayAsync(deck.Id, _clock.UtcNow);
        newReviewedToday.Should().Be(1);
    }

    private sealed class FakeDateTimeProvider(DateTime initialUtc) : IDateTimeProvider
    {
        public DateTime UtcNow { get; private set; } = initialUtc;
        public void Advance(TimeSpan delta) => UtcNow = UtcNow.Add(delta);
    }

    /// <summary>Tệp dữ liệu hỏng thì app vẫn mở được, tệp cũ được giữ lại bên cạnh.</summary>
    [Fact]
    public async Task DamagedFile_IsSetAside_AndAppStillOpens()
    {
        string folder = Directory.CreateTempSubdirectory("vinaflash-hong").FullName;
        string path = Path.Combine(folder, "vinaflash.db3");
        byte[] damaged = [.. Enumerable.Repeat((byte)0x5A, 8192)];
        await File.WriteAllBytesAsync(path, damaged);
        try
        {
            await using (var context = new LocalDbContext(new LocalDatabaseOptions(path)))
            {
                var decks = new SqliteDeckRepository(context, new SystemDateTimeProvider());
                await decks.AddAsync(new VinaFlash.Domain.Entities.Deck { Name = "Sau khi hỏng" });
                (await decks.GetAllAsync()).Should().Contain(d => d.Name == "Sau khi hỏng");
                (await context.ClaimAsync(Guid.NewGuid())).Should().BeTrue("phải tải đủ từ máy chủ");
            }

            string kept = Directory.GetFiles(folder, "vinaflash.db3.hong-*").Should().ContainSingle().Subject;
            (await File.ReadAllBytesAsync(kept)).Should().Equal(damaged);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
