using Hongdal.Branch.Domain;
using Microsoft.EntityFrameworkCore;

namespace Hongdal.Branch.Infrastructure;

// 기사님 신청(12-05 사용자): 첫 화면 「기사님」 문 → 신청. 서류 · 계좌는 받지 않는다(가입은 협력사 계약 뒤 따로).
// 보기: 대표는 전부, 지사장은 자기 지사 구(Districts)에 들어온 신청만. 권한은 여기서(서버) 검사한다.
public sealed record ApplyForm(string? Name, string? Phone, string? Province, string? District, string? Band, string? Current,
    string[] Times, string? Vehicle, string? StartWhen, string? Note, bool Privacy);
public sealed record ApplyView(long Id, ApplyStatus Status, string Name, string Phone, string Province, string? District, string Band, string Current,
    string[] Times, string Vehicle, string StartWhen, string? Note, string? OwnerMemo, DateTime CreatedAtUtc, RiderApplicationAlertStatus? AlertStatus);

public sealed class RiderApplyService(BranchDbContext db, FieldProtector protector, TimeProvider clock)
{
    public static readonly string[] Vehicles = ["내 명의 오토바이가 있어요", "리스 · 렌탈로 탈 거예요", "아직 없어요"];
    public static readonly string[] Starts = ["바로", "1월부터", "아직 몰라요"];
    public const int DailyCap = 300;

    private DateTime NowUtc => clock.GetUtcNow().UtcDateTime;
    private string? P(string f, string? v) => protector.Protect(f, string.IsNullOrWhiteSpace(v) ? null : v.Trim());
    private string U(string f, string? v) => protector.Unprotect(f, v) ?? "";

    public Task<RiderApplication?> MineAsync(string clientKey) =>
        string.IsNullOrEmpty(clientKey) ? Task.FromResult<RiderApplication?>(null)
            : db.RiderApplications.Where(a => a.ClientKey == clientKey).OrderByDescending(a => a.Id).FirstOrDefaultAsync();

    public ApplyForm FormOf(RiderApplication a) => new(U("apply.name", a.NameProtected), U("apply.phone", a.PhoneProtected), a.ProvinceCode, a.District,
        a.WeeklyBand, a.Current, a.Times.Split(',', StringSplitOptions.RemoveEmptyEntries), a.Vehicle, a.StartWhen, a.Note, true);

    // 잘못된 값이면 까닭, 받았으면 null. 아직 「새 신청」이면 같은 브라우저에서 고칠 수 있다.
    public async Task<string?> SubmitAsync(string clientKey, ApplyForm f)
    {
        if (string.IsNullOrWhiteSpace(clientKey) || clientKey.Length > 64) return "다시 시도해 주세요.";
        if (!f.Privacy) return "개인정보 수집 · 이용에 동의해 주세요.";
        var name = (f.Name ?? "").Trim();
        if (name.Length is < 2 or > 30) return "이름을 적어 주세요.";
        var phone = MobileNumber(f.Phone);
        if (phone is null) return "휴대폰 번호를 010으로 시작하는 11자리로 적어 주세요.";
        if (f.Province is null || !RegionMap.Provinces.ContainsKey(f.Province)) return "지역을 골라 주세요.";
        if (!RegionDistricts.IsValid(f.Province, f.District)) return "타고 싶은 구 · 시 · 군을 골라 주세요.";
        if (f.Band is null || !RegionMap.Bands.Contains(f.Band)) return "주 건수를 골라 주세요.";
        if (f.Current is null || !RegionMap.Currents.Contains(f.Current)) return "지금 배달을 골라 주세요.";
        var times = RiderAvailability.Normalize(f.Times);
        if (f.Vehicle is null || !Vehicles.Contains(f.Vehicle)) return "탈 것을 골라 주세요.";
        if (f.StartWhen is null || !Starts.Contains(f.StartWhen)) return "언제부터 타실지 골라 주세요.";

        // SQLite 쓰기 트랜잭션 안에서 기존 신청을 확인한다. 같은 브라우저의 동시 제출도 최초 한 번만 알린다.
        await using var transaction = await db.Database.BeginTransactionAsync();
        var a = await MineAsync(clientKey);
        if (a is not null && a.Status != ApplyStatus.New) return "이미 이야기 중이에요. 바꿀 것은 놀러오는 방에서 말해 주세요.";
        if (a is null)
        {
            if (await db.RiderApplications.CountAsync(x => x.CreatedAtUtc > NowUtc.AddDays(-1)) >= DailyCap) return "오늘 신청이 너무 많아요. 내일 다시 해 주세요.";
            a = new RiderApplication { ClientKey = clientKey, CreatedAtUtc = NowUtc, Alert = new RiderApplicationAlert() };
            db.RiderApplications.Add(a);
        }
        a.NameProtected = P("apply.name", name); a.PhoneProtected = P("apply.phone", Pretty(phone)); a.PhoneLast4 = phone[^4..];
        a.ProvinceCode = f.Province; a.District = Clip(f.District, 30); a.WeeklyBand = f.Band; a.Current = f.Current;
        a.Times = string.Join(',', times); a.Vehicle = f.Vehicle; a.StartWhen = f.StartWhen; a.Note = Clip(f.Note, 300);
        a.PrivacyAgreedAtUtc = NowUtc; a.UpdatedAtUtc = NowUtc;
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return null;
    }

    // ── 대표 · 지사장 ──
    public async Task<List<ApplyView>> ListAsync(Actor actor)
    {
        var q = await Scope(actor);
        if (actor.IsOwner) q = q.Include(a => a.Alert);
        return (await q.OrderBy(a => a.Status == ApplyStatus.Declined).ThenByDescending(a => a.Id).Take(300).ToListAsync())
            .Select(a => new ApplyView(a.Id, a.Status, U("apply.name", a.NameProtected), U("apply.phone", a.PhoneProtected), a.ProvinceCode, a.District,
                a.WeeklyBand, a.Current, a.Times.Split(',', StringSplitOptions.RemoveEmptyEntries), a.Vehicle, a.StartWhen, a.Note, a.OwnerMemo, a.CreatedAtUtc,
                actor.IsOwner ? a.Alert?.Status : null))
            .ToList();
    }

    public async Task SetStatusAsync(Actor actor, long id, ApplyStatus status, string? memo)
    {
        var a = await (await Scope(actor)).FirstOrDefaultAsync(x => x.Id == id) ?? throw new InvalidOperationException("신청을 찾지 못했어요.");
        a.Status = status; a.OwnerMemo = Clip(memo, 200); a.UpdatedAtUtc = NowUtc;
        db.AuditLogs.Add(new AuditLog { AtUtc = NowUtc, ActorUserId = actor.UserId, Action = "apply.status." + status, Target = $"apply:{id}", BranchId = actor.BranchId });
        await db.SaveChangesAsync();
    }

    // 대표: 전부. 지사장: 자기 지사의 구(서울)만. 그 밖에는 볼 수 없다.
    private async Task<IQueryable<RiderApplication>> Scope(Actor actor)
    {
        if (actor.IsOwner) return db.RiderApplications;
        if (actor.Role != Role.Manager || actor.BranchId is not { } bid) throw new UnauthorizedAccessException("대표 · 지사장만 볼 수 있어요.");
        var districts = (await db.Branches.Where(b => b.Id == bid).Select(b => b.Districts).FirstOrDefaultAsync() ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();   // List: 배열 Contains는 EF가 못 옮김(span 오버로드)
        return db.RiderApplications.Where(a => a.ProvinceCode == "11" && a.District != null && districts.Contains(a.District));
    }

    public static string? MobileNumber(string? input)
    {
        if (input is null || input.Any(c => !char.IsAsciiDigit(c) && c is not (' ' or '-'))) return null;
        var digits = new string(input.Where(char.IsAsciiDigit).ToArray());
        return digits.Length == 11 && digits.StartsWith("010", StringComparison.Ordinal) ? digits : null;
    }

    private static string Pretty(string digits) => $"{digits[..3]}-{digits[3..7]}-{digits[7..]}";
    private static string? Clip(string? s, int n) => string.IsNullOrWhiteSpace(s) ? null : (s.Trim().Length > n ? s.Trim()[..n] : s.Trim());
}
