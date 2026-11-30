namespace HabitFlow.BLL;

/// <summary>Bảng báo cáo đã định dạng sẵn chữ, độc lập với thư viện xuất tệp.</summary>
public sealed record ReportTable(string Title, string Subtitle, IReadOnlyList<string> Headers, IReadOnlyList<IReadOnlyList<string>> Rows,
    IReadOnlySet<int> NumericColumns);

/// <summary>Adapter: mỗi định dạng (Excel, PDF) bọc một thư viện ngoài sau cùng một giao diện.</summary>
public interface IReportExporter
{
    string Name { get; }
    string FileFilter { get; }
    void Export(ReportTable table, string path);
}
