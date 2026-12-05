using Hongdal.Branch.Domain;
using Microsoft.EntityFrameworkCore;

namespace Hongdal.Branch.Infrastructure;

// 지역 고르기(12-05 사용자): 로고의 □를 누르면 3D 지도 → 시도 → (서울) 구 → 「여기서 타고 싶어요」.
// 처음엔 서울, 다음 경기 · 인천, 그다음 부산 · 지방으로 넓혀 간다. 대표는 같은 지도에서 지역별 희망 신청과 지사장 상황을 본다.
// 받는 것은 지역 · 주 건수 구간 · 타는 때 · 지금 소속뿐(이름 · 전화 · 위치 없음).
public sealed record MapBranch(int No, string Name, string[] Districts, bool Open, string Grade);
public sealed record MapCount(string Key, int Count);
public sealed record OwnerMapRow(int No, string Name, string[] Districts, bool Open, string Grade, string? Manager, int Riders, int WeekDeliveries, int Wishes);
public sealed record OwnerMap(List<OwnerMapRow> Branches, List<MapCount> ByProvince, List<MapCount> ByDistrict, List<MapCount> ByBand, int Total);

public sealed class RegionMap(BranchDbContext db, TimeProvider clock)
{
    public const int MaxPerClient = 10;
    public static readonly string[] Bands = ["100건 아래", "100~200건", "200건 넘게"];
    public static readonly string[] TimeSlots = ["점심", "저녁", "심야", "주말"];
    public static readonly string[] Currents = ["배민커넥트", "다른 협력사", "처음 해 봐요"];
    public static readonly Dictionary<string, string> Provinces = new()
    {
        ["11"] = "서울", ["21"] = "부산", ["22"] = "대구", ["23"] = "인천", ["24"] = "광주", ["25"] = "대전", ["26"] = "울산", ["29"] = "세종",
        ["31"] = "경기", ["32"] = "강원", ["33"] = "충북", ["34"] = "충남", ["35"] = "전북", ["36"] = "전남", ["37"] = "경북", ["38"] = "경남", ["39"] = "제주",
    };
    public static readonly HashSet<string> SeoulDistricts =
    [
        "종로구", "중구", "용산구", "성동구", "광진구", "동대문구", "중랑구", "성북구", "강북구", "도봉구", "노원구", "은평구", "서대문구",
        "마포구", "양천구", "강서구", "구로구", "금천구", "영등포구", "동작구", "관악구", "서초구", "강남구", "송파구", "강동구",
    ];

    // EnsureCreated는 이미 있는 DB에 새 표를 만들지 않는다 — 운영 DB에도 이 표만 더한다.
    public static void EnsureTable(BranchDbContext db) => SchemaAdd.EnsureNewTables(db);

    public async Task<List<MapBranch>> BranchesAsync() =>
        (await db.Branches.OrderBy(b => b.Number).ToListAsync())
        .Select(b => new MapBranch(b.Number, b.Name, Split(b.Districts), b.Status == BranchStatus.Open, b.Grade.ToString())).ToList();

    public async Task<List<RegionWish>> MineAsync(string clientKey) =>
        string.IsNullOrEmpty(clientKey) ? [] : await db.RegionWishes.Where(w => w.ClientKey == clientKey).OrderBy(w => w.Id).ToListAsync();

    // 잘못된 값이면 까닭을, 남겼으면 null. 같은 지역은 새 값으로 바꾼다.
    public async Task<string?> AddAsync(string clientKey, string? province, string? district, string? band, IEnumerable<string> times, string? current)
    {
        if (string.IsNullOrWhiteSpace(clientKey) || clientKey.Length > 64) return "다시 시도해 주세요.";
        if (province is null || !Provinces.ContainsKey(province)) return "지역을 다시 골라 주세요.";
        district = string.IsNullOrWhiteSpace(district) ? null : district.Trim();
        if (district is not null && (province != "11" || !SeoulDistricts.Contains(district))) return "구를 다시 골라 주세요.";
        if (band is null || !Bands.Contains(band)) return "주 건수를 골라 주세요.";
        if (current is null || !Currents.Contains(current)) return "지금 소속을 골라 주세요.";
        var t = times.Where(TimeSlots.Contains).Distinct().ToArray();

        var same = await db.RegionWishes.Where(w => w.ClientKey == clientKey && w.ProvinceCode == province && w.District == district).ToListAsync();
        if (same.Count == 0 && await db.RegionWishes.CountAsync(w => w.ClientKey == clientKey) >= MaxPerClient)
            return $"지역은 {MaxPerClient}곳까지 남길 수 있어요.";
        db.RegionWishes.RemoveRange(same);
        db.RegionWishes.Add(new RegionWish { ProvinceCode = province, District = district, WeeklyBand = band, Times = string.Join(",", t), Current = current, ClientKey = clientKey, CreatedAtUtc = clock.GetUtcNow().UtcDateTime });
        await db.SaveChangesAsync();
        return null;
    }

    public async Task RemoveAsync(string clientKey, long id)
    {
        var w = await db.RegionWishes.FirstOrDefaultAsync(x => x.Id == id && x.ClientKey == clientKey);
        if (w is null) return;
        db.RegionWishes.Remove(w);
        await db.SaveChangesAsync();
    }

    // 대표만: 지역별 희망 신청 수와 지사마다 지사장 · 기사님 · 이번 주 건수.
    public async Task<OwnerMap> OwnerAsync(Actor actor)
    {
        if (!actor.IsOwner) throw new UnauthorizedAccessException("대표만 볼 수 있어요.");
        var now = clock.GetUtcNow().UtcDateTime;
        var (ws, we) = (MissionWeek.StartUtc(now), MissionWeek.EndUtc(now));
        var wishes = await db.RegionWishes.Select(w => new { w.ProvinceCode, w.District, w.WeeklyBand }).ToListAsync();
        var byDistrict = wishes.Where(w => w.District != null).GroupBy(w => w.District!).ToDictionary(g => g.Key, g => g.Count());
        var managers = await db.Users.Where(u => u.Role == Role.Manager && u.BranchId != null).Select(u => new { u.BranchId, u.Login }).ToListAsync();
        var members = (await db.Memberships.ToListAsync()).Where(m => m.ActiveAt(now)).ToList();
        var week = await db.Deliveries.Where(d => d.Status == DeliveryStatus.Completed && d.CompletedAtUtc >= ws && d.CompletedAtUtc < we)
            .GroupBy(d => d.BranchId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);

        var rows = new List<OwnerMapRow>();
        foreach (var b in await db.Branches.OrderBy(b => b.Number).ToListAsync())
        {
            var gus = Split(b.Districts);
            rows.Add(new OwnerMapRow(b.Number, b.Name, gus, b.Status == BranchStatus.Open, b.Grade.ToString(),
                managers.FirstOrDefault(m => m.BranchId == b.Id)?.Login, members.Count(m => m.BranchId == b.Id),
                week.GetValueOrDefault(b.Id), gus.Sum(g => byDistrict.GetValueOrDefault(g))));
        }
        static List<MapCount> Count<T>(IEnumerable<T> xs, Func<T, string?> key) =>
            xs.Select(key).Where(k => k != null).GroupBy(k => k!).Select(g => new MapCount(g.Key, g.Count())).OrderByDescending(c => c.Count).ToList();
        return new OwnerMap(rows, Count(wishes, w => w.ProvinceCode), Count(wishes, w => w.District), Count(wishes, w => w.WeeklyBand), wishes.Count);
    }

    private static string[] Split(string s) => s.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
