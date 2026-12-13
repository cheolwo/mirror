using Hongdal.Branch.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Hongdal.Branch.Infrastructure;

public interface IRiderApplicationAlimtalk
{
    // Null is an explicit rejection. If acceptance is uncertain, the sender throws.
    Task<string?> SendAsync(CancellationToken stop);
    Task<RiderApplicationAlertStatus> CheckAsync(string messageId, CancellationToken stop);
}

public sealed class RiderApplicationAlertDispatch(
    BranchDbContext db, IRiderApplicationAlimtalk alimtalk, TimeProvider clock, ILogger<RiderApplicationAlertDispatch> log)
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan CheckWindow = TimeSpan.FromHours(1);

    public async Task RunOnceAsync(CancellationToken stop)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var batch = await db.RiderApplicationAlerts.AsNoTracking()
            .Where(a => a.Status == RiderApplicationAlertStatus.Waiting
                || a.Status == RiderApplicationAlertStatus.Checking && a.CheckAfterUtc <= now)
            .OrderBy(a => a.Status).ThenBy(a => a.RiderApplicationId).Take(10).ToListAsync(stop);
        foreach (var alert in batch)
        {
            stop.ThrowIfCancellationRequested();
            if (alert.Status == RiderApplicationAlertStatus.Waiting)
                await SendAsync(alert, clock.GetUtcNow().UtcDateTime, stop);
            else
                await CheckAsync(alert, clock.GetUtcNow().UtcDateTime, stop);
        }
    }

    private async Task SendAsync(RiderApplicationAlert alert, DateTime now, CancellationToken stop)
    {
        var row = db.RiderApplicationAlerts.Where(a => a.RiderApplicationId == alert.RiderApplicationId);
        // Claim the send before contacting SENS. An uncertain send is not repeated.
        var claimed = await row.Where(a => a.Status == RiderApplicationAlertStatus.Waiting)
            .ExecuteUpdateAsync(update => update
                .SetProperty(a => a.Status, RiderApplicationAlertStatus.Checking)
                .SetProperty(a => a.AttemptedAtUtc, now)
                .SetProperty(a => a.CheckAfterUtc, now + CheckInterval), stop);
        if (claimed == 0) return;
        try
        {
            var receipt = await alimtalk.SendAsync(stop);
            if (receipt is null)
                await row.ExecuteUpdateAsync(update => update.SetProperty(a => a.Status, RiderApplicationAlertStatus.Failed)
                    .SetProperty(a => a.CheckAfterUtc, (DateTime?)null), stop);
            else
                await row.ExecuteUpdateAsync(update => update.SetProperty(a => a.ProviderReceipt, receipt), stop);
        }
        catch (Exception e) when (!stop.IsCancellationRequested)
        {
            RecordLookupRequired(alert, e);
        }
    }

    private async Task CheckAsync(RiderApplicationAlert alert, DateTime now, CancellationToken stop)
    {
        var row = db.RiderApplicationAlerts.Where(a => a.RiderApplicationId == alert.RiderApplicationId && a.Status == RiderApplicationAlertStatus.Checking);
        if (await row.Where(a => a.CheckAfterUtc == alert.CheckAfterUtc)
            .ExecuteUpdateAsync(update => update.SetProperty(a => a.CheckAfterUtc, now + CheckInterval), stop) == 0) return;

        var status = RiderApplicationAlertStatus.Checking;
        if (alert.ProviderReceipt is { } messageId)
        {
            try { status = await alimtalk.CheckAsync(messageId, stop); }
            catch (Exception e) when (!stop.IsCancellationRequested) { RecordLookupRequired(alert, e); }
        }

        if (status == RiderApplicationAlertStatus.Checking && alert.AttemptedAtUtc <= now - CheckWindow)
            status = RiderApplicationAlertStatus.Unconfirmed;
        if (status != RiderApplicationAlertStatus.Checking)
            await row.ExecuteUpdateAsync(update => update.SetProperty(a => a.Status, status).SetProperty(a => a.CheckAfterUtc, (DateTime?)null), stop);
    }

    private void RecordLookupRequired(RiderApplicationAlert alert, Exception error) =>
        log.LogWarning("기사 신청 알림톡 확인 필요. 요청 {RequestNumber}, 오류 {ErrorType}, HTTP 상태 {HttpStatus}",
            alert.RequestNumber, error.GetType().Name, (error as HttpRequestException)?.StatusCode);
}
