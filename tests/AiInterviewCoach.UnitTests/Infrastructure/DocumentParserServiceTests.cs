using System.IO.Compression;
using System.Text;
using AiInterviewCoach.Infrastructure.Documents;
using Xunit;

namespace AiInterviewCoach.UnitTests.Infrastructure;

public class DocumentParserServiceTests
{
    private readonly DocumentParserService _parser = new();

    [Theory]
    [InlineData(".exe")]
    [InlineData(".txt")]
    [InlineData(".png")]
    [InlineData(".json")]
    public async Task ExtractTextAsync_WithUnsupportedExtension_ThrowsNotSupportedException(string extension)
    {
        using var stream = new MemoryStream(new byte[] { 1, 2, 3 });

        await Assert.ThrowsAsync<NotSupportedException>(() =>
            _parser.ExtractTextAsync(stream, "application/octet-stream", $"test{extension}"));
    }

    [Fact]
    public async Task ExtractTextAsync_WithValidDocxStream_ExtractsParagraphsSuccessfully()
    {
        // Arrange: Create a minimal valid docx in-memory
        using var memoryStream = new MemoryStream();
        using (var archive = new ZipArchive(memoryStream, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = archive.CreateEntry("word/document.xml");
            using var entryStream = entry.Open();
            using var writer = new StreamWriter(entryStream, Encoding.UTF8);

            var docXml = """
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">
                <w:body>
                    <w:p>
                        <w:r><w:t>John Doe</w:t></w:r>
                    </w:p>
                    <w:p>
                        <w:r><w:t>Email: john.doe@example.com</w:t></w:r>
                    </w:p>
                    <w:p>
                        <w:r><w:t>Skills: C#, .NET, Azure, Kubernetes</w:t></w:r>
                    </w:p>
                </w:body>
            </w:document>
            """;

            await writer.WriteAsync(docXml);
        }

        memoryStream.Position = 0;

        // Act
        var text = await _parser.ExtractTextAsync(memoryStream, "application/vnd.openxmlformats-officedocument.wordprocessingml.document", "resume.docx");

        // Assert
        Assert.NotNull(text);
        Assert.Contains("John Doe", text);
        Assert.Contains("john.doe@example.com", text);
        Assert.Contains("C#, .NET, Azure, Kubernetes", text);
    }


    [Fact]
    public async Task ExtractPagesAsync_Pdf_ReturnsOneEntryPerPage()
    {
        var builder = new UglyToad.PdfPig.Writer.PdfDocumentBuilder();
        var font = builder.AddStandard14Font(UglyToad.PdfPig.Fonts.Standard14Fonts.Standard14Font.Helvetica);
        builder.AddPage(UglyToad.PdfPig.Content.PageSize.A4).AddText("Page one about retries", 12, new UglyToad.PdfPig.Core.PdfPoint(25, 700), font);
        builder.AddPage(UglyToad.PdfPig.Content.PageSize.A4).AddText("Page two about breakers", 12, new UglyToad.PdfPig.Core.PdfPoint(25, 700), font);
        using var stream = new MemoryStream(builder.Build());

        var pages = await _parser.ExtractPagesAsync(stream, "application/pdf", "guide.pdf");

        Assert.Equal(2, pages.Count);
        Assert.Contains("retries", pages[0]);
        Assert.Contains("breakers", pages[1]);
    }

    [Fact]
    public async Task ExtractPagesAsync_UnsupportedAndCorruptFiles_Throw()
    {
        using var s = new MemoryStream(new byte[] { 1, 2, 3 });
        await Assert.ThrowsAsync<NotSupportedException>(() => _parser.ExtractPagesAsync(s, "x", "a.exe"));
        using var corrupt = new MemoryStream(new byte[] { 1, 2, 3 });
        await Assert.ThrowsAsync<InvalidOperationException>(() => _parser.ExtractPagesAsync(corrupt, "application/pdf", "a.pdf"));
    }
    [Fact]
    public async Task ExtractTextAsync_WithCorruptDocx_ThrowsInvalidOperationException()
    {
        using var corruptStream = new MemoryStream(Encoding.UTF8.GetBytes("This is not a zip or docx"));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _parser.ExtractTextAsync(corruptStream, "application/vnd.openxmlformats-officedocument.wordprocessingml.document", "corrupt.docx"));
    }
}
