using VPCP.Web.Models;
using ClosedXML.Excel;

namespace VPCP.Web.Services;

/// <summary>
/// Generates .xlsx export for thống kê sản lượng matching MAUTT.xlsx layout.
/// Header block (station, date range, filters), column headers, data rows,
/// footer totals, and dynamic gate columns.
/// </summary>
public class ThongKeExcelService
{
    private const int FixedColumnCount = 9; // STT .. M³

    public byte[] Generate(ThongKeIndexViewModel model)
    {
        using var workbook = new XLWorkbook();
        var ws = workbook.Worksheets.Add("Thống kê");

        var totalCols = FixedColumnCount + model.GateColumns.Count * 2;

        // ── Header block (rows 1-6) ──
        WriteHeaderBlock(ws, model, totalCols);

        // ── Column headers (row 7) ──
        var headerRow = 7;
        WriteColumnHeaders(ws, model, headerRow);

        // ── Data rows ──
        var dataStartRow = headerRow + 1;
        var dataEndRow = dataStartRow - 1; // will be updated
        if (model.Rows.Any())
        {
            dataEndRow = WriteDataRows(ws, model, dataStartRow);

            // ── Footer totals ──
            WriteTotalsRow(ws, model, dataEndRow + 1);
        }

        // ── Styling ──
        var lastDataRow = model.Rows.Any() ? dataEndRow + 1 : headerRow; // include totals row
        ApplyStyles(ws, headerRow, lastDataRow, totalCols);

        // Auto-fit columns
        ws.Columns(1, totalCols).AdjustToContents();
        // Ensure minimum width for narrow columns
        ws.Column(1).Width = 5; // STT

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static void WriteHeaderBlock(IXLWorksheet ws, ThongKeIndexViewModel model, int totalCols)
    {
        // Row 1: Main title
        ws.Cell(1, 1).Value = "TỔNG HỢP CHI TIẾT TRỘN CẤP PHỐI THEO TỪNG M3 BÊ TÔNG";
        ws.Range(1, 1, 1, totalCols).Merge().Style
            .Font.SetBold(true)
            .Font.SetFontSize(14)
            .Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);

        // Row 2: blank

        // Row 3: Station name
        ws.Cell(3, 1).Value = $"Trạm: {model.StationName ?? "Tất cả trạm"}";
        ws.Range(3, 1, 3, totalCols).Merge().Style
            .Font.SetBold(true)
            .Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);

        // Row 4: Date range
        ws.Cell(4, 1).Value = $"Từ ngày: {model.FromDate:dd/MM/yyyy}  —  Đến ngày: {model.ToDate:dd/MM/yyyy}";
        ws.Range(4, 1, 4, totalCols).Merge().Style
            .Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);

        // Row 5: Filters (if any)
        var filters = new List<string>();
        if (!string.IsNullOrWhiteSpace(model.FilterKhachHang))
            filters.Add($"KH: {model.FilterKhachHang}");
        if (!string.IsNullOrWhiteSpace(model.FilterBienSo))
            filters.Add($"Xe: {model.FilterBienSo}");
        if (!string.IsNullOrWhiteSpace(model.FilterMacBeTong))
            filters.Add($"Mác BT: {model.FilterMacBeTong}");
        if (!string.IsNullOrWhiteSpace(model.FilterDuAn))
            filters.Add($"Dự án: {model.FilterDuAn}");

        if (filters.Count > 0)
        {
            ws.Cell(5, 1).Value = $"Bộ lọc: {string.Join(", ", filters)}";
            ws.Range(5, 1, 5, totalCols).Merge().Style
                .Font.SetItalic(true)
                .Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
        }

        // Row 6: blank separator
    }

    private static void WriteColumnHeaders(IXLWorksheet ws, ThongKeIndexViewModel model, int row)
    {
        ws.Cell(row, 1).Value = "STT";
        ws.Cell(row, 2).Value = "Ngày";
        ws.Cell(row, 3).Value = "Giờ BĐ";
        ws.Cell(row, 4).Value = "Giờ KT";
        ws.Cell(row, 5).Value = "Khách hàng";
        ws.Cell(row, 6).Value = "Công trình";
        ws.Cell(row, 7).Value = "Biển xe";
        ws.Cell(row, 8).Value = "Cấp phối";
        ws.Cell(row, 9).Value = "M³";

        for (var i = 0; i < model.GateColumns.Count; i++)
        {
            var gate = model.GateColumns[i];
            ws.Cell(row, FixedColumnCount + 1 + i * 2).Value = gate;
            ws.Cell(row, FixedColumnCount + 2 + i * 2).Value = $"T. {gate}";
        }
    }

    private static int WriteDataRows(IXLWorksheet ws, ThongKeIndexViewModel model, int startRow)
    {
        var currentRow = startRow;
        var rowNum = 0;

        foreach (var item in model.Rows)
        {
            rowNum++;

            ws.Cell(currentRow, 1).Value = rowNum;

            // Date as proper DateTime value with format
            if (item.NGAYTRON.HasValue)
            {
                ws.Cell(currentRow, 2).Value = item.NGAYTRON.Value;
                ws.Cell(currentRow, 2).Style.DateFormat.Format = "dd/MM/yyyy";
            }

            // Times as proper DateTime values with format
            if (item.GIOBATDAU.HasValue)
            {
                ws.Cell(currentRow, 3).Value = item.GIOBATDAU.Value;
                ws.Cell(currentRow, 3).Style.DateFormat.Format = "HH:mm";
            }

            if (item.GIOXONG.HasValue)
            {
                ws.Cell(currentRow, 4).Value = item.GIOXONG.Value;
                ws.Cell(currentRow, 4).Style.DateFormat.Format = "HH:mm";
            }

            ws.Cell(currentRow, 5).Value = item.TENKHACHHANG ?? "";
            ws.Cell(currentRow, 6).Value = item.TENDUAN ?? "";
            ws.Cell(currentRow, 7).Value = item.BIENSO ?? "";
            ws.Cell(currentRow, 8).Value = item.TENMACBETONG ?? "";

            ws.Cell(currentRow, 9).Value = item.M3METRON;
            ws.Cell(currentRow, 9).Style.NumberFormat.Format = "#,##0.0";

            // Dynamic gate columns (2 per gate: SOLUONG + SOLUONGT)
            for (var i = 0; i < model.GateColumns.Count; i++)
            {
                var gate = model.GateColumns[i];
                var col1 = FixedColumnCount + 1 + i * 2;
                var col2 = FixedColumnCount + 2 + i * 2;
                if (item.GateQuantities.TryGetValue(gate, out var qty))
                {
                    ws.Cell(currentRow, col1).Value = (double)qty.SOLUONG;
                    ws.Cell(currentRow, col1).Style.NumberFormat.Format = "#,##0.0";
                    ws.Cell(currentRow, col2).Value = (double)qty.SOLUONGT;
                    ws.Cell(currentRow, col2).Style.NumberFormat.Format = "#,##0.0";
                }
            }

            currentRow++;
        }

        return currentRow - 1; // last data row
    }

    private static void WriteTotalsRow(IXLWorksheet ws, ThongKeIndexViewModel model, int row)
    {
        ws.Cell(row, 1).Value = "Tổng cộng";
        ws.Range(row, 1, row, 8).Merge().Style
            .Font.SetBold(true)
            .Alignment.SetHorizontal(XLAlignmentHorizontalValues.Right);

        ws.Cell(row, 9).Value = model.TotalM3;
        ws.Cell(row, 9).Style.NumberFormat.Format = "#,##0.0";
        ws.Cell(row, 9).Style.Font.SetBold(true);

        for (var i = 0; i < model.GateColumns.Count; i++)
        {
            var gate = model.GateColumns[i];
            var col1 = FixedColumnCount + 1 + i * 2;
            var col2 = FixedColumnCount + 2 + i * 2;
            if (model.GateTotals.TryGetValue(gate, out var total))
            {
                ws.Cell(row, col1).Value = (double)total.SOLUONG;
                ws.Cell(row, col1).Style.NumberFormat.Format = "#,##0.0";
                ws.Cell(row, col1).Style.Font.SetBold(true);
                ws.Cell(row, col2).Value = (double)total.SOLUONGT;
                ws.Cell(row, col2).Style.NumberFormat.Format = "#,##0.0";
                ws.Cell(row, col2).Style.Font.SetBold(true);
            }
        }
    }

    private static void ApplyStyles(IXLWorksheet ws, int headerRow, int lastRow, int totalCols)
    {
        // Header row style: bold, centered, light background
        var headerRange = ws.Range(headerRow, 1, headerRow, totalCols);
        headerRange.Style
            .Font.SetBold(true)
            .Fill.SetBackgroundColor(XLColor.LightGray)
            .Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center)
            .Border.SetOutsideBorder(XLBorderStyleValues.Thin)
            .Border.SetInsideBorder(XLBorderStyleValues.Thin);

        // Data + totals area borders
        if (lastRow > headerRow)
        {
            var dataRange = ws.Range(headerRow, 1, lastRow, totalCols);
            dataRange.Style
                .Border.SetOutsideBorder(XLBorderStyleValues.Thin)
                .Border.SetInsideBorder(XLBorderStyleValues.Thin);
        }

        // Right-align numeric columns (M³ and gate columns) in header too
        ws.Cell(headerRow, 9).Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Right);
        for (var i = 0; i < totalCols - FixedColumnCount; i++)
        {
            ws.Cell(headerRow, FixedColumnCount + 1 + i).Style.Alignment
                .SetHorizontal(XLAlignmentHorizontalValues.Right);
        }
    }
}
