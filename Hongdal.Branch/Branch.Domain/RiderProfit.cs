namespace Hongdal.Branch.Domain;

// 기사님 한 분이 한 주에 지사 「수수료 셈」에 더한 것과 뺀 것 (사용자 12-01 17:18 「어느 기사가 수수료적으로 이득이고 손해인지」).
//  만든 관리비 = 건수 × (기본 관리비 + 등급 보너스) — 단 지사 전체가 세트 목표를 넘으면 넘은 만큼 모두에게 같은 비율로 깎는다(목표 초과분엔 관리비가 없음).
//  미션 보너스 = (건수 − 기준) × 건당 보너스.   지사 손익 = 만든 관리비 − 미션 보너스.
//  경영 판단용일 뿐 기사님 평가 · 제재에 쓰지 않는다(출근 · 건수 강제 없음 원칙).
public enum ProfitBand { Gain = 0, Near = 1, Loss = 2 }

public sealed record RiderProfitRow(int RiderId, string Name, int Completed, int FeeKrw, int BonusKrw)
{
    public int NetKrw => FeeKrw - BonusKrw;
    public ProfitBand Band => NetKrw > 5_000 ? ProfitBand.Gain : NetKrw >= -5_000 ? ProfitBand.Near : ProfitBand.Loss;
}

public sealed record RiderProfitWeek(DateTime WeekStartUtc, int UnitKrw, int TargetOrders, int TotalOrders, double FeeRatio, int? BreakEven, List<RiderProfitRow> Rows)
{
    public int FeeKrw => Rows.Sum(r => r.FeeKrw);
    public int BonusKrw => Rows.Sum(r => r.BonusKrw);
    public int NetKrw => FeeKrw - BonusKrw;
    public int OverTargetOrders => TargetOrders > 0 ? Math.Max(0, TotalOrders - TargetOrders) : 0;
}

public static class RiderProfit
{
    // 한 분 기준 본전 건수: 건수 × 단가 = (건수 − 기준) × 보너스 → 건수 = 기준 × 보너스 / (보너스 − 단가). 단가 ≥ 보너스면 본전이 없다(늘 이득).
    public static int? BreakEven(int unitKrw, MissionRule mission)
    {
        var b = mission.BonusPerDeliveryKrw;
        if (b <= unitKrw) return null;
        return (int)Math.Floor(mission.Threshold * (double)b / (b - unitKrw));
    }

    public static RiderProfitWeek Week(DateTime weekStartUtc, IEnumerable<(int RiderId, string Name, int Completed)> riders, int unitKrw, int targetOrders, MissionRule mission)
    {
        var list = riders.ToList();
        var total = list.Sum(r => r.Completed);
        var ratio = targetOrders > 0 && total > targetOrders ? targetOrders / (double)total : 1.0;
        var rows = list.Select(r => new RiderProfitRow(r.RiderId, r.Name, r.Completed,
                (int)Math.Round(r.Completed * unitKrw * ratio), MissionWeek.Bonus(r.Completed, mission).BonusKrw))
            .OrderByDescending(r => r.NetKrw).ToList();
        return new RiderProfitWeek(weekStartUtc, unitKrw, targetOrders, total, ratio, BreakEven(unitKrw, mission), rows);
    }
}
