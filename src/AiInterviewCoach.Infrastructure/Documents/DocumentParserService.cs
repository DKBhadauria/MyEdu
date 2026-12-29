using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using AiInterviewCoach.Application.Common.Interfaces;
using UglyToad.PdfPig;

namespace AiInterviewCoach.Infrastructure.Documents;

public class DocumentParserService : IDocumentParserService
{
    private static readonly XNamespace W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";

    public async Task<string> ExtractTextAsync(
        Stream fileStream,
        string contentType,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(fileStream);

        var ext = Path.GetExtension(fileName).ToLowerInvariant();

        return ext switch
        {
            ".pdf" => ExtractFromPdf(fileStream),
            ".docx" => await ExtractFromDocxAsync(fileStream, cancellationToken),
            _ => throw new NotSupportedException($"Document format '{ext}' is not supported. Supported formats: .pdf, .docx")
        };
    }

    public async Task<IReadOnlyList<string>> ExtractPagesAsync(
        Stream fileStream,
        string contentType,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(fileStream);
        var ext = Path.GetExtension(fileName).ToLowerInvariant();

        if (ext == ".pdf")
        {
            try
            {
                using var document = PdfDocument.Open(fileStream);
                return document.GetPages().Select(p => (p.Text ?? string.Empty).Trim()).ToList();
            }
            catch (Exception ex) when (ex is not NotSupportedException)
            {
                throw new InvalidOperationException($"Failed to extract text from PDF file: {ex.Message}", ex);
            }
        }

        if (ext == ".docx") return [await ExtractFromDocxAsync(fileStream, cancellationToken)];
        throw new NotSupportedException($"Document format '{ext}' is not supported. Supported formats: .pdf, .docx");
    }

    private static string ExtractFromPdf(Stream stream)
    {
        try
        {
            using var document = PdfDocument.Open(stream);
            var sb = new StringBuilder();

            foreach (var page in document.GetPages())
            {
                var text = page.Text;
                if (!string.IsNullOrWhiteSpace(text))
                {
                    sb.AppendLine(text);
                }
            }

            return sb.ToString().Trim();
        }
        catch (Exception ex) when (ex is not NotSupportedException)
        {
            throw new InvalidOperationException($"Failed to extract text from PDF file: {ex.Message}", ex);
        }
    }

    private static async Task<string> ExtractFromDocxAsync(Stream stream, CancellationToken cancellationToken)
    {
        try
        {
            using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
            var documentEntry = archive.GetEntry("word/document.xml");

            if (documentEntry is null)
            {
                throw new InvalidOperationException("Invalid DOCX file structure: missing 'word/document.xml'.");
            }

            using var entryStream = documentEntry.Open();
            using var reader = new StreamReader(entryStream, Encoding.UTF8);
            var xmlContent = await reader.ReadToEndAsync(cancellationToken);

            var xDoc = XDocument.Parse(xmlContent);
            var sb = new StringBuilder();

            // Extract all paragraphs
            var paragraphs = xDoc.Descendants(W + "p");
            foreach (var p in paragraphs)
            {
                var textNodes = p.Descendants(W + "t").Select(t => t.Value);
                var paragraphText = string.Concat(textNodes).Trim();

                if (!string.IsNullOrEmpty(paragraphText))
                {
                    sb.AppendLine(paragraphText);
                }
            }

            return sb.ToString().Trim();
        }
        catch (Exception ex) when (ex is not InvalidOperationException)
        {
            throw new InvalidOperationException($"Failed to extract text from Word (.docx) file: {ex.Message}", ex);
        }
    }
}
