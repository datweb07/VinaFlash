using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using VinaFlash.Application.Interfaces;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Infrastructure.Server.Jobs;

public enum JobStartOutcome { Completed, UnknownJob, AlreadyRunning }

public sealed record JobRunOutcome(JobStartOutcome Outcome, JobRun? Run = null);

public interface IJobRunner
{
    Task<JobRunOutcome> RunAsync(string jobName, CancellationToken ct = default);
}

/// <summary>Chạy việc định kỳ với khóa chống chạy trùng và ghi lại kết quả vào bảng job_runs.</summary>
public sealed class JobRunner : IJobRunner
{
    /// <summary>Quá thời gian này mà chưa xong thì coi như tiến trình cũ đã chết (Render tắt máy) và cho chạy lại.</summary>
    public static readonly TimeSpan StaleAfter = TimeSpan.FromMinutes(20);

    private readonly IServiceScopeFactory _scopes;
    private readonly IDateTimeProvider _clock;
    private readonly ILogger<JobRunner> _logger;

    public JobRunner(IServiceScopeFactory scopes, IDateTimeProvider clock, ILogger<JobRunner> logger)
    {
        _scopes = scopes;
        _clock = clock;
        _logger = logger;
    }

    public async Task<JobRunOutcome> RunAsync(string jobName, CancellationToken ct = default)
    {
        // Việc chạy trong scope riêng để dữ liệu nó đang sửa dở không bị lưu lẫn khi ghi kết quả.
        await using var jobScope = _scopes.CreateAsyncScope();
        var job = jobScope.ServiceProvider.GetServices<IScheduledJob>()
            .FirstOrDefault(j => string.Equals(j.Name, jobName, StringComparison.OrdinalIgnoreCase));
        if (job is null) return new JobRunOutcome(JobStartOutcome.UnknownJob);

        await using var logScope = _scopes.CreateAsyncScope();
        var db = logScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var run = await TryAcquireAsync(db, job.Name, ct);
        if (run is null) return new JobRunOutcome(JobStartOutcome.AlreadyRunning);

        try
        {
            var result = await job.RunAsync(ct);
            run.ProcessedCount = result.Processed;
            run.FailedCount = result.Failed;
            run.Summary = Truncate(result.Summary);
            run.Status = result.Failed > 0 ? JobRunStatus.PartiallyFailed : JobRunStatus.Succeeded;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Việc định kỳ {Job} thất bại.", job.Name);
            run.Status = JobRunStatus.Failed;
            run.Error = Truncate(ex.GetBaseException().Message);
        }

        run.FinishedAtUtc = _clock.UtcNow;
        run.MarkUpdated(run.FinishedAtUtc);

        // Không dùng ct: dù đã hết giờ vẫn phải nhả khóa.
        await db.SaveChangesAsync(CancellationToken.None);
        _logger.LogInformation("Việc định kỳ {Job}: {Status}. {Summary}", job.Name, run.Status, run.Summary);
        return new JobRunOutcome(JobStartOutcome.Completed, run);
    }

    private async Task<JobRun?> TryAcquireAsync(AppDbContext db, string jobName, CancellationToken ct)
    {
        var now = _clock.UtcNow;
        var staleBefore = now - StaleAfter;
        await db.JobRuns
            .Where(j => j.JobName == jobName && j.Status == JobRunStatus.Running && j.StartedAtUtc < staleBefore)
            .ExecuteUpdateAsync(s => s
                .SetProperty(j => j.Status, JobRunStatus.Failed)
                .SetProperty(j => j.FinishedAtUtc, now)
                .SetProperty(j => j.UpdatedAt, now)
                .SetProperty(j => j.Error, "Tiến trình dừng giữa chừng, không ghi được kết quả."), ct);

        var run = new JobRun { JobName = jobName, StartedAtUtc = now, CreatedAt = now, UpdatedAt = now };
        db.JobRuns.Add(run);
        try
        {
            await db.SaveChangesAsync(ct);
            return run;
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            bool running = await db.JobRuns.AsNoTracking()
                .AnyAsync(j => j.JobName == jobName && j.Status == JobRunStatus.Running, ct);
            if (running) return null;
            throw;
        }
    }

    private static string Truncate(string value) => value.Length <= 1000 ? value : value[..1000];
}
