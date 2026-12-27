using ClosedXML.Excel;
using HabitFlow.BLL;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace HabitFlow.GUI.Export;

/// <summary>Adapter cho ClosedXML.</summary>
public sealed class ExcelReportExporter : IReportExporter
{
    public string Name => "Excel";
    public string FileFilter => "Excel (*.xlsx)|*.xlsx";

    public void Export(ReportTable table, string path)
    {
        using var book = new XLWorkbook();
        var sheet = book.Worksheets.Add("Báo cáo");
        sheet.Cell(1, 1).Value = table.Title;
        sheet.Cell(1, 1).Style.Font.SetBold().Font.SetFontSize(14);
        sheet.Cell(2, 1).Value = table.Subtitle;
        sheet.Cell(3, 1).Value = ExportedAt();
        for (var c = 0; c < table.Headers.Count; c++)
        {
            var cell = sheet.Cell(4, c + 1);
            cell.Value = table.Headers[c];
            cell.Style.Font.SetBold().Fill.SetBackgroundColor(XLColor.FromHtml("#173B57")).Font.SetFontColor(XLColor.White);
        }
        for (var r = 0; r < table.Rows.Count; r++)
            for (var c = 0; c < table.Headers.Count; c++)
            {
                var cell = sheet.Cell(r + 5, c + 1);
                var text = table.Rows[r][c];
                // Cột số ghi thành số thật để người dùng còn tính tiếp trong Excel.
                if (table.NumericColumns.Contains(c) && decimal.TryParse(text, System.Globalization.NumberStyles.Number, Domain.Text.Vietnamese, out var number))
                    cell.Value = number;
                else
                    cell.Value = text;
                if (table.NumericColumns.Contains(c))
                    cell.Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Right);
            }
        var used = sheet.Range(4, 1, 4 + table.Rows.Count, table.Headers.Count);
        used.Style.Border.SetOutsideBorder(XLBorderStyleValues.Thin).Border.SetInsideBorder(XLBorderStyleValues.Thin);
        sheet.Columns().AdjustToContents();
        book.SaveAs(path);
    }

    internal static string ExportedAt() => $"Ngày xuất: {DateTime.Now:dd/MM/yyyy HH:mm}";
}

/// <summary>Adapter cho QuestPDF.</summary>
public sealed class PdfReportExporter : IReportExporter
{
    static PdfReportExporter() => QuestPDF.Settings.License = LicenseType.Community;

    public string Name => "PDF";
    public string FileFilter => "PDF (*.pdf)|*.pdf";

    public void Export(ReportTable table, string path) => Document.Create(doc => doc.Page(page =>
    {
        page.Size(PageSizes.A4.Landscape());
        page.Margin(28);
        page.DefaultTextStyle(t => t.FontSize(10)); // Lato đóng gói sẵn trong QuestPDF, có đủ dấu tiếng Việt
        page.Header().Column(col =>
        {
            col.Item().Text(table.Title).FontSize(16).SemiBold().FontColor("#173B57");
            col.Item().Text(table.Subtitle).FontColor("#5B5F62");
            col.Item().PaddingBottom(8).Text(ExcelReportExporter.ExportedAt()).FontColor("#5B5F62");
        });
        page.Content().Table(grid =>
        {
            grid.ColumnsDefinition(c => { foreach (var _ in table.Headers) c.RelativeColumn(); });
            grid.Header(h =>
            {
                for (var c = 0; c < table.Headers.Count; c++)
                {
                    var cell = h.Cell().Background("#173B57").Padding(4);
                    (table.NumericColumns.Contains(c) ? cell.AlignRight() : cell).Text(table.Headers[c]).FontColor(Colors.White).SemiBold();
                }
            });
            foreach (var row in table.Rows)
                for (var c = 0; c < row.Count; c++)
                {
                    var cell = grid.Cell().BorderBottom(0.5f).BorderColor("#D6DEE5").Padding(4);
                    (table.NumericColumns.Contains(c) ? cell.AlignRight() : cell).Text(row[c]);
                }
        });
        page.Footer().AlignRight().Text(t => { t.Span("Trang "); t.CurrentPageNumber(); t.Span(" / "); t.TotalPages(); });
    })).GeneratePdf(path);
}
