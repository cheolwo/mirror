namespace Hongdal.Branch.Domain;

// 운영자가 정산서와 지사 보너스 명세를 대조해 입력한 원 단위 금액.
public sealed record SettlementStatementAmounts(
    int Deliveries, int DeliveryFeeKrw, int PlatformBonusKrw, int MissionBonusKrw,
    int IncomeTaxKrw, int LocalIncomeTaxKrw, int EmploymentInsuranceKrw,
    int IndustrialAccidentInsuranceKrw, int HourlyInsuranceKrw, int OtherDeductionKrw,
    int ExpectedPayKrw, string? OtherDeductionReason = null)
{
    public const int MaxReasonLength = 80;

    public void Validate()
    {
        int[] amounts = [Deliveries, DeliveryFeeKrw, PlatformBonusKrw, MissionBonusKrw, IncomeTaxKrw,
            LocalIncomeTaxKrw, EmploymentInsuranceKrw, IndustrialAccidentInsuranceKrw, HourlyInsuranceKrw,
            OtherDeductionKrw, ExpectedPayKrw];
        if (amounts.Any(value => value < 0)) throw new InvalidOperationException("건수와 금액은 0 이상으로 적어 주세요.");
        if (OtherDeductionKrw > 0 && (string.IsNullOrWhiteSpace(OtherDeductionReason) || OtherDeductionReason.Trim().Length > MaxReasonLength))
            throw new InvalidOperationException("기타 공제는 기사님에게 보여 줄 사유를 80자 이내로 적어 주세요.");

        long gross = (long)DeliveryFeeKrw + PlatformBonusKrw + MissionBonusKrw;
        long deductions = (long)IncomeTaxKrw + LocalIncomeTaxKrw + EmploymentInsuranceKrw
            + IndustrialAccidentInsuranceKrw + HourlyInsuranceKrw + OtherDeductionKrw;
        if (gross > int.MaxValue || deductions > int.MaxValue)
            throw new InvalidOperationException("지급 또는 공제 합계가 입력 범위를 벗어났어요.");
        if (gross - deductions != ExpectedPayKrw)
            throw new InvalidOperationException($"항목으로 계산한 지급액({gross - deductions:N0}원)이 대조한 지급액({ExpectedPayKrw:N0}원)과 달라요.");
    }
}

public sealed class WeeklySettlementDetail
{
    public long WeeklySettlementId { get; set; }
    public int PlatformBonusKrw { get; set; }
    public int IncomeTaxKrw { get; set; }
    public int LocalIncomeTaxKrw { get; set; }
    public int EmploymentInsuranceKrw { get; set; }
    public int IndustrialAccidentInsuranceKrw { get; set; }
    public int HourlyInsuranceKrw { get; set; }
    public int OtherDeductionKrw { get; set; }
    public string? OtherDeductionReason { get; set; }
    public int VerifiedByUserId { get; set; }
    public DateTime VerifiedAtUtc { get; set; }
}
