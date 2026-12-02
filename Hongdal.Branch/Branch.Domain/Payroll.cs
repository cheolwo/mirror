using System.Security.Cryptography;

namespace Hongdal.Branch.Domain;

// 지급 셈 — 원천세: 소득세 = (배달료 + 보너스) × 3%, 10원 미만 버림 · 지방소득세 = 소득세 × 10%, 10원 미만 버림(운영 가이드 · 소액부징수 10원 단위). 사업자(세금계산서)는 0.
public static class Payroll
{
    public static int Floor10(double v) => (int)(Math.Floor(v / 10) * 10);

    public static (int IncomeTax, int LocalTax) Withholding(int baseKrw, IncomeType type)
    {
        if (type != IncomeType.Withholding33 || baseKrw <= 0) return (0, 0);
        var income = Floor10(baseKrw * 0.03);
        return (income, Floor10(income * 0.1));
    }

    public static WeeklySettlement Line(int branchId, Rider rider, DateTime weekStartUtc, int deliveries, int feeKrw, int bonusKrw, int insuranceKrw = 0)
    {
        var (it, lt) = Withholding(feeKrw + bonusKrw, rider.IncomeType);
        return new WeeklySettlement { BranchId = branchId, RiderId = rider.Id, WeekStartUtc = weekStartUtc, Deliveries = deliveries, DeliveryFeeKrw = feeKrw,
            MissionBonusKrw = bonusKrw, InsuranceKrw = insuranceKrw, WithholdingKrw = it + lt, PayKrw = feeKrw + bonusKrw - insuranceKrw - it - lt };
    }
}

// 로그인 코드 — 지사장이 발급해 기사님께 한 번 알려 줌. 헷갈리는 글자(0/O, 1/I/L) 뺌. 해시만 저장.
public static class LoginCode
{
    private const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
    private const int Iterations = 100_000;

    public static string New(int length = 8) => new(Enumerable.Range(0, length).Select(_ => Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)]).ToArray());

    public static string Normalize(string? code) => (code ?? "").Trim().ToUpperInvariant().Replace("-", "").Replace(" ", "");

    public static string Hash(string code)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(Normalize(code), salt, Iterations, HashAlgorithmName.SHA256, 32);
        return $"pbkdf2${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    public static bool Verify(string? code, string? stored)
    {
        if (string.IsNullOrEmpty(stored) || string.IsNullOrEmpty(code)) return false;
        var parts = stored.Split('$');
        if (parts.Length != 4 || parts[0] != "pbkdf2" || !int.TryParse(parts[1], out var iter)) return false;
        var salt = Convert.FromBase64String(parts[2]);
        var expected = Convert.FromBase64String(parts[3]);
        var actual = Rfc2898DeriveBytes.Pbkdf2(Normalize(code), salt, iter, HashAlgorithmName.SHA256, expected.Length);
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }
}
