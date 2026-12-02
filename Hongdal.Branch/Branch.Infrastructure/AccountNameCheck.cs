namespace Hongdal.Branch.Infrastructure;

// 계좌 예금주 조회 — 기사님이 넣은 계좌의 예금주 이름이 본인 이름과 같은지 은행에 물어본다(사용자 12-01 21:00: 팝빌로).
// 한계: 이름만 대조 — 그 계좌를 실제로 쓰는지는 모름. 그래서 지사장 확인 단계는 그대로 둔다.
public enum AccountCheckOutcome { Found = 1, NotFound = 2, Unavailable = 3 }
public sealed record AccountCheckResult(AccountCheckOutcome Outcome, string? HolderName, string? Message);

public interface IAccountNameChecker
{
    string Mode { get; }        // "popbill" · "test" · "off"
    Task<AccountCheckResult> CheckAsync(string bankCode, string accountNumber, string expectedName, CancellationToken ct = default);
}

// 은행 기관코드(금융결제원 3자리 → 팝빌은 4자리)
public static class BankCodes
{
    public static readonly IReadOnlyDictionary<string, string> ByName = new Dictionary<string, string>
    {
        ["국민"] = "0004", ["신한"] = "0088", ["우리"] = "0020", ["하나"] = "0081", ["농협"] = "0011", ["기업"] = "0003",
        ["카카오뱅크"] = "0090", ["토스뱅크"] = "0092", ["케이뱅크"] = "0089", ["새마을금고"] = "0045", ["신협"] = "0048", ["우체국"] = "0071",
        ["SC제일"] = "0023", ["부산"] = "0032", ["iM뱅크(대구)"] = "0031", ["경남"] = "0039", ["광주"] = "0034", ["전북"] = "0037",
        ["제주"] = "0035", ["수협"] = "0007", ["산업"] = "0002", ["씨티"] = "0027", ["지역농축협"] = "0012",
    };
}

// 설정 없음 — 은행 확인 없이 「확인 대기」로만 저장(지사장이 직접 확인)
public sealed class NoAccountChecker : IAccountNameChecker
{
    public string Mode => "off";
    public Task<AccountCheckResult> CheckAsync(string bankCode, string accountNumber, string expectedName, CancellationToken ct = default) =>
        Task.FromResult(new AccountCheckResult(AccountCheckOutcome.Unavailable, null, "은행 확인 설정 전"));
}

// 개발 · 폰 시험용 — 진짜 은행에 묻지 않음. 끝이 0000이면 「없는 계좌」, 999로 시작하면 「다른 사람 계좌」, 나머지는 본인 계좌로 침.
public sealed class TestAccountChecker : IAccountNameChecker
{
    public string Mode => "test";
    public Task<AccountCheckResult> CheckAsync(string bankCode, string accountNumber, string expectedName, CancellationToken ct = default) =>
        Task.FromResult(accountNumber.EndsWith("0000") ? new AccountCheckResult(AccountCheckOutcome.NotFound, null, "시험: 없는 계좌")
            : accountNumber.StartsWith("999") ? new AccountCheckResult(AccountCheckOutcome.Found, "김다른", null)
            : new AccountCheckResult(AccountCheckOutcome.Found, expectedName, null));
}

// 팝빌 예금주조회(계좌성명조회 CheckAccountInfo) — 열쇠값은 설정(사용자 비밀값 · 환경 변수)에만, 저장소에 넣지 않음.
public sealed class PopbillAccountChecker(string linkId, string secretKey, string corpNum, bool isTest) : IAccountNameChecker
{
    private readonly Popbill.AccountCheck.AccountCheckService svc = new(linkId, secretKey) { IsTest = isTest };
    public string Mode => isTest ? "popbill-test" : "popbill";

    public async Task<AccountCheckResult> CheckAsync(string bankCode, string accountNumber, string expectedName, CancellationToken ct = default)
    {
        try
        {
            var call = Task.Run(() => svc.CheckAccountInfo(corpNum, bankCode, accountNumber), ct);
            var done = await Task.WhenAny(call, Task.Delay(TimeSpan.FromSeconds(15), ct));
            if (done != call) return new(AccountCheckOutcome.Unavailable, null, "은행 응답이 늦어요");
            var info = await call;
            return info.result?.ToString() == "100" && !string.IsNullOrWhiteSpace(info.accountName)
                ? new(AccountCheckOutcome.Found, info.accountName.Trim(), null)
                : new(AccountCheckOutcome.NotFound, null, info.resultMessage);
        }
        catch (Popbill.PopbillException e) { return new(AccountCheckOutcome.Unavailable, null, $"팝빌 {e.code}"); }
        catch (Exception e) when (e is not OperationCanceledException) { return new(AccountCheckOutcome.Unavailable, null, e.GetType().Name); }
    }
}
