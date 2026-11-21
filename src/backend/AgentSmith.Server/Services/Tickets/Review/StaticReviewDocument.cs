using System.Text.RegularExpressions;

namespace AgentSmith.Server.Services.Tickets.Review;

internal static partial class StaticReviewDocument
{
    internal static string Compose(string html, string css, string cssPath)
    {
        var cssName = Path.GetFileName(cssPath);
        var withoutLinkedCss = StylesheetLink().Replace(html, match =>
            match.Value.Contains(cssName, StringComparison.OrdinalIgnoreCase) ? string.Empty : match.Value);
        var head = "<meta http-equiv=\"Content-Security-Policy\" content=\"default-src 'none'; style-src 'unsafe-inline'; img-src data:;\">"
            + "<style>" + css + "</style>";
        var end = withoutLinkedCss.IndexOf("</head>", StringComparison.OrdinalIgnoreCase);
        return end >= 0
            ? withoutLinkedCss.Insert(end, head)
            : head + withoutLinkedCss;
    }

    [GeneratedRegex("<link\\b[^>]*rel=[\\\"']?stylesheet[\\\"']?[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex StylesheetLink();
}
