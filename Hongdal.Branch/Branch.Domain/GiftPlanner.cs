namespace Hongdal.Branch.Domain;

// 응원 선물 후보 만들기 — 규칙이 후보를 내고, 지사장이 승인한다. 예산을 넘으면 승인할 수 없다.
//  실적(미션 100건)에 묶은 선물은 보수로 볼 여지가 있어(세무사 확인 필요) 규칙에 넣지 않았다.
public sealed record GiftCandidateInput(int RiderId, string DisplayName, int Deliveries, bool GiftConsent, bool HasPhone, bool AlreadySent, bool? Sticker = null);

public sealed record GiftCandidate(int RiderId, string DisplayName, int Deliveries, bool Included, string? ExcludedBecause);

public sealed record GiftPlan(IReadOnlyList<GiftCandidate> Candidates, int PriceKrw, int BudgetKrw, int SpentKrw)
{
    public int Count => Candidates.Count(c => c.Included);
    public int TotalKrw => Count * PriceKrw;
    public int RemainingKrw => BudgetKrw - SpentKrw;
    public bool WithinBudget => TotalKrw <= RemainingKrw;
    public bool CanApprove => Count > 0 && WithinBudget;
}

public static class GiftPlanner
{
    public static GiftPlan Plan(IEnumerable<GiftCandidateInput> riders, int priceKrw, int budgetKrw, int spentKrw, string noDeliveries = "그날 배달 없음")
    {
        var list = riders.OrderBy(r => r.DisplayName, StringComparer.Ordinal).Select(r =>
        {
            string? why = r.Sticker == false ? "스티커 확인 없음"
                : r.Deliveries <= 0 ? noDeliveries
                : !r.GiftConsent ? "응원 선물 받기 동의 안 함"
                : !r.HasPhone ? "전화번호 없음"
                : r.AlreadySent ? "이미 보냄"
                : null;
            return new GiftCandidate(r.RiderId, r.DisplayName, r.Deliveries, why is null, why);
        }).ToList();
        return new GiftPlan(list, priceKrw, budgetKrw, spentKrw);
    }
}
