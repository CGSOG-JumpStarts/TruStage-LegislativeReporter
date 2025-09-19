using HtmlAgilityPack;
using System.Text;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;

namespace LegislativeReporter.ContentAggregator.Utilities;

public static class ContentParser
{
    public static async Task<string> GetTextContentAsync(string url, HttpClient httpClient, bool returnRawHtml = false, CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await httpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();

            var contentType = response.Content.Headers.ContentType?.MediaType;

            // contentType as null due to some servers not sending it, e.g., certain PDF links -Hank 20250910
            if (contentType == "application/pdf" || contentType == null)
            {
                try
                {
                    using var memoryStream = new MemoryStream();
                    await response.Content.CopyToAsync(memoryStream, cancellationToken);
                    memoryStream.Position = 0; // Reset position to the beginning for reading
                    return ParsePdf(memoryStream);
                }
                catch (Exception)
                {
                    // Not 100% sure on this path, but testing....  -Hank 20250910
                    var html = await response.Content.ReadAsStringAsync(cancellationToken);
                    return returnRawHtml ? html : ParseHtml(html);
                }
                
            }
            else // Assume HTML for others
            {
                var html = await response.Content.ReadAsStringAsync(cancellationToken);
                return returnRawHtml ? html : ParseHtml(html);
            }
        }
        catch (HttpRequestException e)
        {
            // Log the exception or handle it as needed
            Console.WriteLine($"Error downloading {url}: {e.Message}");
            return string.Empty;
        }
    }

    private static string ParsePdf(Stream stream)
    {
        var content = new StringBuilder();
        using (var pdf = PdfDocument.Open(stream))
        {
            foreach (Page page in pdf.GetPages())
            {
                content.Append(page.Text);
            }
        }
        return content.ToString();
    }

    private static string ParseHtml(string html)
    {
        var doc = new HtmlDocument();
        doc.LoadHtml(html);
        return doc.DocumentNode.InnerText;
    }
}
