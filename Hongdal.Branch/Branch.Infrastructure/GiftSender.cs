namespace Hongdal.Branch.Infrastructure;

// 선물 보내는 곳. 카카오톡 선물하기 for Biz 오픈 API(모바일 교환권 · 템플릿)는 가입 · 인증키 발급 뒤 붙인다.
//  그 전에는 「시험 발송」: 아무것도 보내지 않고 기록만 남긴다.
public sealed record GiftSendRequest(long SendId, string PhoneNumber, string? ProviderTemplateId, string Message);
public sealed record GiftSendResult(bool Ok, string? ProviderOrderId, string? Note);

public interface IGiftSender
{
    string Name { get; }
    bool IsDryRun { get; }
    Task<GiftSendResult> SendAsync(GiftSendRequest request, CancellationToken cancellationToken = default);
}

public sealed class DryRunGiftSender : IGiftSender
{
    public string Name => "시험 발송(카카오 연결 전)";
    public bool IsDryRun => true;

    public Task<GiftSendResult> SendAsync(GiftSendRequest request, CancellationToken cancellationToken = default) =>
        Task.FromResult(new GiftSendResult(true, $"dry-{request.SendId:D6}", "카카오 선물하기 연결 전 · 실제로 보내지 않음"));
}
