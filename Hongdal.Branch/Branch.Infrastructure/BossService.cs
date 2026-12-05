using Hongdal.Branch.Domain;
using Microsoft.EntityFrameworkCore;

namespace Hongdal.Branch.Infrastructure;

// 지사장 신청 · 명함과 스티커 보내기(12-05 사용자): 지사장이 되면 대표가 명함 · 스티커를 보내 줘야 하니,
// 신청할 때 받을 주소를 같이 받는다. 이름 · 휴대폰 · 주소는 암호화해서 두고, 대표(보내는 사람)만 풀어 본다.
public sealed record BossForm(string? Name, string? Phone, string? Province, string? District, string? Band, string? Experience, string? Note,
    string? CardName, string? Recipient, string? ShipPhone, string? Zip, string? Address, string? AddressDetail, bool Privacy);
public sealed record BossView(long Id, BossStatus Status, string Name, string Phone, string Province, string? District, string Band, string Experience,
    string? Note, string CardName, string Recipient, string ShipPhone, string? Zip, string Address, string? OwnerMemo, DateTime CreatedAtUtc, int Supplies);
public sealed record SupplyView(long Id, int? BranchId, string? BranchName, long? BossApplicationId, string Items, string Recipient, string Phone,
    string? Zip, string Address, SupplyStatus Status, string? TrackingNo, DateTime CreatedAtUtc, DateTime? ShippedAtUtc);

public sealed class BossService(BranchDbContext db, FieldProtector protector, TimeProvider clock)
{
    // 처음 보내는 꾸러미(12-05 인쇄 파일 기준). 대표가 보낼 때 고칠 수 있다.
    public static readonly (string Key, string Name, int Default)[] Kit =
    [
        ("card", "명함", 200), ("rider", "기사님 카드", 200), ("box", "배달통 원방각 스티커", 50),
        ("holoL", "홀로그램 큰 스티커", 20), ("holoS", "홀로그램 작은 스티커", 50),
    ];
    public static readonly string[] Experiences = ["배민커넥트로 타요", "다른 협력사에서 타요", "배달은 처음이에요"];

    private DateTime NowUtc => clock.GetUtcNow().UtcDateTime;
    private string? P(string f, string? v) => protector.Protect(f, string.IsNullOrWhiteSpace(v) ? null : v.Trim());
    private string U(string f, string? v) => protector.Unprotect(f, v) ?? "";

    public Task<BossApplication?> MineAsync(string clientKey) =>
        string.IsNullOrEmpty(clientKey) ? Task.FromResult<BossApplication?>(null)
            : db.BossApplications.Where(a => a.ClientKey == clientKey).OrderByDescending(a => a.Id).FirstOrDefaultAsync();

    public BossForm FormOf(BossApplication a)
    {
        var addr = U("boss.address", a.AddressProtected).Split('\n', 2);
        return new BossForm(U("boss.name", a.NameProtected), U("boss.phone", a.PhoneProtected), a.ProvinceCode, a.District, a.WeeklyBand, a.Experience, a.Note,
            U("boss.card", a.CardNameProtected), U("boss.recipient", a.RecipientProtected), U("boss.shipphone", a.ShipPhoneProtected), a.ZipCode,
            addr[0], addr.Length > 1 ? addr[1] : null, true);
    }

    // 잘못된 값이면 까닭, 받았으면 null. 아직 「새 신청」이면 같은 브라우저에서 고칠 수 있다.
    public async Task<string?> SubmitAsync(string clientKey, BossForm f)
    {
        if (string.IsNullOrWhiteSpace(clientKey) || clientKey.Length > 64) return "다시 시도해 주세요.";
        if (!f.Privacy) return "개인정보 수집 · 이용에 동의해 주세요.";
        var name = (f.Name ?? "").Trim(); var phone = Digits(f.Phone);
        if (name.Length is < 2 or > 30) return "이름을 적어 주세요.";
        if (phone.Length is < 10 or > 11 || !phone.StartsWith("01")) return "휴대폰 번호를 확인해 주세요.";
        if (f.Province is null || !RegionMap.Provinces.ContainsKey(f.Province)) return "지역을 골라 주세요.";
        if (!RegionDistricts.IsValid(f.Province, f.District)) return "맡고 싶은 구 · 시 · 군을 골라 주세요.";
        if (f.Band is null || !RegionMap.Bands.Contains(f.Band)) return "주 건수를 골라 주세요.";
        if (f.Experience is null || !Experiences.Contains(f.Experience)) return "지금 배달 경험을 골라 주세요.";
        var zip = Digits(f.Zip);
        if (zip.Length != 5) return "우편번호 다섯 자리를 적어 주세요.";
        if (string.IsNullOrWhiteSpace(f.Address) || f.Address.Trim().Length < 5) return "받을 주소를 적어 주세요.";
        var recipient = string.IsNullOrWhiteSpace(f.Recipient) ? name : f.Recipient.Trim();
        var shipPhone = string.IsNullOrWhiteSpace(f.ShipPhone) ? phone : Digits(f.ShipPhone);
        if (shipPhone.Length is < 9 or > 11) return "받는 분 연락처를 확인해 주세요.";

        var a = await MineAsync(clientKey);
        if (a is not null && a.Status != BossStatus.New) return "이미 대표와 이야기 중이에요. 바꿀 것은 놀러오는 방에서 말해 주세요.";
        if (a is null)
        {
            if (await db.BossApplications.CountAsync(x => x.CreatedAtUtc > NowUtc.AddDays(-1)) >= 200) return "오늘 신청이 너무 많아요. 내일 다시 해 주세요.";
            a = new BossApplication { ClientKey = clientKey, CreatedAtUtc = NowUtc };
            db.BossApplications.Add(a);
        }
        a.NameProtected = P("boss.name", name); a.PhoneProtected = P("boss.phone", Pretty(phone)); a.PhoneLast4 = phone[^4..];
        a.ProvinceCode = f.Province; a.District = Clip(f.District, 30); a.WeeklyBand = f.Band; a.Experience = f.Experience; a.Note = Clip(f.Note, 300);
        a.CardNameProtected = P("boss.card", Clip(string.IsNullOrWhiteSpace(f.CardName) ? name : f.CardName, 20));
        a.RecipientProtected = P("boss.recipient", Clip(recipient, 30)); a.ShipPhoneProtected = P("boss.shipphone", Pretty(shipPhone));
        a.ZipCode = zip; a.AddressProtected = P("boss.address", Clip(f.Address, 120) + (string.IsNullOrWhiteSpace(f.AddressDetail) ? "" : "\n" + Clip(f.AddressDetail, 80)));
        a.PrivacyAgreedAtUtc = NowUtc; a.UpdatedAtUtc = NowUtc;
        await db.SaveChangesAsync();
        return null;
    }

    // ── 대표 ──
    public async Task<List<BossView>> ListAsync(Actor actor)
    {
        EnsureOwner(actor);
        var counts = await db.SupplyRequests.Where(s => s.BossApplicationId != null).GroupBy(s => s.BossApplicationId!.Value).ToDictionaryAsync(g => g.Key, g => g.Count());
        return (await db.BossApplications.OrderBy(a => a.Status == BossStatus.Declined).ThenByDescending(a => a.Id).Take(300).ToListAsync())
            .Select(a => { var f = FormOf(a); return new BossView(a.Id, a.Status, f.Name ?? "", f.Phone ?? "", a.ProvinceCode, a.District, a.WeeklyBand, a.Experience, a.Note,
                f.CardName ?? "", f.Recipient ?? "", f.ShipPhone ?? "", a.ZipCode, (f.Address + " " + f.AddressDetail).Trim(), a.OwnerMemo, a.CreatedAtUtc, counts.GetValueOrDefault(a.Id)); })
            .ToList();
    }

    public async Task SetStatusAsync(Actor actor, long id, BossStatus status, string? memo)
    {
        EnsureOwner(actor);
        var a = await db.BossApplications.FirstOrDefaultAsync(x => x.Id == id) ?? throw new InvalidOperationException("신청을 찾지 못했어요.");
        a.Status = status; a.OwnerMemo = Clip(memo, 200); a.UpdatedAtUtc = NowUtc;
        Audit(actor, "boss.status." + status, $"boss:{id}", null);
        await db.SaveChangesAsync();
    }

    // 신청서의 주소로 꾸러미 보내기(보낼 목록을 만든다 — 실제 발송은 대표가 택배로)
    public async Task<long> CreateFromApplicationAsync(Actor actor, long id, string items)
    {
        EnsureOwner(actor);
        var a = await db.BossApplications.FirstOrDefaultAsync(x => x.Id == id) ?? throw new InvalidOperationException("신청을 찾지 못했어요.");
        if (string.IsNullOrWhiteSpace(items)) throw new InvalidOperationException("보낼 것을 골라 주세요.");
        var s = new SupplyRequest { BossApplicationId = id, RequestedByUserId = actor.UserId, Items = Clip(items, 200)!, RecipientProtected = Re(a.RecipientProtected, "boss.recipient"),
            PhoneProtected = Re(a.ShipPhoneProtected, "boss.shipphone"), ZipCode = a.ZipCode, AddressProtected = Re(a.AddressProtected, "boss.address"), CreatedAtUtc = NowUtc };
        db.SupplyRequests.Add(s); Audit(actor, "supply.create", $"boss:{id}", null);
        await db.SaveChangesAsync();
        return s.Id;
    }

    // ── 지사장: 명함 · 스티커 더 부탁하기 ──
    public async Task<string?> RequestAsync(Actor actor, string items, string? recipient, string? phone, string? zip, string? address, string? detail)
    {
        if (actor.Role != Role.Manager && !actor.IsOwner) return "지사장만 부탁할 수 있어요.";
        if (string.IsNullOrWhiteSpace(items)) return "필요한 것을 골라 주세요.";
        var z = Digits(zip); var ph = Digits(phone);
        if (string.IsNullOrWhiteSpace(recipient)) return "받는 분을 적어 주세요.";
        if (ph.Length is < 9 or > 11) return "받는 분 연락처를 확인해 주세요.";
        if (z.Length != 5) return "우편번호 다섯 자리를 적어 주세요.";
        if (string.IsNullOrWhiteSpace(address) || address.Trim().Length < 5) return "받을 주소를 적어 주세요.";
        if (await db.SupplyRequests.CountAsync(s => s.RequestedByUserId == actor.UserId && s.Status == SupplyStatus.Requested) >= 3) return "아직 보내지 않은 부탁이 3건 있어요. 받은 뒤에 다시 부탁해 주세요.";
        db.SupplyRequests.Add(new SupplyRequest { BranchId = actor.BranchId, RequestedByUserId = actor.UserId, Items = Clip(items, 200)!,
            RecipientProtected = P("supply.recipient", Clip(recipient, 30)), PhoneProtected = P("supply.phone", Pretty(ph)), ZipCode = z,
            AddressProtected = P("supply.address", Clip(address, 120) + (string.IsNullOrWhiteSpace(detail) ? "" : "\n" + Clip(detail, 80))), CreatedAtUtc = NowUtc });
        Audit(actor, "supply.request", $"branch:{actor.BranchId}", actor.BranchId);
        await db.SaveChangesAsync();
        return null;
    }

    public async Task<List<SupplyView>> SuppliesAsync(Actor actor)
    {
        if (actor.Role != Role.Manager && !actor.IsOwner) return [];
        var q = db.SupplyRequests.AsQueryable();
        if (!actor.IsOwner) q = q.Where(s => s.RequestedByUserId == actor.UserId);
        var branches = await db.Branches.ToDictionaryAsync(b => b.Id, b => b.Name);
        return (await q.OrderBy(s => s.Status).ThenByDescending(s => s.Id).Take(200).ToListAsync()).Select(s =>
        {
            var (fr, fp, fa) = s.BossApplicationId is null ? ("supply.recipient", "supply.phone", "supply.address") : ("boss.recipient", "boss.shipphone", "boss.address");
            return new SupplyView(s.Id, s.BranchId, s.BranchId is { } b ? branches.GetValueOrDefault(b) : null, s.BossApplicationId, s.Items,
                U(fr, s.RecipientProtected), U(fp, s.PhoneProtected), s.ZipCode, U(fa, s.AddressProtected).Replace('\n', ' '), s.Status, s.TrackingNo, s.CreatedAtUtc, s.ShippedAtUtc);
        }).ToList();
    }

    // 지사장 화면: 지난번에 적은 주소를 미리 채운다
    public async Task<(string Recipient, string Phone, string? Zip, string Address, string? Detail)?> LastAddressAsync(Actor actor)
    {
        var s = await db.SupplyRequests.Where(x => x.RequestedByUserId == actor.UserId && x.BossApplicationId == null).OrderByDescending(x => x.Id).FirstOrDefaultAsync();
        if (s is null) return null;
        var addr = U("supply.address", s.AddressProtected).Split('\n', 2);
        return (U("supply.recipient", s.RecipientProtected), U("supply.phone", s.PhoneProtected), s.ZipCode, addr[0], addr.Length > 1 ? addr[1] : null);
    }

    public async Task ShipAsync(Actor actor, long id, string? tracking, bool cancel = false)
    {
        EnsureOwner(actor);
        var s = await db.SupplyRequests.FirstOrDefaultAsync(x => x.Id == id) ?? throw new InvalidOperationException("부탁을 찾지 못했어요.");
        s.Status = cancel ? SupplyStatus.Canceled : SupplyStatus.Shipped; s.TrackingNo = Clip(tracking, 40); s.ShippedAtUtc = cancel ? null : NowUtc;
        Audit(actor, cancel ? "supply.cancel" : "supply.ship", $"supply:{id}", s.BranchId);
        await db.SaveChangesAsync();
    }

    public static string KitText(IEnumerable<(string Name, int Qty)> picked) => string.Join(" · ", picked.Where(p => p.Qty > 0).Select(p => $"{p.Name} {p.Qty}"));

    private string? Re(string? stored, string field) => stored; // 같은 필드 이름으로 풀도록 그대로 옮긴다(SuppliesAsync가 신청서 필드로 푼다)
    private static void EnsureOwner(Actor actor) { if (!actor.IsOwner) throw new UnauthorizedAccessException("대표만 할 수 있어요."); }
    private void Audit(Actor actor, string action, string target, int? branchId) =>
        db.AuditLogs.Add(new AuditLog { AtUtc = NowUtc, ActorUserId = actor.UserId, Action = action, Target = target, BranchId = branchId });
    private static string Digits(string? s) => new((s ?? "").Where(char.IsDigit).ToArray());
    private static string Pretty(string d) => d.Length == 11 ? $"{d[..3]}-{d[3..7]}-{d[7..]}" : d.Length == 10 ? $"{d[..3]}-{d[3..6]}-{d[6..]}" : d;
    private static string? Clip(string? s, int n) => string.IsNullOrWhiteSpace(s) ? null : (s.Trim().Length > n ? s.Trim()[..n] : s.Trim());
}
