using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VinaFlash.Application.Common;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.League;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Identity;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Tests.Integration;

public sealed class League2IntegrationTests : IClassFixture<VinaFlashApiFactory>
{
    private readonly VinaFlashApiFactory _factory;

    public League2IntegrationTests(VinaFlashApiFactory factory)
    {
        _factory = factory;
    }

    private async Task<(HttpClient Client, Guid UserId)> CreateUserAsync(string name, bool isAdmin = false)
    {
        var client = _factory.CreateClient();
        string email = $"league_{Guid.NewGuid():N}@vinaflash.vn";
        var reg = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(email, "StrongPass123", name));
        reg.StatusCode.Should().Be(HttpStatusCode.Created);
        var auth = await reg.Content.ReadFromJsonAsync<AuthResponse>();

        if (isAdmin)
        {
            using var scope = _factory.Services.CreateScope();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = await userManager.FindByEmailAsync(email);
            await userManager.AddToRoleAsync(user!, AppRoles.Admin);

            var login = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, "StrongPass123"));
            auth = await login.Content.ReadFromJsonAsync<AuthResponse>();
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return (client, auth.User.Id);
    }

    [Fact]
    public async Task WeeklySettlement_ShouldBeIdempotent_ResolveTiesFairly_AndDisqualifyCheaters()
    {
        var (adminClient, _) = await CreateUserAsync("Admin League", isAdmin: true);
        var (userEarly, userEarlyId) = await CreateUserAsync("Người Đạt Sớm");
        var (userLate, userLateId) = await CreateUserAsync("Người Đạt Muộn");
        var (cheater, cheaterId) = await CreateUserAsync("Tài Khoản Gian Lận");

        // Tạo mùa giải riêng biệt trong quá khứ để test chốt tuần cô lập hoàn toàn
        string testWeekKey = $"2025-W{Random.Shared.Next(10, 50)}";
        Guid flagId;
        Guid earlyMemberId;
        Guid lateMemberId;
        Guid cheaterMemberId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var now = DateTime.UtcNow;

            var season = new LeagueSeason
            {
                WeekKey = testWeekKey,
                StartsAtUtc = now.AddDays(-14),
                EndsAtUtc = now.AddDays(-7),
                IsFinalized = false,
                CreatedAt = now,
                UpdatedAt = now
            };
            var group = new LeagueGroup
            {
                Season = season,
                Tier = LeagueTier.Silver,
                GroupNumber = 1,
                MemberCount = 3,
                CreatedAt = now,
                UpdatedAt = now
            };

            var mEarly = new LeagueMember
            {
                LeagueSeasonId = season.Id,
                Group = group,
                UserId = userEarlyId,
                Tier = LeagueTier.Silver,
                WeeklyXp = 200,
                LastXpEarnedAtUtc = now.AddDays(-10), // Đạt 200 XP sớm hơn -> phải xếp trên khi hòa điểm!
                CreatedAt = now,
                UpdatedAt = now
            };
            var mLate = new LeagueMember
            {
                LeagueSeasonId = season.Id,
                Group = group,
                UserId = userLateId,
                Tier = LeagueTier.Silver,
                WeeklyXp = 200,
                LastXpEarnedAtUtc = now.AddDays(-8), // Đạt 200 XP muộn hơn
                CreatedAt = now,
                UpdatedAt = now
            };
            var mCheater = new LeagueMember
            {
                LeagueSeasonId = season.Id,
                Group = group,
                UserId = cheaterId,
                Tier = LeagueTier.Silver,
                WeeklyXp = 9000,
                LastXpEarnedAtUtc = now.AddDays(-11),
                CreatedAt = now,
                UpdatedAt = now
            };

            var flag = new XpAnomalyFlag
            {
                UserId = cheaterId,
                WeekKey = testWeekKey,
                XpInWindow = 900,
                ThresholdXpPerHour = 300,
                Reason = "Kiếm 900 XP trong 60 phút gần nhất.",
                Status = AnomalyFlagStatus.Open,
                CreatedAt = now,
                UpdatedAt = now
            };

            db.LeagueSeasons.Add(season);
            db.LeagueGroups.Add(group);
            db.LeagueMembers.AddRange(mEarly, mLate, mCheater);
            db.XpAnomalyFlags.Add(flag);
            await db.SaveChangesAsync();

            flagId = flag.Id;
            earlyMemberId = mEarly.Id;
            lateMemberId = mLate.Id;
            cheaterMemberId = mCheater.Id;
        }

        // 1. Admin xác nhận vi phạm -> loại cheater khỏi League trước khi chốt
        var reviewRes = await adminClient.PostAsJsonAsync($"/api/admin/league/anomalies/{flagId}/review",
            new { confirmDisqualify = true });
        reviewRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 2. Chốt tuần lần 1 -> thành công
        var settle1Res = await adminClient.PostAsync($"/api/admin/league/settle/{testWeekKey}", null);
        settle1Res.StatusCode.Should().Be(HttpStatusCode.OK);
        var settle1 = await settle1Res.Content.ReadFromJsonAsync<LeagueSettlementSummaryDto>();
        settle1!.AlreadyFinalized.Should().BeFalse();
        settle1.MembersFinalized.Should().Be(3);

        // 3. Chốt tuần lần 2 -> idempotent (AlreadyFinalized == true, không chốt lại)
        var settle2Res = await adminClient.PostAsync($"/api/admin/league/settle/{testWeekKey}", null);
        var settle2 = await settle2Res.Content.ReadFromJsonAsync<LeagueSettlementSummaryDto>();
        settle2!.AlreadyFinalized.Should().BeTrue();

        // 4. Người đạt 200 XP sớm hơn đứng #1 (Promoted lên Gold, +100 Xu, +15 Kim cương)
        var claimEarly1 = await (await userEarly.PostAsync($"/api/league/rewards/{earlyMemberId}/claim", null))
            .Content.ReadFromJsonAsync<ClaimLeagueRewardResponseDto>();
        claimEarly1!.IsAlreadyClaimed.Should().BeFalse();
        claimEarly1.FinalRank.Should().Be(1);
        claimEarly1.Outcome.Should().Be(LeagueOutcome.Promoted);
        claimEarly1.NextTier.Should().Be(LeagueTier.Gold);
        claimEarly1.CoinsAwarded.Should().Be(100);
        claimEarly1.GemsAwarded.Should().Be(15);

        // Claim lần 2 -> idempotent, không cộng 2 lần
        var claimEarly2 = await (await userEarly.PostAsync($"/api/league/rewards/{earlyMemberId}/claim", null))
            .Content.ReadFromJsonAsync<ClaimLeagueRewardResponseDto>();
        claimEarly2!.IsAlreadyClaimed.Should().BeTrue();
        claimEarly2.Wallet.Coins.Should().Be(100);
        claimEarly2.Wallet.Gems.Should().Be(15);

        // Người đạt 200 XP muộn hơn đứng #2
        var claimLate = await (await userLate.PostAsync($"/api/league/rewards/{lateMemberId}/claim", null))
            .Content.ReadFromJsonAsync<ClaimLeagueRewardResponseDto>();
        claimLate!.FinalRank.Should().Be(2);

        // Cheater bị loại -> không được nhận thưởng (400)
        var claimCheater = await cheater.PostAsync($"/api/league/rewards/{cheaterMemberId}/claim", null);
        claimCheater.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ScopedLeaderboards_ShouldReturnLeagueFriendsMonthlyAndAllTime()
    {
        var (client, _) = await CreateUserAsync("Leaderboard User");

        var league = await client.GetFromJsonAsync<LeagueOverviewDto>("/api/league/me");
        league.Should().NotBeNull();
        league!.Tier.Should().Be(LeagueTier.Bronze);
        league.Standings.Should().Contain(s => s.IsCurrentUser);

        var friendsBoard = await client.GetFromJsonAsync<ScopedLeaderboardDto>("/api/leaderboards?scope=Friends");
        friendsBoard.Should().NotBeNull();
        friendsBoard!.Scope.Should().Be(LeaderboardScope.Friends);

        var monthlyBoard = await client.GetFromJsonAsync<ScopedLeaderboardDto>("/api/leaderboards?scope=Monthly");
        monthlyBoard.Should().NotBeNull();

        var allTimeBoard = await client.GetFromJsonAsync<ScopedLeaderboardDto>("/api/leaderboards?scope=AllTime");
        allTimeBoard.Should().NotBeNull();
    }
}
