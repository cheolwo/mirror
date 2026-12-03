namespace Hongdal.Branch.Domain;

// 월 손익(원가 관리) — 사용자 12-03 「매출이랑 매입 같은 거를 원가 관리하듯이」.
//  매출 = 배민 관리수수료. 원가 = 홍달 미션 보너스 + 응원 선물 + 고용 · 산재 사업주 부담(추정, 확인 필요).
//  고정비 = 서버 · 도메인 · 폰 요금처럼 매달(또는 매년 · 한 번) 나가는 돈. 자본금 장부의 「비용」도 그달 지출로 뺀다.
//  배달료 · 원천세는 들어왔다 그대로 나가는 「통과하는 돈」이라 남는 돈 셈에 넣지 않고 참고로만 보인다.
//  한 달 = 수요일 06:00에 시작하는 주 가운데 시작일(한국 시각)이 그달인 주들(미션 보너스가 주 단위라 주를 쪼개지 않음).
public enum CostCycle { Monthly = 1, Yearly = 2, Once = 3 }

public sealed class FixedCost
{
    public int Id { get; set; }
    public int BusinessId { get; set; } = 1;
    public int? BranchId { get; set; }               // null = 본사 공통(서버 · 도메인 등)
    public string Name { get; set; } = "";
    public int AmountKrw { get; set; }               // 실제로 낸 돈(부가세 포함)
    public CostCycle Cycle { get; set; } = CostCycle.Monthly;
    public string StartMonth { get; set; } = "";     // yyyy-MM
    public string? EndMonth { get; set; }            // 그만둔 달(그달까지 셈). 지우지 않고 끝낸다
    public string Memo { get; set; } = "";
    public DateTime CreatedAtUtc { get; set; }
}

public sealed record MonthBranchLine(int BranchId, string Branch, int Deliveries, int StatementKrw, int FeeKrw, int BonusKrw, int GiftKrw);
public sealed record MonthCostLine(string Name, CostCycle Cycle, int Krw);

public sealed record MonthMoney(string Month, bool InProgress, IReadOnlyList<MonthBranchLine> Branches, IReadOnlyList<MonthCostLine> FixedLines, int ExpenseKrw, decimal InsurancePercent)
{
    public int Deliveries => Branches.Sum(b => b.Deliveries);
    public int StatementKrw => Branches.Sum(b => b.StatementKrw);   // 배달료(통과하는 돈)
    public int FeeKrw => Branches.Sum(b => b.FeeKrw);               // 매출
    public int BonusKrw => Branches.Sum(b => b.BonusKrw);
    public int GiftKrw => Branches.Sum(b => b.GiftKrw);
    public int InsuranceKrw => MonthProfit.Insurance(StatementKrw, InsurancePercent);
    public int CostKrw => BonusKrw + GiftKrw + InsuranceKrw;        // 건수 따라 느는 원가
    public int FixedKrw => FixedLines.Sum(l => l.Krw);
    public int NetKrw => FeeKrw - CostKrw - FixedKrw - ExpenseKrw;
    public int VatOnFeeKrw => FeeKrw / 10;                           // 관리수수료에 붙어 받는 부가세 = 나중에 낼 돈(공급가 기준 가정)
    public int WithholdingKrw => MonthProfit.Withholding(StatementKrw); // 배달료에서 떼어 대신 내는 3.3%(사업자 기사님은 0 — 추정)
    public double CostShare => FeeKrw <= 0 ? 0 : (CostKrw + FixedKrw + ExpenseKrw) / (double)FeeKrw;
}

public static class MonthProfit
{
    public static string MonthOf(DateTime utc) => Kst.MonthOf(utc);

    public static bool IsMonth(string? s) => s is { Length: 7 } && DateTime.TryParseExact(s + "-01", "yyyy-MM-dd", null, System.Globalization.DateTimeStyles.None, out _);

    // 고정비 한 줄이 그달에 얼마로 잡히나: 매달 = 그대로, 매년 = ÷12(원 단위 반올림), 한 번 = 시작한 달에만
    public static int MonthlyShare(FixedCost c, string month)
    {
        if (string.CompareOrdinal(month, c.StartMonth) < 0) return 0;
        if (c.EndMonth is not null && string.CompareOrdinal(month, c.EndMonth) > 0) return 0;
        return c.Cycle switch
        {
            CostCycle.Monthly => c.AmountKrw,
            CostCycle.Yearly => (int)Math.Round(c.AmountKrw / 12m, MidpointRounding.AwayFromZero),
            CostCycle.Once => month == c.StartMonth ? c.AmountKrw : 0,
            _ => 0,
        };
    }

    public static int Insurance(int statementKrw, decimal percent) => percent <= 0 ? 0 : (int)Math.Floor(statementKrw * percent / 100m);

    // 원천세 추정: 소득세 3% + 지방소득세(그 10%), 각각 10원 단위 버림
    public static int Withholding(int statementKrw)
    {
        var income = Payroll.Floor10(statementKrw * 0.03);
        return income + Payroll.Floor10(income * 0.1);
    }

    // 지금 달부터 거꾸로 n달(오래된 달이 앞)
    public static List<string> LastMonths(string current, int n)
    {
        var first = DateTime.ParseExact(current + "-01", "yyyy-MM-dd", null);
        return Enumerable.Range(0, n).Select(k => first.AddMonths(-(n - 1 - k)).ToString("yyyy-MM")).ToList();
    }

    // 시작일(한국 시각)이 그달인 미션 주들의 시작(UTC)
    public static List<DateTime> WeekStartsIn(string month)
    {
        var firstKst = DateTime.ParseExact(month + "-01", "yyyy-MM-dd", null);
        var start = MissionWeek.StartUtc(Kst.ToUtc(firstKst.AddHours(MissionWeek.CutHour)));
        var list = new List<DateTime>();
        for (var s = start; string.CompareOrdinal(MonthOf(s), month) <= 0; s = s.AddDays(7))
            if (MonthOf(s) == month) list.Add(s);
        return list;
    }

    public static string CycleName(CostCycle c) => c switch { CostCycle.Monthly => "매달", CostCycle.Yearly => "매년", _ => "한 번" };
}
