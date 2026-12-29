using System.Net;
using VPNPotz.Core;
namespace VPNPotz.Core.Tests;

public class IpAndRiotTests
{
    sealed class Handler(string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });
    }
    static IpInfoClient Client(string body) => new(new HttpClient(new Handler(body)));

    [Fact] public async Task Parses_ipinfo_response() =>
        Assert.Equal(FakeWorld.Exit, await Client("""{"ip":"203.0.113.5","city":"Dallas","region":"Texas","country":"US"}""").GetAsync(default));
    [Fact] public Task Missing_ip_throws() =>
        Assert.ThrowsAsync<InvalidDataException>(() => Client("""{"city":"Dallas"}""").GetAsync(default));

    const string Live = "C:/Riot Games/Riot Client/RiotClientServices.exe";
    const string Json = """{"rc_default":"D:/old/RiotClientServices.exe","rc_live":"C:/Riot Games/Riot Client/RiotClientServices.exe"}""";
    [Fact] public void Prefers_rc_live() => Assert.Equal(Live, RiotClientLocator.Find(Json, _ => true));
    [Fact] public void Falls_back_to_rc_default() => Assert.Equal("D:/old/RiotClientServices.exe", RiotClientLocator.Find(Json, p => p != Live));
    [Theory, InlineData("{"), InlineData("[]"), InlineData("""{"rc_live":5}""")]
    public void Returns_null_on_unusable_json(string json) => Assert.Null(RiotClientLocator.Find(json, _ => true));
    [Fact] public void Returns_null_when_file_missing() => Assert.Null(RiotClientLocator.Find(Json, _ => false));
}
