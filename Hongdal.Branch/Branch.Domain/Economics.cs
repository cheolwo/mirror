namespace Hongdal.Branch.Domain;

// 지사 한 주의 셈: 들어오는 관리수수료 ↔ 나가는 홍달 미션 보너스(+ 응원 선물).
//  원칙(사용자 12-01 13:08): 관리수수료가 미션 보너스보다 많아야 한다. 단 등급 오르기 전에는 대표가 주마다 정한 돈(자부담 한도)까지는 더 낸다(12-01 13:44~13:51). 보너스는 기사님께 한 약속이라 주 중간에 줄이지 않고,
//  규칙을 바꿀 때 지난 주들로 미리 셈해 보고(넘으면 저장 막음), 바뀐 규칙은 다음 수요일 06:00부터.
public enum WeekHealth { Safe = 0, Caution = 1, Over = 2 }

public sealed record WeekMoney(
    DateTime WeekStartUtc, int Deliveries, int StatementKrw, int FeeKrw, int BonusKrw, int GiftKrw, int RidersOver, bool Projected, int TopUpKrw = 0)
{
    public int CostKrw => BonusKrw + GiftKrw;
    public int SelfPayKrw => Math.Max(0, CostKrw - FeeKrw);        // 대표 자부담(그 주 실제로 더 낸 돈)
    public int MarginKrw => FeeKrw - CostKrw;
    public double BonusShare => FeeKrw <= 0 ? (BonusKrw > 0 ? double.PositiveInfinity : 0) : BonusKrw / (double)FeeKrw;
    public WeekHealth Health => Economics.HealthOf(FeeKrw, BonusKrw, TopUpKrw);
}

public static class Economics
{
    public const double CautionShare = 0.8;          // 보너스가 수수료의 80%를 넘으면 「주의」

    // 넘음: 보너스 ≥ 수수료(자부담 한도 0일 때) 또는 보너스 > 수수료 + 자부담 한도. 주의: 수수료의 80%를 넘거나 자부담을 쓰는 중.
    public static WeekHealth HealthOf(int feeKrw, int bonusKrw, int topUpKrw = 0) =>
        bonusKrw > 0 && (topUpKrw <= 0 ? bonusKrw >= feeKrw : bonusKrw > feeKrw + topUpKrw) ? WeekHealth.Over
        : feeKrw > 0 && bonusKrw > feeKrw * CautionShare ? WeekHealth.Caution
        : WeekHealth.Safe;

    public static int Fee(BranchFeeRule? rule, int deliveries, int statementKrw) => rule is null ? 0 : rule.Kind switch
    {
        FeeKind.PerDelivery => deliveries * rule.PerDeliveryKrw,
        FeeKind.PercentOfStatement => (int)Math.Floor(statementKrw * rule.Percent / 100m),
        _ => 0,
    };

    public static (int Bonus, int RidersOver) Bonus(IEnumerable<int> perRiderCompleted, MissionRule mission)
    {
        int bonus = 0, over = 0;
        foreach (var n in perRiderCompleted)
        {
            var (o, b) = MissionWeek.Bonus(n, mission);
            bonus += b;
            if (o > 0) over++;
        }
        return (bonus, over);
    }

    public static WeekMoney Week(DateTime weekStartUtc, IReadOnlyCollection<(int Completed, int FeeKrw)> riders, BranchFeeRule? feeRule,
        MissionRule mission, int giftKrw, bool projected = false)
    {
        var deliveries = riders.Sum(r => r.Completed);
        var statement = riders.Sum(r => r.FeeKrw);
        var (bonus, over) = Bonus(riders.Select(r => r.Completed), mission);
        return new WeekMoney(weekStartUtc, deliveries, statement, Fee(feeRule, deliveries, statement), bonus, giftKrw, over, projected, feeRule?.OwnerTopUpKrw ?? 0);
    }

    // 진행 중인 주: 지금까지의 속도로 주 끝까지 늘려 본다(예상)
    public static IReadOnlyCollection<(int Completed, int FeeKrw)> Project(IReadOnlyCollection<(int Completed, int FeeKrw)> soFar, double elapsedHours)
    {
        if (elapsedHours <= 1) return soFar;
        var factor = 168.0 / Math.Min(168.0, elapsedHours);
        return soFar.Select(r => ((int)Math.Round(r.Completed * factor), (int)Math.Round(r.FeeKrw * factor))).ToList();
    }

    // 규칙을 바꾸기 전에: 지난 주들에 새 규칙을 대 보면 보너스가 수수료를 넘는 주가 있나
    public static (bool Allowed, List<WeekMoney> Weeks) Simulate(IEnumerable<(DateTime WeekStartUtc, IReadOnlyCollection<(int Completed, int FeeKrw)> Riders, int GiftKrw)> pastWeeks,
        BranchFeeRule? feeRule, MissionRule candidate)
    {
        var weeks = pastWeeks.Select(w => Week(w.WeekStartUtc, w.Riders, feeRule, candidate, w.GiftKrw)).ToList();
        var allowed = feeRule is not null && weeks.All(w => w.Health != WeekHealth.Over);
        return (allowed, weeks);
    }
}
