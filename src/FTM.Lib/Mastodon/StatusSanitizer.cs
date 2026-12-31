using System.Net;
using HtmlAgilityPack;

namespace FTM.Lib.Mastodon;

public static class StatusSanitizer
{
    private const int MaxNestedHtmlNodes = 500;

    public static string? Sanitize(string? content)
    {
        if (string.IsNullOrEmpty(content))
        {
            return content;
        }

        var htmlDocument = new HtmlDocument { OptionMaxNestedChildNodes = MaxNestedHtmlNodes };
        htmlDocument.LoadHtml(content);

        return WebUtility.HtmlDecode(htmlDocument.DocumentNode.InnerText).Trim();
    }
}