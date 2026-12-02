namespace Hongdal.Branch.Domain;

// 한국 시각(+09:00, 서머타임 없음). DB에는 UTC로 둔다.
public static class Kst
{
    public static readonly TimeSpan Offset = TimeSpan.FromHours(9);
    public static DateTime ToKst(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Utc) + Offset;
    public static DateTime ToUtc(DateTime kst) => DateTime.SpecifyKind(kst - Offset, DateTimeKind.Utc);
    public static DateTime NowKst(TimeProvider clock) => clock.GetUtcNow().UtcDateTime + Offset;
    public static string MonthOf(DateTime utc) => ToKst(utc).ToString("yyyy-MM");
}

// 홍달 미션 한 주 = 수요일 06:00 ~ 다음 수요일 06:00 (사용자 12-01 12:27 「수요일 아침 6시까지 계산」).
//  화요일 밤 ~ 수요일 새벽 배달은 지난 주. 날짜가 아니라 완료 시각으로 가른다.
public static class MissionWeek
{
    public const int CutHour = 6;

    public static DateTime StartUtc(DateTime utc)
    {
        var kst = Kst.ToKst(utc);
        var shifted = kst.AddHours(-CutHour);                               // 06:00을 0시로 옮겨 놓고
        var daysSinceWed = ((int)shifted.DayOfWeek - (int)DayOfWeek.Wednesday + 7) % 7;
        var startKst = shifted.Date.AddDays(-daysSinceWed).AddHours(CutHour);
        return Kst.ToUtc(startKst);
    }

    public static DateTime EndUtc(DateTime utc) => StartUtc(utc).AddDays(7);

    // 화면 표시: 「10.21(수) ~ 10.27(화)」 — 셈은 06:00 경계
    public static string Label(DateTime utc)
    {
        var start = Kst.ToKst(StartUtc(utc));
        var lastDay = start.AddDays(6);
        return $"{start:MM.dd}(수) ~ {lastDay:MM.dd}(화)";
    }

    public static (int Over, int BonusKrw) Bonus(int completed, MissionRule rule)
    {
        var counted = rule.CapCompleted > 0 ? Math.Min(completed, rule.CapCompleted) : completed;
        var over = Math.Max(0, counted - rule.Threshold);
        return (over, over * rule.BonusPerDeliveryKrw);
    }

    // 지사 옮기기: 화요일이 지나기 전 신청 → 다음 수요일 06:00. 화요일이 지난 뒤(수 0시~) 신청 → 그다음 주 수요일 06:00.
    public static DateTime TransferEffectiveUtc(DateTime requestedUtc)
    {
        var kst = Kst.ToKst(requestedUtc);
        var daysToWed = ((int)DayOfWeek.Wednesday - (int)kst.DayOfWeek + 7) % 7;
        if (daysToWed == 0) daysToWed = 7;                                   // 수요일 0시 이후 신청은 다음 주로
        return Kst.ToUtc(kst.Date.AddDays(daysToWed).AddHours(CutHour));
    }
}
