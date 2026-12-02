namespace Hongdal.Branch.Domain;

// 지사 링크 검사: https만, 종류마다 그 서비스 주소만. 공개 페이지에 그대로 걸리므로 엄하게.
public static class LinkRules
{
    private static readonly Dictionary<LinkKind, string[]> Hosts = new()
    {
        [LinkKind.YouTube] = ["youtube.com", "youtu.be"],
        [LinkKind.Instagram] = ["instagram.com"],
        [LinkKind.TikTok] = ["tiktok.com"],
        [LinkKind.KakaoChat] = ["open.kakao.com"],
        [LinkKind.Discord] = ["discord.gg", "discord.com"],
    };

    public static string KindName(LinkKind kind) => kind switch
    {
        LinkKind.YouTube => "유튜브",
        LinkKind.Instagram => "인스타그램",
        LinkKind.TikTok => "틱톡",
        LinkKind.KakaoChat => "기사님 단톡",
        LinkKind.Discord => "동네 디스코드",
        _ => "링크",
    };

    public static bool IsPublic(LinkKind kind) => kind is not (LinkKind.KakaoChat or LinkKind.Discord);

    public static bool TryNormalize(LinkKind kind, string? raw, out string url, out string? error)
    {
        url = "";
        error = null;
        var text = (raw ?? "").Trim();
        if (text.Length == 0 || text.Length > 300) { error = "주소를 넣어 주세요(300자 안)."; return false; }
        if (!text.Contains("://", StringComparison.Ordinal)) text = "https://" + text;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            error = "https 주소만 넣을 수 있어요.";
            return false;
        }
        if (!string.IsNullOrEmpty(uri.UserInfo)) { error = "주소에 아이디 · 비밀번호를 넣을 수 없어요."; return false; }
        var host = uri.Host.ToLowerInvariant();
        if (Hosts.TryGetValue(kind, out var allowed) &&
            !allowed.Any(h => host == h || host.EndsWith("." + h, StringComparison.Ordinal)))
        {
            error = $"{KindName(kind)} 주소가 아니에요({string.Join(", ", allowed)}).";
            return false;
        }
        url = uri.ToString();
        return true;
    }
}
