using Hongdal.Branch.Infrastructure;

namespace Hongdal.Branch.Web;

// 10분마다 「오늘 닉네임 점검 했나」만 본다 — 아침 10시가 지나면 하루 한 번(이미 띄운 건 다시 안 띄움).
public sealed class NicknameCheckWorker(IServiceScopeFactory scopes, TimeProvider clock, ILogger<NicknameCheckWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var n = await NicknameCheck.RunOnceAsync(scope.ServiceProvider.GetRequiredService<BranchDbContext>(), clock.GetUtcNow().UtcDateTime, stop);
                if (n > 0) log.LogInformation("닉네임 점검 알림 {Count}건", n);
                var s = await StickerService.RunOnceAsync(scope.ServiceProvider.GetRequiredService<BranchDbContext>(), clock.GetUtcNow().UtcDateTime, stop);
                if (s > 0) log.LogInformation("스티커 다시 찍기 알림 {Count}건", s);
            }
            catch (Exception e) when (e is not OperationCanceledException) { log.LogWarning(e, "닉네임 점검 실패"); }
            try { await Task.Delay(TimeSpan.FromMinutes(10), stop); } catch (OperationCanceledException) { }
        }
    }
}
