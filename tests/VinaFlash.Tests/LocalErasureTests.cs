using FluentAssertions;
using VinaFlash.Application.Learner;
using VinaFlash.Application.Privacy;
using VinaFlash.Application.Services;
using VinaFlash.Domain.Entities;
using VinaFlash.Infrastructure.Local.Persistence;
using VinaFlash.Infrastructure.Local.Repositories;
using VinaFlash.Infrastructure.Local.Services;

namespace VinaFlash.Tests;

/// <summary>Xóa tài khoản thì bản sao trên máy cũng phải mất, nhưng chỉ của đúng người đó và chỉ khi máy chủ đã xóa.</summary>
public sealed class LocalErasureTests
{
    private static readonly DateTime Due = new(2027, 1, 13, 0, 0, 0, DateTimeKind.Utc);
    private static readonly Guid Me = Guid.NewGuid();

    [Theory]
    [InlineData(0, true, LocalErasure.Step.Wait)]
    [InlineData(23, false, LocalErasure.Step.Wait)]
    [InlineData(25, false, LocalErasure.Step.Erase)]
    [InlineData(25, true, LocalErasure.Step.Ask)]
    public void Erases_OnlyAfterTheServerHasDoneSo(int hoursAfterDue, bool signedIn, LocalErasure.Step expected) =>
        new LocalErasure(Me, Due).Next(Due.AddHours(hoursAfterDue), signedIn ? Me : null).Should().Be(expected);

    [Fact]
    public void SomeoneElseSignedIn_DoesNotKeepTheDeletedPersonsData() =>
        new LocalErasure(Me, Due).Next(Due.AddDays(3), Guid.NewGuid()).Should().Be(LocalErasure.Step.Erase);

    [Fact]
    public void IsRememberedAsText_AndIgnoresRubbish()
    {
        var erasure = new LocalErasure(Me, Due);
        LocalErasure.Parse(erasure.ToString()).Should().Be(erasure);
        foreach (string? bad in new[] { null, "", "abc", $"{Me:N}|", $"{Me:N}|-5", $"{Me:N}|{long.MaxValue}", $"x|{Due.Ticks}" }) LocalErasure.Parse(bad).Should().BeNull();
    }

    [Fact]
    public async Task Forgetting_RemovesOnePersonOnly_InTheOpenFileAndTheKeptOne()
    {
        string folder = Directory.CreateTempSubdirectory("vinaflash-xoa").FullName;
        try
        {
            string path = Path.Combine(folder, "vinaflash.db3");
            var (gone, stays) = (Guid.NewGuid(), Guid.NewGuid());
            await using (var db = new LocalDbContext(new LocalDatabaseOptions(path)))
            {
                var decks = new SqliteDeckRepository(db, new SystemDateTimeProvider());
                var items = new SqliteLearnerStore(db, new SystemDateTimeProvider(), new XpStreakCalculator());
                await db.ClaimAsync(gone);
                await decks.AddAsync(new Deck { Name = "Bí mật của người đã xóa" });
                await items.SaveAsync(LearnerKinds.Device, LearnerKinds.VoicePrefix + 1, new { slot = 1, day = "2027-01-01", file = "a.wav" });
                await db.ClaimAsync(stays);
                await decks.AddAsync(new Deck { Name = "Của người ở lại" });

                // Người kia đang dùng máy: chỉ tệp cất riêng của người đã xóa biến mất
                (await db.ForgetAsync(gone)).Should().ContainSingle().Which.Json.Should().Contain("a.wav");
                Directory.GetFiles(Path.Combine(folder, "accounts")).Should().BeEmpty();
                (await decks.GetAllAsync()).Should().Contain(d => d.Name == "Của người ở lại");

                (await db.ForgetAsync(stays)).Should().BeEmpty();
                (await decks.GetAllAsync()).Should().NotContain(d => d.Name == "Của người ở lại");
            }

            foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
                System.Text.Encoding.UTF8.GetString(await File.ReadAllBytesAsync(file)).Should().NotContain("Bí mật của người đã xóa").And.NotContain("Của người ở lại");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
