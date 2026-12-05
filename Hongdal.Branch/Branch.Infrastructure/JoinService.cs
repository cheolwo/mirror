using System.Security.Cryptography;
using System.Text;
using Hongdal.Branch.Domain;
using Microsoft.EntityFrameworkCore;

namespace Hongdal.Branch.Infrastructure;

public sealed record UploadStore(string Directory);

// 가입 신청: 단계마다 서버에 저장(이 폰의 쿠키 열쇠로 이어 쓰기) → 제출 → 지사장이 서류 보고 받기/돌려보내기.
public sealed class JoinService(BranchDbContext db, FieldProtector protector, TimeProvider clock, BranchServices svc, UploadStore store)
{
    public const int Steps = 5;
    public const int MaxFileBytes = 6 * 1024 * 1024;
    private static readonly string[] AllowedTypes = ["image/jpeg", "image/png", "image/webp", "application/pdf"];
    private DateTime NowUtc => clock.GetUtcNow().UtcDateTime;

    public static string NewToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    public async Task<JoinApplication?> FindAsync(string? token) =>
        string.IsNullOrEmpty(token) ? null : await db.JoinApplications.FirstOrDefaultAsync(a => a.TokenHash == Hash(token));

    public Task<List<BranchOffice>> AreasAsync() => db.Branches.OrderBy(b => b.Number).ToListAsync();
    public Task<List<JoinDocument>> DocsAsync(long appId) => db.JoinDocuments.Where(d => d.ApplicationId == appId).OrderBy(d => d.Kind).ToListAsync();
    public string? Name(JoinApplication a) => protector.Unprotect("join.name", a.NameProtected);
    public string? Phone(JoinApplication a) => protector.Unprotect("join.phone", a.PhoneProtected);

    private static void Editable(JoinApplication a)
    {
        if (a.Status is JoinStatus.Submitted or JoinStatus.Accepted) throw new InvalidOperationException("이미 제출한 신청이에요.");
    }

    private async Task Save(JoinApplication a, int doneStep)
    {
        a.Step = Math.Max(a.Step, Math.Min(Steps, doneStep + 1));
        a.UpdatedAtUtc = NowUtc;
        if (a.Status == JoinStatus.Returned) a.Status = JoinStatus.Draft;
        await db.SaveChangesAsync();
    }

    // 1단계: 개인정보 동의 + 이름 · 휴대폰. 여기서 신청이 생기고 열쇠(token)를 돌려준다.
    public async Task<(JoinApplication App, string? NewToken)> Step1Async(string? token, bool privacyAgreed, string? name, string? phone)
    {
        if (!privacyAgreed) throw new InvalidOperationException("개인정보 수집 · 이용에 동의해야 신청할 수 있어요.");
        var n = (name ?? "").Trim(); var p = new string((phone ?? "").Where(char.IsDigit).ToArray());
        if (n.Length is 0 or > 30) throw new InvalidOperationException("이름을 넣어 주세요.");
        if (p.Length is < 10 or > 11 || !p.StartsWith('0')) throw new InvalidOperationException("휴대폰 번호를 확인해 주세요.");
        var app = await FindAsync(token);
        string? fresh = null;
        if (app is null)
        {
            fresh = NewToken();
            app = new JoinApplication { TokenHash = Hash(fresh), CreatedAtUtc = NowUtc, PrivacyAgreedAtUtc = NowUtc };
            db.JoinApplications.Add(app);
        }
        else Editable(app);
        app.NameProtected = protector.Protect("join.name", n);
        app.PhoneProtected = protector.Protect("join.phone", p);
        app.PhoneLast4 = p[^4..];
        await Save(app, 1);
        return (app, fresh);
    }

    public async Task Step2Async(JoinApplication a, int? branchId, string? otherArea)
    {
        Editable(a);
        var other = (otherArea ?? "").Trim();
        if (branchId is null && other.Length == 0) throw new InvalidOperationException("배달할 지역을 골라 주세요.");
        if (branchId is { } b && !await db.Branches.AnyAsync(x => x.Id == b)) throw new InvalidOperationException("없는 지역이에요.");
        a.BranchId = branchId; a.OtherArea = other.Length == 0 ? null : other[..Math.Min(40, other.Length)];
        await Save(a, 2);
    }

    public async Task Step3Async(JoinApplication a, string? baeminId, bool ownMotorcycle, IEnumerable<string> slots, IncomeType income, bool foreign, string? visa)
    {
        Editable(a);
        if (!ownMotorcycle) throw new InvalidOperationException("배민 협력사 라이더는 본인 명의 오토바이로만 등록돼요. 확인해 주세요.");
        if (foreign && !RiderEligibility.VisaAllowed(visa)) throw new InvalidOperationException("외국인 기사님은 F-2 · F-5 · F-6 비자만 협력사 라이더로 등록돼요.");
        a.BaeminConnectId = string.IsNullOrWhiteSpace(baeminId) ? null : baeminId.Trim()[..Math.Min(40, baeminId.Trim().Length)];
        a.OwnMotorcycle = true;
        a.Slots = string.Join(',', slots.Where(s => s is "lunch" or "afternoon" or "dinner" or "night").Distinct());
        a.IncomeType = income == IncomeType.BusinessInvoice ? IncomeType.BusinessInvoice : IncomeType.Withholding33;
        a.Foreign = foreign; a.VisaType = foreign ? RiderEligibility.NormalizeVisa(visa) : null;
        await Save(a, 3);
    }

    public async Task Step4Async(JoinApplication a, InsuranceKind kind, DateOnly? until)
    {
        Editable(a);
        if (kind == InsuranceKind.None) throw new InvalidOperationException("유상운송보험은 의무예요. 시간제보험(배민커넥트)이나 개인 유상운송보험 중 하나를 골라 주세요.");
        if (kind == InsuranceKind.OwnPaidTransport && until is null) throw new InvalidOperationException("보험 만기일을 넣어 주세요(증권에 있어요).");
        if (until is { } u && u < DateOnly.FromDateTime(Kst.ToKst(NowUtc))) throw new InvalidOperationException("보험 만기일이 지났어요.");
        a.Insurance = kind; a.InsuranceUntil = kind == InsuranceKind.OwnPaidTransport ? until : null;
        await Save(a, 4);
    }

    public static ComplianceKind ToCompliance(JoinDocKind k) => k switch
    {
        JoinDocKind.Insurance => ComplianceKind.PaidTransportInsurance, JoinDocKind.License => ComplianceKind.LicenseValidity, _ => ComplianceKind.CriminalRecord,
    };

    // 범죄경력회보서는 따로 동의(criminalConsent)를 받아야 올릴 수 있다 — 동의한 때는 감사 기록에 남긴다.
    public async Task AddDocAsync(JoinApplication a, JoinDocKind kind, string contentType, byte[] bytes, bool criminalConsent = false)
    {
        Editable(a);
        if (bytes.Length == 0) return;
        if (kind == JoinDocKind.CriminalRecord)
        {
            if (!criminalConsent) throw new InvalidOperationException("범죄경력 확인에 동의해야 회보서를 올릴 수 있어요.");
            db.AuditLogs.Add(new AuditLog { AtUtc = NowUtc, ActorUserId = 0, Action = "join.criminal.consent", Target = $"join:{a.Id}", BranchId = a.BranchId });
        }
        if (bytes.Length > MaxFileBytes) throw new InvalidOperationException("파일이 너무 커요(6MB까지).");
        if (!AllowedTypes.Contains(contentType)) throw new InvalidOperationException("사진(jpg · png) 또는 PDF만 올릴 수 있어요.");
        foreach (var old in await db.JoinDocuments.Where(d => d.ApplicationId == a.Id && d.Kind == kind).ToListAsync()) Remove(old);
        var stored = $"{Guid.NewGuid():N}.bin";
        Directory.CreateDirectory(store.Directory);
        await File.WriteAllBytesAsync(Path.Combine(store.Directory, stored), protector.ProtectBytes("join.doc", bytes));
        db.JoinDocuments.Add(new JoinDocument { ApplicationId = a.Id, Kind = kind, ContentType = contentType, StoredName = stored, Bytes = bytes.Length, UploadedAtUtc = NowUtc });
        a.UpdatedAtUtc = NowUtc;
        await db.SaveChangesAsync();
    }

    private void Remove(JoinDocument d)
    {
        var path = Path.Combine(store.Directory, d.StoredName);
        if (File.Exists(path)) File.Delete(path);
        db.JoinDocuments.Remove(d);
    }

    public async Task SubmitAsync(JoinApplication a, bool principlesRead, bool giftConsent)
    {
        Editable(a);
        if (a.Step < Steps) throw new InvalidOperationException("앞 단계를 먼저 마쳐 주세요.");
        if (!principlesRead) throw new InvalidOperationException("홍달 운영 원칙을 읽고 표시해 주세요.");
        a.PrinciplesRead = true; a.GiftConsent = giftConsent;
        a.Status = JoinStatus.Submitted; a.SubmittedAtUtc = NowUtc; a.UpdatedAtUtc = NowUtc; a.ReturnNote = null;
        await db.SaveChangesAsync();
    }

    // ── 지사장 · 대표 ────────────────────────────────────────────
    private static void EnsureCanSee(Actor actor, JoinApplication a)
    {
        if (actor.Role == Role.Rider) throw new ScopeViolationException("지사장 · 대표만 봅니다.");
        if (!actor.IsOwner && (a.BranchId is null || a.BranchId != actor.BranchId)) throw new ScopeViolationException("다른 지사 신청입니다.");
    }

    public async Task<List<JoinApplication>> SubmittedAsync(Actor actor)
    {
        if (actor.Role == Role.Rider) throw new ScopeViolationException("지사장 · 대표만 봅니다.");
        var q = db.JoinApplications.Where(a => a.Status == JoinStatus.Submitted);
        if (!actor.IsOwner) q = q.Where(a => a.BranchId == actor.BranchId);
        return await q.OrderBy(a => a.SubmittedAtUtc).ToListAsync();
    }

    public async Task<(byte[] Bytes, string ContentType)> ReadDocAsync(Actor actor, long docId)
    {
        var d = await db.JoinDocuments.FirstOrDefaultAsync(x => x.Id == docId) ?? throw new ScopeViolationException("없는 서류입니다.");
        EnsureCanSee(actor, await db.JoinApplications.FirstAsync(a => a.Id == d.ApplicationId));
        db.AuditLogs.Add(new AuditLog { AtUtc = NowUtc, ActorUserId = actor.UserId, Action = "join.doc.view", Target = $"doc:{docId}" });
        await db.SaveChangesAsync();
        return (protector.UnprotectBytes("join.doc", await File.ReadAllBytesAsync(Path.Combine(store.Directory, d.StoredName))), d.ContentType);
    }

    // 받기: 명부에 「등록 중」 기사님으로 올리고 로그인 코드를 만든다.
    // confirmed = 지사장이 받으면서 「확인함」으로 표시한 것 — 그 자리에서 확인 기록이 생기고, 그 서류 파일은 바로 지운다(12-05).
    public async Task<(Rider Rider, string Login, string Code)> AcceptAsync(Actor actor, long appId, IEnumerable<ComplianceKind>? confirmed = null)
    {
        var a = await db.JoinApplications.FirstOrDefaultAsync(x => x.Id == appId && x.Status == JoinStatus.Submitted) ?? throw new InvalidOperationException("처리할 신청이 없어요.");
        EnsureCanSee(actor, a);
        var branchId = a.BranchId ?? throw new InvalidOperationException("지역이 목록에 없는 신청이에요. 지사를 정한 뒤 받아 주세요.");
        var rider = await svc.RegisterRiderAsync(actor, branchId, Name(a), Phone(a), a.IncomeType, a.BaeminConnectId, null);
        if (a.Foreign) { rider.Nationality = Nationality.Foreign; rider.VisaType = a.VisaType; }
        if (a.GiftConsent) db.Consents.Add(new RiderConsent { RiderId = rider.Id, Kind = ConsentKind.GiftReceive, Version = BranchServices.GiftConsentVersion, AgreedAtUtc = a.SubmittedAtUtc ?? NowUtc });
        a.Status = JoinStatus.Accepted; a.RiderId = rider.Id; a.UpdatedAtUtc = NowUtc;
        await RecordChecksAsync(actor, a, rider.Id, branchId, confirmed ?? []);
        await db.SaveChangesAsync();
        var (login, code) = await svc.IssueCodeAsync(actor, rider.Id);
        return (rider, login, code);
    }

    public async Task ReturnAsync(Actor actor, long appId, string? note)
    {
        var a = await db.JoinApplications.FirstOrDefaultAsync(x => x.Id == appId && x.Status == JoinStatus.Submitted) ?? throw new InvalidOperationException("처리할 신청이 없어요.");
        EnsureCanSee(actor, a);
        var n = (note ?? "").Trim();
        a.Status = JoinStatus.Returned; a.ReturnNote = n.Length == 0 ? "서류를 다시 확인해 주세요." : n[..Math.Min(120, n.Length)]; a.UpdatedAtUtc = NowUtc;
        await db.SaveChangesAsync();
    }

    private async Task<int> RecordChecksAsync(Actor actor, JoinApplication a, int riderId, int branchId, IEnumerable<ComplianceKind> kinds)
    {
        var today = DateOnly.FromDateTime(Kst.ToKst(NowUtc));
        var set = kinds.Where(k => k is ComplianceKind.CriminalRecord or ComplianceKind.LicenseValidity or ComplianceKind.PaidTransportInsurance).Distinct().ToList();
        var docs = await db.JoinDocuments.Where(d => d.ApplicationId == a.Id).ToListAsync();
        foreach (var k in set)
        {
            db.Compliance.Add(new RiderCompliance
            {
                RiderId = riderId, BranchId = branchId, Kind = k, Passed = true, CheckedOn = today, CheckedByUserId = actor.UserId,
                ValidUntil = k == ComplianceKind.PaidTransportInsurance ? a.InsuranceUntil : null,
                Note = k switch
                {
                    ComplianceKind.CriminalRecord => "배민 확인(파트너센터 등록)",
                    ComplianceKind.PaidTransportInsurance => a.Insurance == InsuranceKind.BaeminHourly ? "가입 때 확인 · 시간제보험(배민커넥트)" : "가입 때 확인 · 개인 유상운송보험 증권",
                    _ => "가입 때 확인",
                },
            });
            db.AuditLogs.Add(new AuditLog { AtUtc = NowUtc, ActorUserId = actor.UserId, Action = "compliance." + k, Target = $"rider:{riderId}:통과(가입)", BranchId = branchId });
            foreach (var d in docs.Where(d => ToCompliance(d.Kind) == k)) Remove(d);
        }
        return set.Count;
    }

    // 받은 뒤 남아 있는 서류를 보고 「확인 끝」 — 남은 서류 종류마다 확인 기록을 남기고 파일을 지운다
    public async Task<int> ConfirmKeptAsync(Actor actor, long appId)
    {
        var a = await db.JoinApplications.FirstAsync(x => x.Id == appId);
        EnsureCanSee(actor, a);
        if (a.Status != JoinStatus.Accepted || a.RiderId is not { } rid || a.BranchId is not { } bid) throw new InvalidOperationException("받은 신청만 확인할 수 있어요.");
        var kinds = (await db.JoinDocuments.Where(d => d.ApplicationId == appId).Select(d => d.Kind).ToListAsync()).Select(ToCompliance).ToList();
        var n = await RecordChecksAsync(actor, a, rid, bid, kinds);
        await db.SaveChangesAsync();
        return n;
    }

    // 기록 없이 서류만 지우기(지사장이 누름)
    public async Task<int> PurgeDocsAsync(Actor actor, long appId)
    {
        var a = await db.JoinApplications.FirstAsync(x => x.Id == appId);
        EnsureCanSee(actor, a);
        var docs = await db.JoinDocuments.Where(d => d.ApplicationId == appId).ToListAsync();
        foreach (var d in docs) Remove(d);
        await db.SaveChangesAsync();
        return docs.Count;
    }

    public async Task<List<(JoinApplication App, List<JoinDocument> Docs)>> AcceptedWithDocsAsync(Actor actor)
    {
        if (actor.Role == Role.Rider) throw new ScopeViolationException("지사장 · 대표만 봅니다.");
        var q = db.JoinApplications.Where(a => a.Status == JoinStatus.Accepted && db.JoinDocuments.Any(d => d.ApplicationId == a.Id));
        if (!actor.IsOwner) q = q.Where(a => a.BranchId == actor.BranchId);
        var list = new List<(JoinApplication, List<JoinDocument>)>();
        foreach (var a in await q.ToListAsync()) list.Add((a, await DocsAsync(a.Id)));
        return list;
    }
}
