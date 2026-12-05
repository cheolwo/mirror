using Hongdal.Branch.Domain;
using Microsoft.EntityFrameworkCore;

namespace Hongdal.Branch.Infrastructure;

// 배달 전 확인을 앱에서(12-05 사용자 「라이더님이 확인하면 확인했다는 처리가 전산으로 바로바로」).
//  기사님: 면허 효력 화면 · 보험 증권 · 범죄경력회보서를 올림 → 지사장: 보고 한 번 누름 → 그 자리에서 확인 기록(RiderCompliance)이 생기고 기사님 화면이 「확인 끝」으로 바뀜.
//  파일은 지사장이 누르는 순간 지운다(확인한 날 · 결과만 남김). 범죄경력회보서는 따로 동의를 받고, 내용은 어디에도 적지 않는다.
public sealed class CheckService(BranchDbContext db, FieldProtector protector, UploadStore store, TimeProvider clock)
{
    public const int MaxBytes = 8 * 1024 * 1024;
    public static readonly ComplianceKind[] Kinds = [ComplianceKind.CriminalRecord, ComplianceKind.LicenseValidity, ComplianceKind.PaidTransportInsurance];
    private static readonly string[] Types = ["image/jpeg", "image/png", "image/webp", "image/heic", "image/heif", "application/pdf"];
    private DateTime NowUtc => clock.GetUtcNow().UtcDateTime;
    private DateOnly Today => DateOnly.FromDateTime(Kst.ToKst(NowUtc));

    public static string Name(ComplianceKind k) => k switch
    {
        ComplianceKind.CriminalRecord => "범죄경력", ComplianceKind.LicenseValidity => "운전면허 효력", ComplianceKind.PaidTransportInsurance => "유상운송보험", _ => "외국인 체류자격",
    };

    // 기사님 화면: 종류마다 마지막으로 올린 것(기다리는 중 · 다시 올려 달라)
    public async Task<Dictionary<ComplianceKind, CheckSubmission>> MyLatestAsync(Actor actor)
    {
        var rid = actor.RiderId ?? throw new ScopeViolationException("기사 계정이 아닙니다.");
        return (await db.CheckSubmissions.Where(c => c.RiderId == rid).ToListAsync())
            .GroupBy(c => c.Kind).ToDictionary(g => g.Key, g => g.OrderByDescending(c => c.Id).First());
    }

    public async Task SubmitAsync(Actor actor, ComplianceKind kind, string contentType, byte[] bytes, DateOnly? validUntil, string? note, bool criminalConsent)
    {
        var rid = actor.RiderId ?? throw new ScopeViolationException("기사 계정이 아닙니다.");
        if (!Kinds.Contains(kind)) throw new InvalidOperationException("올릴 수 없는 종류예요.");
        if (bytes.Length == 0) throw new InvalidOperationException("사진이나 PDF를 골라 주세요.");
        if (bytes.Length > MaxBytes) throw new InvalidOperationException("파일이 너무 커요(8MB까지).");
        if (!Types.Contains(contentType)) throw new InvalidOperationException("사진(jpg · png · heic) 또는 PDF만 올릴 수 있어요.");
        if (kind == ComplianceKind.CriminalRecord && !criminalConsent) throw new InvalidOperationException("범죄경력 확인에 동의해야 회보서를 올릴 수 있어요.");
        if (kind == ComplianceKind.PaidTransportInsurance && validUntil is { } u && u < Today) throw new InvalidOperationException("보험 만기일이 지났어요.");
        var branchId = await db.Memberships.Where(m => m.RiderId == rid && m.FromUtc <= NowUtc && (m.ToUtc == null || NowUtc < m.ToUtc))
            .Select(m => (int?)m.BranchId).FirstOrDefaultAsync() ?? throw new InvalidOperationException("소속 지사가 없어요.");
        // 같은 종류로 기다리는 것이 있으면 새 것으로 바꿈
        foreach (var old in await db.CheckSubmissions.Where(c => c.RiderId == rid && c.Kind == kind && c.Status == CheckSubmitStatus.Pending).ToListAsync())
        {
            DeleteFile(old);
            db.CheckSubmissions.Remove(old);
        }
        var stored = $"check-{Guid.NewGuid():N}.bin";
        Directory.CreateDirectory(store.Directory);
        await File.WriteAllBytesAsync(Path.Combine(store.Directory, stored), protector.ProtectBytes("check.doc", bytes));
        var n = note?.Trim();
        db.CheckSubmissions.Add(new CheckSubmission
        {
            RiderId = rid, BranchId = branchId, Kind = kind, StoredName = stored, ContentType = contentType, SubmittedAtUtc = NowUtc,
            ValidUntil = kind == ComplianceKind.PaidTransportInsurance ? validUntil : null,
            Note = string.IsNullOrEmpty(n) ? null : n[..Math.Min(40, n.Length)],
        });
        if (kind == ComplianceKind.CriminalRecord)
            db.AuditLogs.Add(new AuditLog { AtUtc = NowUtc, ActorUserId = actor.UserId, Action = "check.criminal.consent", Target = $"rider:{rid}", BranchId = branchId });
        await NicknameCheck.ClearAsync(db, rid, $"check:{(int)kind}");
        await db.SaveChangesAsync();
    }

    public sealed record PendingRow(CheckSubmission Check, string Label);

    public async Task<List<PendingRow>> PendingAsync(Actor actor, int branchId)
    {
        actor.EnsureCanManageBranch(branchId);
        if (actor.Role == Role.Rider) throw new ScopeViolationException("지사장 · 대표만 봅니다.");
        var list = await db.CheckSubmissions.Where(c => c.BranchId == branchId && c.Status == CheckSubmitStatus.Pending).OrderBy(c => c.SubmittedAtUtc).ToListAsync();
        var ids = list.Select(c => c.RiderId).ToList();
        var riders = await db.Riders.Where(r => ids.Contains(r.Id)).ToDictionaryAsync(r => r.Id);
        return list.Select(c => new PendingRow(c, riders.TryGetValue(c.RiderId, out var r) ? (r.Nickname is { } n ? $"{n} ({r.DisplayName})" : r.DisplayName) : "?")).ToList();
    }

    public async Task<(byte[] Bytes, string ContentType)> ReadAsync(Actor actor, long id)
    {
        var c = await db.CheckSubmissions.FirstOrDefaultAsync(x => x.Id == id) ?? throw new ScopeViolationException("없는 서류입니다.");
        actor.EnsureCanManageBranch(c.BranchId);
        if (actor.Role == Role.Rider || c.StoredName is null) throw new ScopeViolationException("이미 지운 서류입니다.");
        db.AuditLogs.Add(new AuditLog { ActorUserId = actor.UserId, Action = "check.doc.view", Target = $"check:{id}", BranchId = c.BranchId, AtUtc = NowUtc });
        await db.SaveChangesAsync();
        return (protector.UnprotectBytes("check.doc", await File.ReadAllBytesAsync(Path.Combine(store.Directory, c.StoredName))), c.ContentType);
    }

    public enum Verdict { Ok, Redo, Bad }

    // 지사장이 한 번 누름 → 확인 기록이 바로 생기고(Ok · Bad) 파일은 지움. Redo는 기록 없이 다시 올려 달라고 알림.
    public async Task ReviewAsync(Actor actor, long id, Verdict verdict, string? reason)
    {
        if (actor.Role is not (Role.Manager or Role.Owner)) throw new ScopeViolationException("지사장 · 대표만 확인합니다.");
        var c = await db.CheckSubmissions.FirstOrDefaultAsync(x => x.Id == id) ?? throw new InvalidOperationException("없는 서류입니다.");
        actor.EnsureCanManageBranch(c.BranchId);
        if (c.Status != CheckSubmitStatus.Pending) return;
        var name = Name(c.Kind);
        var why = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim()[..Math.Min(60, reason.Trim().Length)];
        c.ReviewedAtUtc = NowUtc; c.ReviewedByUserId = actor.UserId;
        DeleteFile(c);
        var key = $"check:{(int)c.Kind}";
        if (verdict == Verdict.Redo)
        {
            c.Status = CheckSubmitStatus.Returned; c.ReturnReason = why ?? "잘 안 보여요";
            await NicknameCheck.PutAsync(db, c.RiderId, key, $"{name} 서류를 다시 올려 주세요", $"{c.ReturnReason} — 「배달 전 확인」에서 한 번만 다시 올려 주세요.", "/me/checks", NowUtc);
        }
        else
        {
            var ok = verdict == Verdict.Ok;
            c.Status = ok ? CheckSubmitStatus.Confirmed : CheckSubmitStatus.Failed; c.ReturnReason = ok ? null : why;
            db.Compliance.Add(new RiderCompliance
            {
                RiderId = c.RiderId, BranchId = c.BranchId, Kind = c.Kind, Passed = ok, CheckedOn = Today, ValidUntil = c.ValidUntil, CheckedByUserId = actor.UserId,
                Note = c.Kind == ComplianceKind.CriminalRecord ? "회보서 확인 · 파일 지움" : $"앱으로 받음{(c.Note is null ? "" : " · " + c.Note)}",
            });
            if (ok) await NicknameCheck.PutAsync(db, c.RiderId, key, $"{name} 확인 끝", "지사장이 확인했어요. 올리신 파일은 지웠어요.", "/me/checks", NowUtc);
            else await NicknameCheck.PutAsync(db, c.RiderId, key, $"{name} 확인에 문제가 있어요", "지사장이 곧 연락드릴게요. 해결될 때까지 배달을 잠시 멈춰 주세요.", "/me/checks", NowUtc);
        }
        db.AuditLogs.Add(new AuditLog { ActorUserId = actor.UserId, Action = $"check.{verdict}".ToLowerInvariant(), Target = $"rider:{c.RiderId}:{c.Kind}", BranchId = c.BranchId, AtUtc = NowUtc });
        await db.SaveChangesAsync();
    }

    private void DeleteFile(CheckSubmission c)
    {
        if (c.StoredName is null) return;
        try { File.Delete(Path.Combine(store.Directory, c.StoredName)); } catch (IOException) { }
        c.StoredName = null;
    }
}
