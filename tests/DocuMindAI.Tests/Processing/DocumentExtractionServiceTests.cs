using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using DocuMindAI.Web.Services;
using System.Text;

namespace DocuMindAI.Tests.Processing;

public class DocumentExtractionServiceTests
{
    private readonly DocumentExtractionService _service = new(TestSupport.Logger<DocumentExtractionService>());

    [Fact]
    public async Task Extracts_utf8_text_file()
    {
        var path = TempPath(".txt");
        try
        {
            await File.WriteAllTextAsync(path, "A useful paragraph with Unicode: café.");
            var result = await _service.ExtractAsync(path, ".txt");
            Assert.Equal("A useful paragraph with Unicode: café.", Assert.Single(result).Text);
        }
        finally { Delete(path); }
    }

    [Fact]
    public async Task Extracts_docx_paragraphs_and_headings()
    {
        var path = TempPath(".docx");
        try
        {
            using (var word = WordprocessingDocument.Create(path, WordprocessingDocumentType.Document))
            {
                var part = word.AddMainDocumentPart();
                part.Document = new Document(new Body(
                    new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "Heading1" }), new Run(new Text("Overview"))),
                    new Paragraph(new Run(new Text("This is the body text.")))));
                part.Document.Save();
            }
            var result = await _service.ExtractAsync(path, ".docx");
            var segment = Assert.Single(result);
            Assert.Equal("This is the body text.", segment.Text);
            Assert.Equal("Overview", segment.SectionTitle);
        }
        finally { Delete(path); }
    }

    [Fact]
    public async Task Extracts_text_from_a_valid_pdf_and_preserves_page_number()
    {
        var path = TempPath(".pdf");
        try
        {
            await File.WriteAllBytesAsync(path, CreateSimplePdf("Hello PDF"));

            var result = await _service.ExtractAsync(path, ".pdf");

            var page = Assert.Single(result);
            Assert.Contains("Hello PDF", page.Text);
            Assert.Equal(1, page.PageNumber);
        }
        finally { Delete(path); }
    }

    [Theory]
    [InlineData(".txt", "")]
    [InlineData(".docx", "not a valid zip")]
    public async Task Rejects_empty_or_invalid_files(string extension, string contents)
    {
        var path = TempPath(extension);
        try
        {
            await File.WriteAllTextAsync(path, contents);
            await Assert.ThrowsAsync<DocumentExtractionException>(() => _service.ExtractAsync(path, extension));
        }
        finally { Delete(path); }
    }

    [Fact]
    public async Task Rejects_unsupported_extension()
    {
        await Assert.ThrowsAsync<DocumentExtractionException>(() => _service.ExtractAsync("does-not-matter.bin", ".bin"));
    }

    private static string TempPath(string extension) => Path.Combine(Path.GetTempPath(), $"documind-test-{Guid.NewGuid():N}{extension}");
    private static void Delete(string path) { if (File.Exists(path)) File.Delete(path); }

    private static byte[] CreateSimplePdf(string text)
    {
        var content = $"BT /F1 18 Tf 72 720 Td ({text}) Tj ET\n";
        var objects = new[]
        {
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
            $"<< /Length {Encoding.ASCII.GetByteCount(content)} >>\nstream\n{content}endstream"
        };
        var builder = new StringBuilder("%PDF-1.4\n");
        var offsets = new List<int>();
        for (var index = 0; index < objects.Length; index++)
        {
            offsets.Add(Encoding.ASCII.GetByteCount(builder.ToString()));
            builder.Append($"{index + 1} 0 obj\n{objects[index]}\nendobj\n");
        }

        var xrefOffset = Encoding.ASCII.GetByteCount(builder.ToString());
        builder.Append($"xref\n0 {objects.Length + 1}\n0000000000 65535 f \n");
        foreach (var offset in offsets)
        {
            builder.Append($"{offset:D10} 00000 n \n");
        }
        builder.Append($"trailer\n<< /Size {objects.Length + 1} /Root 1 0 R >>\nstartxref\n{xrefOffset}\n%%EOF\n");
        return Encoding.ASCII.GetBytes(builder.ToString());
    }
}
