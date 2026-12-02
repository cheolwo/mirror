using Hongdal.Branch.Domain;
using Microsoft.EntityFrameworkCore;

namespace Hongdal.Branch.Infrastructure;

// 홍달 스티커 확인(12-02 10:13) — 배달통에 홍달 스티커를 붙이고 다니는 기사님을 가려, 그분들께 주기적으로 커피(응원 선물 「스티커 기사님」 규칙).
//  기사님: 배달통 사진 한 장 → 지사장: 보고 승인 · 다시 찍어 달라 → 승인되면 30일 동안 「스티커 기사님」.
//  사진은 지사장이 확인하면 바로 지운다(언제 확인했는지만 남김). 끝나기 5일 전부터 「다시 한 장」 알림.
public sealed class StickerService(BranchDbContext db, FieldProtector protector, UploadStore store, TimeProvider clock)
{
    public const int ValidDays = 30;
    public const int RenewNoticeDays = 5;
    public const int MaxBytes = 8 * 1024 * 1024;
    private static readonly string[] Types = ["image/jpeg", "image/png", "image/webp", "image/heic", "image/heif"];
    private DateTime NowUtc => clock.GetUtcNow().UtcDateTime;

    public sealed record State(StickerCheck? Latest, DateTime? ValidUntilUtc)
    {
        public bool Valid => ValidUntilUtc is not null;
        public bool Pending => Latest?.Status == StickerStatus.Pending;
    }

    public async Task<State> MyStateAsync(Actor actor)
    {
        var rid = actor.RiderId ?? throw new ScopeViolationException("기사 계정이 아닙니다.");
        return await StateOfAsync(rid);
    }

    public async Task<State> StateOfAsync(int riderId)
    {
        var latest = await db.StickerChecks.Where(c => c.RiderId == riderId).OrderByDescending(c => c.Id).FirstOrDefaultAsync();
        var valid = await db.StickerChecks.Where(c => c.RiderId == riderId && c.Status == StickerStatus.Approved && c.ValidUntilUtc >= NowUtc)
            .MaxAsync(c => (DateTime?)c.ValidUntilUtc);
        return new State(latest, valid);
    }

    public async Task SubmitAsync(Actor actor, string contentType, byte[] bytes)
    {
        var rid = actor.RiderId ?? throw new ScopeViolationException("기사 계정이 아닙니다.");
        if (bytes.Length == 0) throw new InvalidOperationException("사진을 골라 주세요.");
        if (bytes.Length > MaxBytes) throw new InvalidOperationException("사진이 너무 커요(8MB까지).");
        if (!Types.Contains(contentType)) throw new InvalidOperationException("사진(jpg · png · heic)만 올릴 수 있어요.");
        var branchId = await db.Memberships.Where(m => m.RiderId == rid && m.FromUtc <= NowUtc && (m.ToUtc == null || NowUtc < m.ToUtc))
            .Select(m => (int?)m.BranchId).FirstOrDefaultAsync() ?? throw new InvalidOperationException("소속 지사가 없어요.");
        // 확인 기다리는 사진이 있으면 새 사진으로 바꿈
        foreach (var old in await db.StickerChecks.Where(c => c.RiderId == rid && c.Status == StickerStatus.Pending).ToListAsync())
        {
            DeletePhoto(old);
            db.StickerChecks.Remove(old);
        }
        var stored = $"sticker-{Guid.NewGuid():N}.bin";
        Directory.CreateDirectory(store.Directory);
        await File.WriteAllBytesAsync(Path.Combine(store.Directory, stored), protector.ProtectBytes("sticker.photo", bytes));
        db.StickerChecks.Add(new StickerCheck { RiderId = rid, BranchId = branchId, Status = StickerStatus.Pending, StoredName = stored, ContentType = contentType, SubmittedAtUtc = NowUtc });
        await NicknameCheck.ClearAsync(db, rid, "sticker:renew");
        await db.SaveChangesAsync();
    }

    public async Task<List<(StickerCheck Check, string Label)>> PendingAsync(Actor actor, int branchId)
    {
        actor.EnsureCanManageBranch(branchId);
        var list = await db.StickerChecks.Where(c => c.BranchId == branchId && c.Status == StickerStatus.Pending).OrderBy(c => c.SubmittedAtUtc).ToListAsync();
        var ids = list.Select(c => c.RiderId).ToList();
        var riders = await db.Riders.Where(r => ids.Contains(r.Id)).ToDictionaryAsync(r => r.Id);
        return list.Select(c => (c, riders.TryGetValue(c.RiderId, out var r) ? (r.Nickname is { } n ? $"{n} ({r.DisplayName})" : r.DisplayName) : "?")).ToList();
    }

    public async Task<(int Valid, int Pending)> CountsAsync(Actor actor, int branchId)
    {
        actor.EnsureCanManageBranch(branchId);
        var valid = await db.StickerChecks.Where(c => c.BranchId == branchId && c.Status == StickerStatus.Approved && c.ValidUntilUtc >= NowUtc).Select(c => c.RiderId).Distinct().CountAsync();
        var pending = await db.StickerChecks.CountAsync(c => c.BranchId == branchId && c.Status == StickerStatus.Pending);
        return (valid, pending);
    }

    // 지금 「스티커 기사님」인 기사 → 언제까지(명부 칩)
    public async Task<Dictionary<int, DateTime>> ValidUntilAsync(Actor actor, int branchId)
    {
        actor.EnsureCanManageBranch(branchId);
        return (await db.StickerChecks.Where(c => c.BranchId == branchId && c.Status == StickerStatus.Approved && c.ValidUntilUtc >= NowUtc)
            .Select(c => new { c.RiderId, c.ValidUntilUtc }).ToListAsync())
            .GroupBy(x => x.RiderId).ToDictionary(g => g.Key, g => g.Max(x => x.ValidUntilUtc!.Value));
    }

    public async Task<(byte[] Bytes, string ContentType)> ReadPhotoAsync(Actor actor, long id)
    {
        var c = await db.StickerChecks.FirstOrDefaultAsync(x => x.Id == id) ?? throw new ScopeViolationException("없는 사진입니다.");
        actor.EnsureCanManageBranch(c.BranchId);
        if (c.StoredName is null) throw new ScopeViolationException("이미 지운 사진입니다.");
        db.AuditLogs.Add(new AuditLog { ActorUserId = actor.UserId, Action = "sticker.photo.view", Target = $"sticker:{id}", BranchId = c.BranchId, AtUtc = NowUtc });
        await db.SaveChangesAsync();
        return (protector.UnprotectBytes("sticker.photo", await File.ReadAllBytesAsync(Path.Combine(store.Directory, c.StoredName))), c.ContentType);
    }

    public async Task ReviewAsync(Actor actor, long id, bool approve, string? reason)
    {
        if (actor.Role is not (Role.Manager or Role.Owner)) throw new ScopeViolationException("지사장 · 대표만 확인합니다.");
        var c = await db.StickerChecks.FirstOrDefaultAsync(x => x.Id == id) ?? throw new InvalidOperationException("없는 사진입니다.");
        actor.EnsureCanManageBranch(c.BranchId);
        if (c.Status != StickerStatus.Pending) return;
        c.Status = approve ? StickerStatus.Approved : StickerStatus.Rejected;
        c.ReviewedAtUtc = NowUtc; c.ReviewedByUserId = actor.UserId;
        c.ValidUntilUtc = approve ? NowUtc.AddDays(ValidDays) : null;
        c.RejectReason = approve ? null : (string.IsNullOrWhiteSpace(reason) ? "스티커가 잘 안 보여요" : reason.Trim()[..Math.Min(40, reason.Trim().Length)]);
        DeletePhoto(c);
        if (approve)
            await NicknameCheck.PutAsync(db, c.RiderId, "sticker:ok", "홍달 스티커 확인됐어요",
                $"{Kst.ToKst(c.ValidUntilUtc!.Value):MM.dd}까지 「스티커 기사님」이에요. 스티커 기사님께는 지사에서 주기적으로 커피를 보내 드려요(응원 예산 안에서 · 선물 받기 동의한 분).", "/me/sticker", NowUtc);
        else
            await NicknameCheck.PutAsync(db, c.RiderId, "sticker:ok", "스티커 사진을 다시 올려 주세요", $"{c.RejectReason} — 배달통 스티커가 잘 보이게 한 장만 다시 찍어 주세요.", "/me/sticker", NowUtc);
        db.AuditLogs.Add(new AuditLog { ActorUserId = actor.UserId, Action = approve ? "sticker.approve" : "sticker.reject", Target = $"rider:{c.RiderId}", BranchId = c.BranchId, AtUtc = NowUtc });
        await db.SaveChangesAsync();
    }

    private void DeletePhoto(StickerCheck c)
    {
        if (c.StoredName is null) return;
        try { File.Delete(Path.Combine(store.Directory, c.StoredName)); } catch (IOException) { }
        c.StoredName = null;
    }

    // 날마다(닉네임 점검과 같은 때) — 끝나기 5일 안이고 새 사진을 안 올렸으면 「다시 한 장」 알림(종류마다 하나 · 하루 한 번)
    public static async Task<int> RunOnceAsync(BranchDbContext db, DateTime nowUtc, CancellationToken ct = default)
    {
        var local = Kst.ToKst(nowUtc);
        if (local.Hour < NicknameCheck.Hour) return 0;
        var day = DateOnly.FromDateTime(local);
        var soon = nowUtc.AddDays(RenewNoticeDays);
        var latest = await db.StickerChecks.Where(c => c.Status == StickerStatus.Approved && c.ValidUntilUtc >= nowUtc.AddDays(-14))
            .GroupBy(c => c.RiderId).Select(g => new { RiderId = g.Key, Until = g.Max(c => c.ValidUntilUtc) }).ToListAsync(ct);
        var pending = (await db.StickerChecks.Where(c => c.Status == StickerStatus.Pending).Select(c => c.RiderId).ToListAsync(ct)).ToHashSet();
        var today = (await db.RiderNotices.Where(n => n.Key == "sticker:renew" && n.Day == day).Select(n => n.RiderId).ToListAsync(ct)).ToHashSet();
        var count = 0;
        foreach (var x in latest.Where(x => x.Until <= soon && !pending.Contains(x.RiderId) && !today.Contains(x.RiderId)))
        {
            var ended = x.Until < nowUtc;
            await NicknameCheck.PutAsync(db, x.RiderId, "sticker:renew", ended ? "스티커 확인이 끝났어요" : $"스티커 확인이 {Kst.ToKst(x.Until!.Value):MM.dd}에 끝나요",
                "배달통 스티커 사진을 한 장 다시 올려 주시면 계속 「스티커 기사님」이에요(커피 보내 드리는 대상).", "/me/sticker", nowUtc);
            count++;
        }
        await db.SaveChangesAsync(ct);
        return count;
    }
}
