namespace Hongdal.Branch.Domain;

// 기사님이 지금 배달해도 되는 상태인지 — 배민커넥트비즈 운영 가이드(협력사 사장님 의무사항 · 외국인 라이더 등록)를 그대로 옮긴 판단.
//  · 범죄경력: 생활물류서비스산업발전법상 조회 의무는 소화물배송대행 「인증사업자」(우아한청년들 등)에 있다 — 배민커넥트 가입 · 재계약 때 배민이 확인.
//    협력사(홍달)는 기사님께 회보서를 받지 않는다(민감정보). 배민이 매월 주는 법령 · 교육 자료만 공지로 돌린다. 계약 때 다시 확인 필요.
//  · 운전자격: 면허 효력(정지 여부)을 경찰청 안전운전 통합민원에서 — 최소 분기 1회.
//  · 유상운송보험: 의무(신규 2026-06-03~, 기존 2026-12-03~). 보험증권으로 종류 · 유효기간 · 대인 한도, 또는 파트너센터 시간제보험 — 최소 분기 1회.
//  · 외국인: F-2 · F-5 · F-6만. 배민커넥트 외국인 서류 등록 완료 → 사장님 채널로 ID 전달(+1영업일) → 운행. 체류 만료 전 갱신.
public enum EligibilityLevel { Ok = 0, Soon = 1, Blocked = 2 }

public sealed record EligibilityItem(ComplianceKind Kind, EligibilityLevel Level, string Text);

public static class RiderEligibility
{
    public static readonly string[] AllowedVisas = ["F-2", "F-5", "F-6"];
    public const int QuarterDays = 92;          // 분기 1회
    public const int SoonDays = 14;             // 이만큼 남으면 「곧」

    public static string NormalizeVisa(string? raw)
    {
        var t = (raw ?? "").Trim().ToUpperInvariant().Replace(" ", "");
        if (t.Length == 2 && t[0] is >= 'A' and <= 'Z' && char.IsDigit(t[1])) t = $"{t[0]}-{t[1]}";
        return t;
    }

    public static bool VisaAllowed(string? visa) => AllowedVisas.Contains(NormalizeVisa(visa));

    public static List<EligibilityItem> Check(Rider rider, IEnumerable<RiderCompliance> records, DateOnly today)
    {
        var items = new List<EligibilityItem>();
        RiderCompliance? Last(ComplianceKind k) => records.Where(r => r.RiderId == rider.Id && r.Kind == k).OrderByDescending(r => r.CheckedOn).FirstOrDefault();

        items.Add(Periodic(Last(ComplianceKind.LicenseValidity), ComplianceKind.LicenseValidity, "운전면허 효력", today));
        items.Add(Periodic(Last(ComplianceKind.PaidTransportInsurance), ComplianceKind.PaidTransportInsurance, "유상운송보험", today));

        if (rider.Nationality == Nationality.Foreign)
        {
            var visa = NormalizeVisa(rider.VisaType);
            if (!VisaAllowed(visa)) items.Add(new(ComplianceKind.ForeignStatus, EligibilityLevel.Blocked, $"비자 {(visa.Length == 0 ? "미입력" : visa)} — 협력사 라이더는 F-2 · F-5 · F-6만"));
            else if (rider.StayUntil is { } until && until < today) items.Add(new(ComplianceKind.ForeignStatus, EligibilityLevel.Blocked, $"체류기간 만료({until:yy.MM.dd})"));
            else if (rider.BaeminForeignVerifiedAtUtc is null) items.Add(new(ComplianceKind.ForeignStatus, EligibilityLevel.Blocked, $"{visa} · 배민커넥트 외국인 서류 등록 완료 전"));
            else if (rider.BaeminIdSentAtUtc is null) items.Add(new(ComplianceKind.ForeignStatus, EligibilityLevel.Blocked, $"{visa} · 사장님 채널로 외국인 등록 요청 · ID 전달 전"));
            else if (rider.StayUntil is { } soon && soon <= today.AddDays(30)) items.Add(new(ComplianceKind.ForeignStatus, EligibilityLevel.Soon, $"{visa} · 체류 만료 {soon:yy.MM.dd} — 갱신 확인"));
            else items.Add(new(ComplianceKind.ForeignStatus, EligibilityLevel.Ok, $"{visa}" + (rider.StayUntil is { } u ? $" · 체류 {u:yy.MM.dd}까지" : "")));
        }
        return items;
    }

    public static EligibilityLevel Overall(IEnumerable<EligibilityItem> items) => items.Select(i => i.Level).DefaultIfEmpty(EligibilityLevel.Ok).Max();

    private static EligibilityItem Periodic(RiderCompliance? last, ComplianceKind kind, string name, DateOnly today)
    {
        if (last is null) return new(kind, EligibilityLevel.Blocked, $"{name} 확인 전");
        if (!last.Passed) return new(kind, EligibilityLevel.Blocked, $"{name} 문제 — 배달 중지(즉시)");
        var due = last.CheckedOn.AddDays(QuarterDays);
        if (last.ValidUntil is { } v && v < due) due = v;                      // 보험 만기가 더 이르면 그날
        if (due < today) return new(kind, EligibilityLevel.Blocked, $"{name} 다시 확인 기한 지남({due:yy.MM.dd})");
        if (due <= today.AddDays(SoonDays)) return new(kind, EligibilityLevel.Soon, $"{name} {due:yy.MM.dd}까지 다시 확인");
        return new(kind, EligibilityLevel.Ok, $"{name} 확인 {last.CheckedOn:yy.MM.dd} · 다음 {due:yy.MM.dd}");
    }
}
