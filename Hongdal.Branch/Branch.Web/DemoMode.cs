using Hongdal.Branch.Domain;
using Hongdal.Branch.Infrastructure;

namespace Hongdal.Branch.Web;

// 시험 화면(Branch:Demo=true)에서는 디스코드로 아무것도 보내지 않는다 — 보낸 것처럼만 기록.
public sealed class NoDiscordPoster(ILogger<NoDiscordPoster> log) : IDiscordPoster
{
    public Task<bool> PostAsync(string webhookUrl, string text, CancellationToken ct = default)
    {
        log.LogInformation("시험 화면: 디스코드 보내기 생략");
        return Task.FromResult(true);
    }
}

// 시험 화면은 매일 새벽 4시(한국)에 앱을 끈다 → systemd가 다시 켜면서 시험 DB를 처음 상태로 새로 만든다.
public sealed class DemoResetWorker(IHostApplicationLifetime life, TimeProvider clock, ILogger<DemoResetWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        var nowKst = Kst.NowKst(clock);
        var next = nowKst.Date.AddHours(4);
        if (next <= nowKst) next = next.AddDays(1);
        try { await Task.Delay(next - nowKst, stop); } catch (OperationCanceledException) { return; }
        log.LogInformation("시험 화면: 새벽 초기화를 위해 앱을 끔(systemd가 다시 켬)");
        life.StopApplication();
    }
}
