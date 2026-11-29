using System;
using System.Text.RegularExpressions;
using System.Web;

internal static class YouTubeAddress
{
    private const string YouTube = "https://www.youtube.com";

    internal static string FromInput(string text)
    {
        string input = (text ?? "").Trim();
        if (input.Length == 0 || input.Length > 2048) return null;
        if (Regex.IsMatch(input, @"^(?:(?:www|m)\.)?(?:youtube\.com|youtu\.be)/", RegexOptions.IgnoreCase))
            input = "https://" + input;
        if (input.IndexOf("://", StringComparison.Ordinal) < 0)
            return YouTube + "/results?search_query=" + Uri.EscapeDataString(input);

        Uri uri;
        if (!Uri.TryCreate(input, UriKind.Absolute, out uri) || !string.IsNullOrEmpty(uri.UserInfo) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            return null;

        var query = HttpUtility.ParseQueryString(uri.Query);
        string videoId = null;
        string playlist = query["list"];
        bool validPlaylist = Regex.IsMatch(playlist ?? "", @"^[A-Za-z0-9_-]{2,128}$");
        string path = uri.AbsolutePath.TrimEnd('/');
        switch (uri.Host)
        {
            case "youtu.be":
                videoId = path.TrimStart('/');
                break;
            case "youtube.com":
            case "www.youtube.com":
            case "m.youtube.com":
                if (path == "/playlist" && validPlaylist)
                    return YouTube + "/playlist?list=" + playlist;
                if (path == "/watch")
                    videoId = query["v"];
                else
                {
                    var route = Regex.Match(path, @"^/(?:shorts|live|embed)/([A-Za-z0-9_-]{11})$");
                    if (route.Success) videoId = route.Groups[1].Value;
                }
                break;
        }
        if (!Regex.IsMatch(videoId ?? "", @"^[A-Za-z0-9_-]{11}$")) return null;

        string address = YouTube + "/watch?v=" + videoId;
        if (validPlaylist) address += "&list=" + playlist;
        string timestamp = query["t"] ?? query["start"];
        if (Regex.IsMatch(timestamp ?? "", @"^[0-9hms]{1,16}$"))
            address += "&t=" + timestamp;
        return address;
    }
}
