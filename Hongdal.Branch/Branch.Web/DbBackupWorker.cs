using Hongdal.Branch.Infrastructure;

namespace Hongdal.Branch.Web;

// 30분마다 「오늘 백업 떴나」만 본다 — 새벽 4시가 지나면 하루 한 번.
public sealed class DbBackupWorker(IServiceScopeFactory scopes, DbBackup backup, TimeProvider clock, ILogger<DbBackupWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var file = await backup.RunOnceAsync(scope.ServiceProvider.GetRequiredService<BranchDbContext>(), clock.GetUtcNow().UtcDateTime, stop);
                if (file is not null) log.LogInformation("백업 {File}", file);
            }
            catch (Exception e) when (e is not OperationCanceledException) { log.LogError(e, "백업 실패"); }
            try { await Task.Delay(TimeSpan.FromMinutes(30), stop); } catch (OperationCanceledException) { }
        }
    }
}
