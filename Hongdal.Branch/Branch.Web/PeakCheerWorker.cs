using Hongdal.Branch.Infrastructure;

namespace Hongdal.Branch.Web;

// 1분마다 「지금 피크 응원 보낼 때인가」만 본다. PC가 꺼져 있으면 그 시간은 건너뜀(나중에 몰아 보내지 않음).
public sealed class PeakCheerWorker(IServiceScopeFactory scopes, TimeProvider clock, ILogger<PeakCheerWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var sp = scope.ServiceProvider;
                var n = await PeakCheer.RunOnceAsync(sp.GetRequiredService<BranchDbContext>(), sp.GetRequiredService<FieldProtector>(), sp.GetRequiredService<IDiscordPoster>(), clock.GetUtcNow().UtcDateTime, stop);
                if (n > 0) log.LogInformation("피크 응원 {Count}곳 보냄", n);
            }
            catch (Exception e) when (e is not OperationCanceledException) { log.LogWarning(e, "피크 응원 실패"); }
            try { await Task.Delay(TimeSpan.FromMinutes(1), stop); } catch (OperationCanceledException) { }
        }
    }
}
