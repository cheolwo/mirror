using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using Hongdal.Branch.Domain;

namespace Hongdal.Branch.Infrastructure;

public sealed class NaverSensAlimtalkSettings
{
    public string ServiceId { get; init; } = "";
    public string AccessKey { get; init; } = "";
    public string SecretKey { get; init; } = "";
    public string ChannelId { get; init; } = "";
    public string TemplateCode { get; init; } = "";
    public string RecipientPhone { get; init; } = "";
    public string ApplicantsUrl { get; init; } = "";

    public bool IsReady =>
        ServiceId.StartsWith("ncp:kkobizmsg:", StringComparison.Ordinal)
        && ServiceId.All(c => char.IsAsciiLetterOrDigit(c) || c is ':' or '-' or '_' or '.')
        && !string.IsNullOrWhiteSpace(AccessKey)
        && !string.IsNullOrWhiteSpace(SecretKey)
        && ChannelId.StartsWith('@') && ChannelId.Length > 1
        && !string.IsNullOrWhiteSpace(TemplateCode)
        && RiderApplyService.MobileNumber(RecipientPhone) is not null
        && Uri.TryCreate(ApplicantsUrl, UriKind.Absolute, out var url)
        && url.Scheme == Uri.UriSchemeHttps && url.AbsolutePath == "/applicants"
        && url.UserInfo.Length == 0 && url.Query.Length == 0 && url.Fragment.Length == 0;
}

public sealed class NaverSensRiderApplicationAlimtalk(HttpClient http, NaverSensAlimtalkSettings settings, TimeProvider clock)
    : IRiderApplicationAlimtalk
{
    public const string Message = "홍달 기사님 신청이 접수됐습니다.\n신청 관리에서 내용을 확인해 주세요.";
    private const string Endpoint = "https://sens.apigw.ntruss.com";
    private string MessagesPath => $"/alimtalk/v2/services/{settings.ServiceId}/messages";

    public async Task<string?> SendAsync(CancellationToken stop)
    {
        using var request = SignedRequest(HttpMethod.Post, MessagesPath);
        request.Content = JsonContent.Create(new
        {
            plusFriendId = settings.ChannelId,
            templateCode = settings.TemplateCode,
            messages = new[]
            {
                new
                {
                    countryCode = "82",
                    to = RiderApplyService.MobileNumber(settings.RecipientPhone),
                    content = Message,
                    useSmsFailover = false,
                    buttons = new[] { new { type = "WL", name = "신청 관리", linkMobile = settings.ApplicantsUrl, linkPc = settings.ApplicantsUrl } },
                }
            }
        });
        using var response = await http.SendAsync(request, stop);
        if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.NotFound)
            return null;
        if (response.StatusCode != HttpStatusCode.Accepted)
            throw new HttpRequestException("SENS 요청 결과를 확인할 수 없습니다.", null, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<SendResult>(cancellationToken: stop);
        var message = result?.Messages?.SingleOrDefault();
        if (result?.StatusName == "fail" || message is { RequestStatusCode: { } code } && code != "A000")
            return null;
        if (message?.RequestStatusCode == "A000" && !string.IsNullOrWhiteSpace(message.MessageId))
            return message.MessageId;
        throw new InvalidDataException("SENS 수신 건의 ID를 확인할 수 없습니다.");
    }

    public async Task<RiderApplicationAlertStatus> CheckAsync(string messageId, CancellationToken stop)
    {
        using var request = SignedRequest(HttpMethod.Get, $"{MessagesPath}/{Uri.EscapeDataString(messageId)}");
        using var response = await http.SendAsync(request, stop);
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<DeliveryResult>(cancellationToken: stop);
        return result switch
        {
            { RequestStatusCode: "A000", MessageStatusName: "success", MessageStatusCode: "0000" } => RiderApplicationAlertStatus.Delivered,
            { MessageStatusCode: "3005" } => RiderApplicationAlertStatus.Unconfirmed,
            { MessageStatusName: "fail" } or { RequestStatusName: "fail" } => RiderApplicationAlertStatus.Failed,
            _ => RiderApplicationAlertStatus.Checking,
        };
    }

    private HttpRequestMessage SignedRequest(HttpMethod method, string path)
    {
        var request = new HttpRequestMessage(method, Endpoint + path);
        var timestamp = clock.GetUtcNow().ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture);
        var bytes = Encoding.UTF8.GetBytes($"{method.Method} {request.RequestUri!.PathAndQuery}\n{timestamp}\n{settings.AccessKey}");
        var signature = HMACSHA256.HashData(Encoding.UTF8.GetBytes(settings.SecretKey), bytes);
        request.Headers.Add("x-ncp-apigw-timestamp", timestamp);
        request.Headers.Add("x-ncp-iam-access-key", settings.AccessKey);
        request.Headers.Add("x-ncp-apigw-signature-v2", Convert.ToBase64String(signature));
        return request;
    }

    private sealed record SendResult(string? StatusName, SendMessage[]? Messages);
    private sealed record SendMessage(string? MessageId, string? RequestStatusCode);
    private sealed record DeliveryResult(string? RequestStatusCode, string? RequestStatusName, string? MessageStatusCode, string? MessageStatusName);
}
