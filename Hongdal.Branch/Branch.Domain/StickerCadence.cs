namespace Hongdal.Branch.Domain;

// 지사 등급이 오를수록 스티커 기사님 커피를 더 자주(사용자 12-02 10:27):
//  브론즈 = 한 달에 한 번 · 다이아 = 2주에 한 번 · 마스터 = 1주에 한 번. 실버 · 골드는 말씀이 없어 브론즈와 같게(달마다) — 바꿀 수 있음.
//  등급 이름은 배민커넥트비즈 안내로 확인 필요. 주는 홍달 미션 주(수 06:00 ~)에 맞춘다.
public enum BranchGrade { Bronze = 1, Silver = 2, Gold = 3, Diamond = 4, Master = 5 }
public enum StickerPeriod { Monthly = 1, Biweekly = 2, Weekly = 3 }

public static class StickerCadence
{
    public static string GradeName(BranchGrade g) => g switch
    {
        BranchGrade.Silver => "실버", BranchGrade.Gold => "골드", BranchGrade.Diamond => "다이아", BranchGrade.Master => "마스터", _ => "브론즈",
    };

    public static StickerPeriod PeriodOf(BranchGrade g) => g switch
    {
        BranchGrade.Master => StickerPeriod.Weekly,
        BranchGrade.Diamond => StickerPeriod.Biweekly,
        _ => StickerPeriod.Monthly,
    };

    public static string PeriodName(StickerPeriod p) => p switch { StickerPeriod.Weekly => "매주", StickerPeriod.Biweekly => "2주마다", _ => "달마다" };

    // 2주 묶음의 기준(수요일 06:00) — 이 주부터 짝수 번째 주가 묶음 시작
    private static readonly DateTime Anchor = Kst.ToUtc(new DateTime(2026, 11, 25, 6, 0, 0));

    // 그 날짜가 들어간 기간 [시작, 끝) (UTC) — 한 기간에 한 번 보냄
    public static (DateTime FromUtc, DateTime ToUtc) Window(StickerPeriod p, DateOnly date)
    {
        var noonUtc = Kst.ToUtc(date.ToDateTime(new TimeOnly(12, 0)));
        switch (p)
        {
            case StickerPeriod.Weekly:
            {
                var s = MissionWeek.StartUtc(noonUtc);
                return (s, s.AddDays(7));
            }
            case StickerPeriod.Biweekly:
            {
                var s = MissionWeek.StartUtc(noonUtc);
                var weeks = (int)Math.Floor((s - Anchor).TotalDays / 7.0);
                if (((weeks % 2) + 2) % 2 == 1) s = s.AddDays(-7);
                return (s, s.AddDays(14));
            }
            default:
            {
                var first = new DateOnly(date.Year, date.Month, 1);
                return (Kst.ToUtc(first.ToDateTime(TimeOnly.MinValue)), Kst.ToUtc(first.AddMonths(1).ToDateTime(TimeOnly.MinValue)));
            }
        }
    }

    // 달력에 「커피 보내는 날」 — 달마다 25일 · 2주 묶음의 둘째 주 금요일 · 매주 금요일
    public static bool IsSendDay(StickerPeriod p, DateOnly d)
    {
        if (p == StickerPeriod.Monthly) return d.Day == 25;
        if (d.DayOfWeek != DayOfWeek.Friday) return false;
        if (p == StickerPeriod.Weekly) return true;
        var (from, _) = Window(StickerPeriod.Biweekly, d);
        return MissionWeek.StartUtc(Kst.ToUtc(d.ToDateTime(new TimeOnly(12, 0)))) > from;   // 묶음의 둘째 주
    }
}
