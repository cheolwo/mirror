namespace Hongdal.Branch.Domain;

// 지사 자본 셈: 잔액 = 투입 − 회수 − 자부담 − 비용. 「버틸 수 있는 세트 수」 = (잔액 − 멈춤선) ÷ 세트당 완충금.
public sealed record CapitalSummary(long BalanceKrw, long DepositKrw, long WithdrawKrw, long TopUpKrw, long ExpenseKrw, long StopLineKrw, long BufferPerSetKrw)
{
    public long AboveStopKrw => BalanceKrw - StopLineKrw;
    public bool BelowStop => BalanceKrw < StopLineKrw;
    public int SetsAffordable => BufferPerSetKrw <= 0 || AboveStopKrw <= 0 ? 0 : (int)(AboveStopKrw / BufferPerSetKrw);
}

public static class Capital
{
    public static long Signed(CapitalEntry e) => e.Kind == CapitalKind.Deposit ? e.AmountKrw : -e.AmountKrw;

    public static CapitalSummary Summarize(IEnumerable<CapitalEntry> entries, long stopLineKrw, long bufferPerSetKrw)
    {
        var list = entries.ToList();
        long Sum(CapitalKind k) => list.Where(e => e.Kind == k).Sum(e => e.AmountKrw);
        return new CapitalSummary(list.Sum(Signed), Sum(CapitalKind.Deposit), Sum(CapitalKind.Withdraw), Sum(CapitalKind.TopUp), Sum(CapitalKind.Expense), stopLineKrw, bufferPerSetKrw);
    }

    public static string KindName(CapitalKind k) => k switch
    {
        CapitalKind.Deposit => "투입", CapitalKind.Withdraw => "회수", CapitalKind.TopUp => "자부담(보너스 메우기)", _ => "비용",
    };
}
