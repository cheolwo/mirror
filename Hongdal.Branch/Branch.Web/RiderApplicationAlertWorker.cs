using Hongdal.Branch.Infrastructure;

namespace Hongdal.Branch.Web;

public sealed class RiderApplicationAlertWorker(IServiceScopeFactory scopes, ILogger<RiderApplicationAlertWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(10));
        try
        {
            do
            {
                try
                {
                    using var scope = scopes.CreateScope();
                    await scope.ServiceProvider.GetRequiredService<RiderApplicationAlertDispatch>().RunOnceAsync(stop);
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    log.LogWarning("기사 신청 알림톡 대기열 점검 실패. 오류 {ErrorType}", e.GetType().Name);
                }
            } while (await timer.WaitForNextTickAsync(stop));
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
    }
}
