using System.Net;
using System.Text;
using System.Text.Json;
using Hongdal.Branch.Domain;
using Hongdal.Branch.Infrastructure;

namespace Hongdal.Branch.Tests;

public class NaverSensAlimtalkTests
{
    [Fact]
    public async Task Sends_signed_alimtalk_and_queries_delivery_by_message_id()
    {
        const string path = "/alimtalk/v2/services/ncp:kkobizmsg:kr:1234567890:hongdal/messages";
        var settings = new NaverSensAlimtalkSettings
        {
            ServiceId = "ncp:kkobizmsg:kr:1234567890:hongdal",
            AccessKey = "fake-access",
            SecretKey = "fake-secret",
            ChannelId = "@test",
            TemplateCode = "application-notice",
            RecipientPhone = "010-0000-0000",
            ApplicantsUrl = "https://hongdal.kr/applicants",
        };
        Assert.True(settings.IsReady);
        using var http = new HttpClient(new TestHandler(async (request, stop) =>
        {
            Assert.Equal("sens.apigw.ntruss.com", request.RequestUri!.Host);
            Assert.Equal("1700000000000", request.Headers.GetValues("x-ncp-apigw-timestamp").Single());
            Assert.Equal("fake-access", request.Headers.GetValues("x-ncp-iam-access-key").Single());
            var signature = request.Headers.GetValues("x-ncp-apigw-signature-v2").Single();
            if (request.Method == HttpMethod.Post)
            {
                Assert.Equal(path, request.RequestUri.PathAndQuery);
                Assert.Equal("4oeMMOSKQiSBJXFgH0C/co6At3KEaYPF6pXfTq3+QO4=", signature);
                using var json = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(stop));
                Assert.Equal(settings.ChannelId, json.RootElement.GetProperty("plusFriendId").GetString());
                Assert.Equal(settings.TemplateCode, json.RootElement.GetProperty("templateCode").GetString());
                var message = Assert.Single(json.RootElement.GetProperty("messages").EnumerateArray());
                Assert.Equal("01000000000", message.GetProperty("to").GetString());
                Assert.Equal(NaverSensRiderApplicationAlimtalk.Message, message.GetProperty("content").GetString());
                Assert.False(message.GetProperty("useSmsFailover").GetBoolean());
                Assert.Equal(settings.ApplicantsUrl, message.GetProperty("buttons")[0].GetProperty("linkMobile").GetString());
                return Reply(HttpStatusCode.Accepted, """{"statusName":"processing","messages":[{"messageId":"message-one","requestStatusCode":"A000"}]}""");
            }
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal(path + "/message-one", request.RequestUri.PathAndQuery);
            Assert.Equal("lzJx5VnBiAesei7edNR5N6mMTm4i4cCI1d0x4Pu37ao=", signature);
            return Reply(HttpStatusCode.OK, """{"requestStatusCode":"A000","messageStatusName":"success","messageStatusCode":"0000"}""");
        }));
        var sender = new NaverSensRiderApplicationAlimtalk(http, settings, new TestClock());
        var messageId = await sender.SendAsync(default);
        Assert.Equal("message-one", messageId);
        Assert.Equal(RiderApplicationAlertStatus.Delivered, await sender.CheckAsync(messageId!, default));
    }

    private static HttpResponseMessage Reply(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private sealed class TestClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.FromUnixTimeMilliseconds(1700000000000);
    }

    private sealed class TestHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken stop) => send(request, stop);
    }
}
