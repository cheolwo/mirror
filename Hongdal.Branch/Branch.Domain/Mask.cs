namespace Hongdal.Branch.Domain;

public static class Mask
{
    public static string Phone(string? last4) => string.IsNullOrEmpty(last4) ? "없음" : $"010-****-{last4}";
    public static string Won(int krw) => krw.ToString("N0") + "원";
    public static string Won(long krw) => krw.ToString("N0") + "원";
}
