using Hongdal.Branch.Domain;
using Microsoft.EntityFrameworkCore;

namespace Hongdal.Branch.Infrastructure;

// 날마다 닉네임 점검(사용자 12-01 21:49 「통제라기보다는 권고 … 앱상에서 알림」).
// 카카오 오픈채팅은 남의 프로필 이름을 읽을 길이 없어서 자동 비교는 못 한다 — 앱에서 할 수 있는 것만:
//  ① 닉네임을 안 정한 기사님 → 날마다 「닉네임 정해 주세요」
//  ② 지사장이 「이름이 달라요」로 표시한 기사님 → 「맞췄어요」 누를 때까지 날마다 권고
// 알림은 종류마다 하나만 두고 날짜만 새로 고친다(쌓이지 않게). 아침 10시(KST) 이후 첫 점검 때 한 번.
public static class NicknameCheck
{
    public const int Hour = 10;

    public static string MismatchTitle(Rider r) => $"{r.NickMismatchWhere ?? "단톡 · 디스코드"} 이름을 「{r.Nickname}」로 맞춰 주세요";
    public static string MismatchBody(Rider r) =>
        $"{r.NickMismatchWhere ?? "단톡 · 디스코드"}에서 앱 닉네임과 다른 이름을 쓰시는 것 같아요. 프로필 이름을 「{r.Nickname}」로 바꿔 주시면 지사장이 누가 누구인지 바로 알 수 있어요. 바꾸셨으면 「맞췄어요」를 눌러 주세요.";

    public static async Task PutAsync(BranchDbContext db, int riderId, string key, string title, string body, string? href, DateTime nowUtc)
    {
        var day = DateOnly.FromDateTime(Kst.ToKst(nowUtc));
        var n = db.RiderNotices.Local.FirstOrDefault(x => x.RiderId == riderId && x.Key == key)
                ?? await db.RiderNotices.FirstOrDefaultAsync(x => x.RiderId == riderId && x.Key == key);
        if (n is null) db.RiderNotices.Add(n = new RiderNotice { RiderId = riderId, Key = key });
        n.Title = title; n.Body = body; n.Href = href; n.Day = day; n.CreatedAtUtc = nowUtc; n.ReadAtUtc = null;
    }

    public static async Task ClearAsync(BranchDbContext db, int riderId, string key)
    {
        var n = await db.RiderNotices.FirstOrDefaultAsync(x => x.RiderId == riderId && x.Key == key);
        if (n is not null && n.ReadAtUtc is null) n.ReadAtUtc = DateTime.UtcNow;
    }

    // 하루 한 번 — 이미 오늘 띄운 알림은 건드리지 않는다. 띄운(새로 고친) 알림 수를 돌려줌.
    public static async Task<int> RunOnceAsync(BranchDbContext db, DateTime nowUtc, CancellationToken ct = default)
    {
        var local = Kst.ToKst(nowUtc);
        if (local.Hour < Hour) return 0;
        var day = DateOnly.FromDateTime(local);
        var riders = await db.Riders.Where(r => r.State != RiderState.Left && (r.Nickname == null || r.NickMismatchAtUtc != null)).ToListAsync(ct);
        if (riders.Count == 0) return 0;
        var ids = riders.Select(r => r.Id).ToList();
        var today = await db.RiderNotices.Where(n => ids.Contains(n.RiderId) && n.Day == day).Select(n => new { n.RiderId, n.Key }).ToListAsync(ct);
        bool Done(int id, string key) => today.Any(t => t.RiderId == id && t.Key == key);
        var count = 0;
        foreach (var r in riders)
        {
            if (r.Nickname is null && !Done(r.Id, "nick:none"))
            {
                await PutAsync(db, r.Id, "nick:none", "닉네임을 정해 주세요",
                    "단톡 · 디스코드에서 쓸 닉네임을 내 정보에서 정해 주세요. 다른 기사님께는 닉네임만 보이고, 실명 · 연락처는 지사장만 알아요.", "/me/profile", nowUtc);
                count++;
            }
            else if (r.Nickname is not null && r.NickMismatchAtUtc is not null && !Done(r.Id, "nick:mismatch"))
            {
                await PutAsync(db, r.Id, "nick:mismatch", MismatchTitle(r), MismatchBody(r), "/talk", nowUtc);
                count++;
            }
        }
        await db.SaveChangesAsync(ct);
        return count;
    }
}
