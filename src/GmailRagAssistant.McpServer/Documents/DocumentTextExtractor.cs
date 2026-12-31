using ClosedXML.Excel;
using DocumentFormat.OpenXml.Packaging;
using UglyToad.PdfPig;

namespace GmailRagAssistant.McpServer.Documents;

/// <summary>
/// Extracts plain text from supported document types (PDF, Excel, Word). Images are intentionally
/// not handled here — per the app's design, images are stored in Blob Storage but not indexed for RAG.
/// </summary>
public static class DocumentTextExtractor
{
    public static bool IsSupported(string fileName)
        => GetSourceType(fileName) is not "unsupported";

    public static string GetSourceType(string fileName) => Path.GetExtension(fileName).ToLowerInvariant() switch
    {
        ".pdf" => "pdf",
        ".xlsx" or ".xls" => "excel",
        ".docx" or ".doc" => "word",
        ".txt" => "url", // Playwright-fetched page text is uploaded as a synthetic .txt "file"
        _ => "unsupported"
    };

    public static string ExtractText(string fileName, Stream content) => GetSourceType(fileName) switch
    {
        "pdf" => ExtractPdfText(content),
        "excel" => ExtractExcelText(content),
        "word" => ExtractWordText(content),
        "url" => ExtractPlainText(content),
        _ => throw new NotSupportedException($"'{fileName}' is not a supported document type for RAG indexing (pdf/xlsx/docx/txt only).")
    };

    private static string ExtractPlainText(Stream content)
    {
        using var reader = new StreamReader(content, leaveOpen: true);
        return reader.ReadToEnd();
    }

    private static string ExtractPdfText(Stream content)
    {
        using var document = PdfDocument.Open(content);
        return string.Join("\n\n", document.GetPages().Select(page => page.Text));
    }

    private static string ExtractExcelText(Stream content)
    {
        using var workbook = new XLWorkbook(content);
        var sheetsText = workbook.Worksheets.Select(sheet =>
        {
            var rows = sheet.RowsUsed().Select(row =>
                string.Join(" | ", row.CellsUsed().Select(cell => cell.GetFormattedString())));
            return $"# {sheet.Name}\n" + string.Join("\n", rows);
        });
        return string.Join("\n\n", sheetsText);
    }

    private static string ExtractWordText(Stream content)
    {
        using var document = WordprocessingDocument.Open(content, isEditable: false);
        return document.MainDocumentPart?.Document?.Body?.InnerText ?? string.Empty;
    }
}
