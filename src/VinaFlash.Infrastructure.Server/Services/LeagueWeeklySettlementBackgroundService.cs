using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using VinaFlash.Application.League;

namespace VinaFlash.Infrastructure.Server.Services;

/// <summary>
/// Tác vụ nền tích hợp sẵn của ASP.NET Core (0 package ngoài) định kỳ kiểm tra và chốt các mùa giải đấu tuần đã hết hạn.
/// Mọi lần chạy đều idempotent nhờ cờ LeagueSeason.IsFinalized.
/// </summary>
public sealed class LeagueWeeklySettlementBackgroundService : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(15);
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<LeagueWeeklySettlementBackgroundService> _logger;

    public LeagueWeeklySettlementBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<LeagueWeeklySettlementBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Đợi 30 giây sau khi API khởi động rồi mới chạy vòng đầu tiên
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        using var timer = new PeriodicTimer(PollInterval);
        do
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var leagueService = scope.ServiceProvider.GetRequiredService<ILeagueService>();
                var results = await leagueService.SettleAllEndedSeasonsAsync(stoppingToken);
                foreach (var r in results.Where(x => !x.AlreadyFinalized))
                {
                    _logger.LogInformation(
                        "Đã chốt League tuần {WeekKey}: {Groups} bảng, {Members} thành viên ({Promoted} thăng hạng, {Demoted} giáng hạng).",
                        r.WeekKey, r.GroupsProcessed, r.MembersFinalized, r.PromotedCount, r.DemotedCount);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi chạy tác vụ nền chốt League tuần.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
