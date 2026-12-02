using System.Net.Http.Json;
using Hongdal.Branch.Domain;
using Microsoft.EntityFrameworkCore;

namespace Hongdal.Branch.Infrastructure;

// 피크 응원 — 점심(11시) · 저녁(17시) 피크 5분 전에 지사 디스코드 방에 응원 한 줄(사용자 12-01 「피크타임 응원 알림」).
// 개인 정보는 넣지 않는다(이름 · 건수 · 위치 없음). 출근 독려 · 압박 문구도 쓰지 않는다(위탁 — 언제 탈지는 기사님 몫).
public interface IDiscordPoster { Task<bool> PostAsync(string webhookUrl, string text, CancellationToken ct = default); }

public sealed class DiscordPoster(HttpClient http) : IDiscordPoster
{
    public async Task<bool> PostAsync(string webhookUrl, string text, CancellationToken ct = default)
    {
        try
        {
            using var res = await http.PostAsJsonAsync(webhookUrl, new { content = text, username = "홍달", allowed_mentions = new { parse = Array.Empty<string>() } }, ct);
            return res.IsSuccessStatusCode;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { return false; }
    }
}

public static class PeakCheer
{
    public static readonly (int Hour, int Minute, string Slot)[] Times = [(10, 55, "11"), (16, 55, "17")];

    public static bool IsWebhook(string? url) =>
        Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var u) && u.Scheme == "https"
        && (u.Host is "discord.com" or "discordapp.com" or "ptb.discord.com" or "canary.discord.com") && u.AbsolutePath.StartsWith("/api/webhooks/");

    public static string Text(string slot, string branchName) => slot == "11"
        ? $"🍱 곧 점심 피크예요(11시~). 타시는 분들 오늘도 안전운전! 신호 · 인도 조심하고 무리하지 마세요. — 홍달 {branchName}"
        : $"🌆 곧 저녁 피크예요(17시~). 해 지면 잘 보이게, 빗길 · 골목 천천히! 오늘도 수고 많으세요. — 홍달 {branchName}";

    // 지금 시각(UTC)에 보낼 슬롯 — 정각 5분 전부터 10분 안에 한 번
    public static string? DueSlot(DateTime nowUtc)
    {
        var k = Kst.ToKst(nowUtc);
        foreach (var (h, m, slot) in Times)
        {
            var at = k.Date.AddHours(h).AddMinutes(m);
            if (k >= at && k < at.AddMinutes(10)) return $"{k:yyyy-MM-dd}-{slot}";
        }
        return null;
    }

    public static async Task<int> RunOnceAsync(BranchDbContext db, FieldProtector protector, IDiscordPoster poster, DateTime nowUtc, CancellationToken ct = default)
    {
        var due = DueSlot(nowUtc);
        if (due is null) return 0;
        var sent = 0;
        foreach (var b in await db.Branches.Where(b => b.PeakCheerOn && b.PeakWebhookProtected != null && b.PeakLastSlot != due).ToListAsync(ct))
        {
            var url = protector.Unprotect("branch.webhook", b.PeakWebhookProtected);
            if (url is null) continue;
            b.PeakLastSlot = due;                       // 실패해도 다시 안 보냄(도배 방지)
            if (await poster.PostAsync(url, Text(due[^2..], b.Name), ct)) sent++;
            db.AuditLogs.Add(new AuditLog { AtUtc = nowUtc, Action = "peak.cheer", Target = due, BranchId = b.Id });
        }
        await db.SaveChangesAsync(ct);
        return sent;
    }
}

// 지사장 화면용 — 웹훅 주소 넣기 · 켜고 끄기 · 시험 한 번 보내기
public sealed class PeakCheerAdmin(BranchDbContext db, FieldProtector protector, IDiscordPoster poster, TimeProvider clock)
{
    public sealed record Status(bool HasWebhook, bool On, string? LastSlot);

    public async Task<Status> StatusAsync(Actor actor, int branchId)
    {
        actor.EnsureCanManageBranch(branchId);
        var b = await db.Branches.FirstAsync(x => x.Id == branchId);
        return new(b.PeakWebhookProtected is not null, b.PeakCheerOn, b.PeakLastSlot);
    }

    public async Task SetAsync(Actor actor, int branchId, string? webhookUrl, bool on)
    {
        actor.EnsureCanManageBranch(branchId);
        if (actor.Role == Role.Rider) throw new ScopeViolationException("지사장이 정합니다.");
        var b = await db.Branches.FirstAsync(x => x.Id == branchId);
        if (!string.IsNullOrWhiteSpace(webhookUrl))
        {
            if (!PeakCheer.IsWebhook(webhookUrl)) throw new InvalidOperationException("디스코드 웹훅 주소(https://discord.com/api/webhooks/…)를 넣어 주세요.");
            b.PeakWebhookProtected = protector.Protect("branch.webhook", webhookUrl.Trim());
        }
        if (on && b.PeakWebhookProtected is null) throw new InvalidOperationException("웹훅 주소부터 넣어 주세요.");
        b.PeakCheerOn = on;
        db.AuditLogs.Add(new AuditLog { AtUtc = clock.GetUtcNow().UtcDateTime, ActorUserId = actor.UserId, Action = on ? "peak.on" : "peak.off", Target = $"branch:{branchId}", BranchId = branchId });
        await db.SaveChangesAsync();
    }

    public async Task<bool> TestAsync(Actor actor, int branchId)
    {
        actor.EnsureCanManageBranch(branchId);
        if (actor.Role == Role.Rider) throw new ScopeViolationException("지사장이 보냅니다.");
        var b = await db.Branches.FirstAsync(x => x.Id == branchId);
        var url = protector.Unprotect("branch.webhook", b.PeakWebhookProtected) ?? throw new InvalidOperationException("웹훅 주소부터 넣어 주세요.");
        return await poster.PostAsync(url, $"✅ 홍달 {b.Name} 지사 피크 응원 시험이에요. 매일 10:55 · 16:55에 이 방에 응원 한 줄이 올라와요.");
    }
}
