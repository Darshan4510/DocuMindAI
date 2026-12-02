using System.Text;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using UglyToad.PdfPig;

namespace DocuMindAI.Web.Services;

public sealed class DocumentExtractionService(ILogger<DocumentExtractionService> logger)
{
    public async Task<IReadOnlyList<ExtractedSegment>> ExtractAsync(string path, string extension, CancellationToken cancellationToken = default)
    {
        try
        {
            var segments = extension.ToLowerInvariant() switch
            {
                ".pdf" => ExtractPdf(path),
                ".docx" => ExtractDocx(path),
                ".txt" => await ExtractTextAsync(path, cancellationToken),
                _ => throw new DocumentExtractionException("This document format is not supported.")
            };

            var usefulSegments = segments.Where(segment => !string.IsNullOrWhiteSpace(segment.Text)).ToList();
            if (usefulSegments.Count == 0)
            {
                throw new DocumentExtractionException("No readable text was found in this document.");
            }

            return usefulSegments;
        }
        catch (DocumentExtractionException)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Document extraction failed for {Path}.", Path.GetFileName(path));
            throw new DocumentExtractionException("DocuMind AI could not read this document. It may be corrupted, password-protected, or image-only.", exception);
        }
    }

    private static IReadOnlyList<ExtractedSegment> ExtractPdf(string path)
    {
        using var pdf = PdfDocument.Open(path);
        return pdf.GetPages()
            .Select(page => new ExtractedSegment(page.Text, page.Number, null))
            .ToList();
    }

    private static IReadOnlyList<ExtractedSegment> ExtractDocx(string path)
    {
        using var document = WordprocessingDocument.Open(path, false);
        var body = document.MainDocumentPart?.Document?.Body
            ?? throw new DocumentExtractionException("The Word document does not contain a readable body.");
        var result = new List<ExtractedSegment>();
        string? currentHeading = null;

        foreach (var child in body.ChildElements)
        {
            if (child is Paragraph paragraph)
            {
                var text = paragraph.InnerText.Trim();
                if (string.IsNullOrWhiteSpace(text)) continue;
                var style = paragraph.ParagraphProperties?.ParagraphStyleId?.Val?.Value;
                if (!string.IsNullOrWhiteSpace(style) && style.StartsWith("Heading", StringComparison.OrdinalIgnoreCase))
                {
                    currentHeading = text;
                    continue;
                }

                result.Add(new ExtractedSegment(text, null, currentHeading));
            }
            else if (child is Table table)
            {
                var rows = table.Elements<TableRow>()
                    .Select(row => string.Join(" | ", row.Elements<TableCell>().Select(cell => cell.InnerText.Trim()).Where(cell => cell.Length > 0)))
                    .Where(row => row.Length > 0);
                var tableText = string.Join(Environment.NewLine, rows);
                if (!string.IsNullOrWhiteSpace(tableText))
                {
                    result.Add(new ExtractedSegment(tableText, null, currentHeading));
                }
            }
        }

        return result;
    }

    private static async Task<IReadOnlyList<ExtractedSegment>> ExtractTextAsync(string path, CancellationToken cancellationToken)
    {
        string text;
        try
        {
            await using var stream = File.OpenRead(path);
            using var reader = new StreamReader(stream, new UTF8Encoding(false, true), detectEncodingFromByteOrderMarks: true);
            text = await reader.ReadToEndAsync(cancellationToken);
        }
        catch (DecoderFallbackException)
        {
            await using var stream = File.OpenRead(path);
            using var reader = new StreamReader(stream, Encoding.Latin1, detectEncodingFromByteOrderMarks: true);
            text = await reader.ReadToEndAsync(cancellationToken);
        }

        return [new ExtractedSegment(text, null, null)];
    }
}

public sealed record ExtractedSegment(string Text, int? PageNumber, string? SectionTitle);

public sealed class DocumentExtractionException(string message, Exception? innerException = null) : Exception(message, innerException);
