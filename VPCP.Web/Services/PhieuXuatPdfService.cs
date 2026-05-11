using VPCP.Web.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace VPCP.Web.Services;

/// <summary>
/// Generates PDF documents for phiếu xuất (delivery tickets).
/// Two layouts: MAUTONG (summary) and MAUTP (detail per batch).
/// </summary>
public class PhieuXuatPdfService
{
    private const string FontFamily = "Times New Roman";
    private const float DefaultFontSize = 10;
    private const float HeaderFontSize = 14;
    private const float TitleFontSize = 16;

    /// <summary>
    /// MAUTONG layout — summary ticket with aggregated gate totals.
    /// </summary>
    public byte[] GenerateSummaryPdf(PhieuXuatDetailsViewModel vm, string stationName)
    {
        var document = Document.Create(doc =>
        {
            doc.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(1.5f, Unit.Centimetre);
                page.DefaultTextStyle(x => x.FontFamily(FontFamily).FontSize(DefaultFontSize));

                page.Content().Column(col =>
                {
                    col.Spacing(4);

                    // Station header + line
                    ComposeStationHeader(col, stationName);

                    // Date right-aligned
                    col.Item().AlignRight().Text(text =>
                    {
                        text.Span("Ngày: ").Bold();
                        text.Span(vm.NGAYTRON?.ToString("dd/MM/yyyy") ?? "");
                    });

                    // Title
                    col.Item().AlignCenter().Text("PHIẾU GIAO NHẬN BÊ TÔNG")
                        .FontSize(TitleFontSize).Bold();

                    col.Item().Height(6);

                    // 2-column info table
                    ComposeSummaryInfoTable(col, vm);

                    col.Item().Height(4);

                    // Concrete specs row
                    ComposeConcreteSpecs(col, vm);

                    col.Item().Height(6);

                    // Section: material totals
                    col.Item().Text("THÔNG TIN THÀNH PHẦN CHI TIẾT").Bold().FontSize(11);
                    col.Item().Height(2);

                    ComposeMaterialTotalsTable(col, vm);

                    col.Item().Height(4);

                    // Total m³
                    var totalM3 = vm.Batches?.Sum(b => b.M3METRON ?? 0) ?? 0;
                    col.Item().Text(text =>
                    {
                        text.Span("Tổng m³: ").Bold();
                        text.Span(totalM3.ToString("N2"));
                    });

                    // Timestamps
                    ComposeTimestamps(col, vm);

                    col.Item().Height(20);

                    // Signature line
                    ComposeSignatureLine(col);
                });
            });
        });

        return document.GeneratePdf();
    }

    /// <summary>
    /// MAUTP layout — detail ticket with per-batch breakdown.
    /// </summary>
    public byte[] GenerateDetailPdf(PhieuXuatDetailsViewModel vm, string stationName)
    {
        var document = Document.Create(doc =>
        {
            doc.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(1.5f, Unit.Centimetre);
                page.DefaultTextStyle(x => x.FontFamily(FontFamily).FontSize(DefaultFontSize));

                page.Content().Column(col =>
                {
                    col.Spacing(4);

                    // Station header + line
                    ComposeStationHeader(col, stationName);

                    // Title + date + mã phiếu
                    col.Item().AlignCenter().Text("PHIẾU GIAO NHẬN BÊ TÔNG - CHI TIẾT")
                        .FontSize(TitleFontSize).Bold();

                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Text(text =>
                        {
                            text.Span("Ngày: ").Bold();
                            text.Span(vm.NGAYTRON?.ToString("dd/MM/yyyy") ?? "");
                        });
                        row.RelativeItem().AlignRight().Text(text =>
                        {
                            text.Span("Mã phiếu: ").Bold();
                            text.Span(vm.MALSTRON.ToString());
                        });
                    });

                    col.Item().Height(4);

                    // 2-column order info (same as summary)
                    ComposeSummaryInfoTable(col, vm);

                    col.Item().Height(6);

                    // Section header
                    col.Item().Text("THÔNG TIN THÀNH PHẦN CHI TIẾT").Bold().FontSize(11);
                    col.Item().Height(2);

                    // Batch detail table
                    ComposeBatchDetailTable(col, vm);

                    col.Item().Height(4);

                    // Timestamps
                    ComposeTimestamps(col, vm);

                    col.Item().Height(20);

                    // Signature line
                    ComposeSignatureLine(col);
                });
            });
        });

        return document.GeneratePdf();
    }

    /// <summary>
    /// MAUTPTD layout — detail ticket showing only SOLUONG (TĐ) per gate per batch.
    /// </summary>
    public byte[] GenerateDetailTDPdf(PhieuXuatDetailsViewModel vm, string stationName)
    {
        var document = Document.Create(doc =>
        {
            doc.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(1.5f, Unit.Centimetre);
                page.DefaultTextStyle(x => x.FontFamily(FontFamily).FontSize(DefaultFontSize));

                page.Content().Column(col =>
                {
                    col.Spacing(4);

                    ComposeStationHeader(col, stationName);

                    col.Item().AlignCenter().Text("PHIẾU GIAO NHẬN BÊ TÔNG - CHI TIẾT TĐ")
                        .FontSize(TitleFontSize).Bold();

                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Text(text =>
                        {
                            text.Span("Ngày: ").Bold();
                            text.Span(vm.NGAYTRON?.ToString("dd/MM/yyyy") ?? "");
                        });
                        row.RelativeItem().AlignRight().Text(text =>
                        {
                            text.Span("Mã phiếu: ").Bold();
                            text.Span(vm.MALSTRON.ToString());
                        });
                    });

                    col.Item().Height(4);

                    ComposeSummaryInfoTable(col, vm);

                    col.Item().Height(6);

                    col.Item().Text("THÔNG TIN THÀNH PHẦN CHI TIẾT TĐ").Bold().FontSize(11);
                    col.Item().Height(2);

                    // Same batch table as GenerateDetailPdf — only SOLUONG (TĐ)
                    ComposeBatchDetailTable(col, vm);

                    col.Item().Height(4);

                    ComposeTimestamps(col, vm);

                    col.Item().Height(20);

                    ComposeSignatureLine(col);
                });
            });
        });

        return document.GeneratePdf();
    }

    /// <summary>
    /// MAUTPTD_CP layout — detail ticket with cấp phối chuẩn row, SOLUONG rows, then SOLUONGCP rows.
    /// </summary>
    public byte[] GenerateDetailCPPdf(PhieuXuatDetailsViewModel vm, string stationName)
    {
        var document = Document.Create(doc =>
        {
            doc.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(1.5f, Unit.Centimetre);
                page.DefaultTextStyle(x => x.FontFamily(FontFamily).FontSize(DefaultFontSize));

                page.Content().Column(col =>
                {
                    col.Spacing(4);

                    ComposeStationHeader(col, stationName);

                    col.Item().AlignCenter().Text("PHIẾU GIAO NHẬN BÊ TÔNG - CHI TIẾT CẤP PHỐI")
                        .FontSize(TitleFontSize).Bold();

                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Text(text =>
                        {
                            text.Span("Ngày: ").Bold();
                            text.Span(vm.NGAYTRON?.ToString("dd/MM/yyyy") ?? "");
                        });
                        row.RelativeItem().AlignRight().Text(text =>
                        {
                            text.Span("Mã phiếu: ").Bold();
                            text.Span(vm.MALSTRON.ToString());
                        });
                    });

                    col.Item().Height(4);

                    ComposeSummaryInfoTable(col, vm);

                    col.Item().Height(6);

                    col.Item().Text("THÔNG TIN THÀNH PHẦN CHI TIẾT CẤP PHỐI").Bold().FontSize(11);
                    col.Item().Height(2);

                    ComposeBatchDetailCPTable(col, vm);

                    col.Item().Height(4);

                    ComposeTimestamps(col, vm);

                    col.Item().Height(20);

                    ComposeSignatureLine(col);
                });
            });
        });

        return document.GeneratePdf();
    }

    // ── Shared Components ──────────────────────────────────────────

    private static void ComposeStationHeader(ColumnDescriptor col, string stationName)
    {
        col.Item().AlignCenter().Text(Safe(stationName))
            .FontSize(HeaderFontSize).Bold();
        col.Item().LineHorizontal(1).LineColor(Colors.Black);
    }

    private static void ComposeSummaryInfoTable(ColumnDescriptor col, PhieuXuatDetailsViewModel vm)
    {
        col.Item().Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn();
                columns.RelativeColumn();
            });

            InfoRow(table, "Khách hàng", Safe(vm.TENKHACHHANG), "Mác BT", Safe(vm.TENMACBETONG));
            InfoRow(table, "Dự án", Safe(vm.TENDUAN), "ĐH m³", FormatFloat(vm.METKHOIDATHANG));
            InfoRow(table, "Địa điểm", Safe(vm.DIADIEMXD),
                "Mã phiếu / Số phiếu", $"{vm.MALSTRON} / {vm.SOPHIEU?.ToString() ?? ""}");
            InfoRow(table, "Biển số", Safe(vm.BIENSO),
                "Thể tích / Tích lũy", $"{FormatFloat(vm.METKHOIDATHANG)} / {FormatFloat(vm.METKHOITICHLUY)}");
        });
    }

    private static void InfoRow(TableDescriptor table, string label1, string value1, string label2, string value2)
    {
        table.Cell().Padding(2).Text(text =>
        {
            text.Span($"{label1}: ").Bold();
            text.Span(value1);
        });
        table.Cell().Padding(2).Text(text =>
        {
            text.Span($"{label2}: ").Bold();
            text.Span(value2);
        });
    }

    private static void ComposeConcreteSpecs(ColumnDescriptor col, PhieuXuatDetailsViewModel vm)
    {
        // Calculate phụ gia sum from gates containing PG or PHỤ GIA
        var phuGiaSum = vm.GateTotals?
            .Where(g => (g.TENCUAVL ?? "").Contains("PG", StringComparison.OrdinalIgnoreCase)
                     || (g.TENCUAVL ?? "").Contains("PHỤ GIA", StringComparison.OrdinalIgnoreCase))
            .Sum(g => g.SOLUONGTHUCTE ?? 0) ?? 0;

        col.Item().Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn();
                columns.RelativeColumn();
                columns.RelativeColumn();
                columns.RelativeColumn();
            });

            table.Cell().Element(SpecCellStyle).Text(text =>
            {
                text.Span("Cường độ: ").Bold();
                text.Span(vm.CUONGDO?.ToString() ?? "");
            });
            table.Cell().Element(SpecCellStyle).Text(text =>
            {
                text.Span("Cốt liệu max: ").Bold();
                text.Span(vm.COTLIEUMAX?.ToString() ?? "");
            });
            table.Cell().Element(SpecCellStyle).Text(text =>
            {
                text.Span("Độ sụt: ").Bold();
                text.Span(Safe(vm.DOSUT));
            });
            table.Cell().Element(SpecCellStyle).Text(text =>
            {
                text.Span("Phụ gia: ").Bold();
                text.Span(phuGiaSum > 0 ? phuGiaSum.ToString("N2") : "");
            });
        });

        static IContainer SpecCellStyle(IContainer container)
            => container.Border(0.5f).BorderColor(Colors.Grey.Medium).Padding(3);
    }

    private static void ComposeMaterialTotalsTable(ColumnDescriptor col, PhieuXuatDetailsViewModel vm)
    {
        var gates = vm.GateTotals ?? new List<GateTotalViewModel>();
        if (gates.Count == 0) return;

        col.Item().Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                foreach (var _ in gates)
                    columns.RelativeColumn();
            });

            // Header row: gate names
            foreach (var gate in gates)
            {
                table.Cell().Element(HeaderCellStyle)
                    .Text(Safe(gate.TENCUAVL)).FontSize(8).Bold();
            }

            // Value row: actual quantities
            foreach (var gate in gates)
            {
                table.Cell().Element(DataCellStyle)
                    .Text(FormatFloat(gate.SOLUONGTHUCTE)).FontSize(9);
            }
        });

        static IContainer HeaderCellStyle(IContainer container)
            => container.Background(Colors.Grey.Lighten3).Border(0.5f)
                .BorderColor(Colors.Grey.Medium).Padding(3).AlignCenter();

        static IContainer DataCellStyle(IContainer container)
            => container.Border(0.5f).BorderColor(Colors.Grey.Medium)
                .Padding(3).AlignCenter();
    }

    private static void ComposeBatchDetailTable(ColumnDescriptor col, PhieuXuatDetailsViewModel vm)
    {
        var gates = vm.GateTotals ?? new List<GateTotalViewModel>();
        var batches = vm.Batches ?? new List<BatchDetailViewModel>();

        col.Item().Table(table =>
        {
            // Columns: STT | m³ | [dynamic gate columns]
            table.ColumnsDefinition(columns =>
            {
                columns.ConstantColumn(40);  // STT mẻ
                columns.ConstantColumn(55);  // m³
                foreach (var _ in gates)
                    columns.RelativeColumn();
            });

            // Header
            table.Header(header =>
            {
                header.Cell().Element(HeaderStyle).Text("STT").FontSize(8).Bold();
                header.Cell().Element(HeaderStyle).Text("m³").FontSize(8).Bold();
                foreach (var gate in gates)
                {
                    header.Cell().Element(HeaderStyle)
                        .Text(Safe(gate.TENCUAVL)).FontSize(7).Bold();
                }

                static IContainer HeaderStyle(IContainer container)
                    => container.Background(Colors.Grey.Lighten3)
                        .Border(0.5f).BorderColor(Colors.Grey.Medium)
                        .Padding(2).AlignCenter();
            });

            // Batch rows
            foreach (var batch in batches)
            {
                table.Cell().Element(CellStyle).Text(batch.SOTTMETRON?.ToString() ?? "").FontSize(8);
                table.Cell().Element(CellStyle).Text(FormatFloat(batch.M3METRON)).FontSize(8);

                for (var gi = 0; gi < gates.Count; gi++)
                {
                    var qty = batch.GateQuantities.TryGetValue(gi, out var gq)
                        ? gq.SOLUONG : null;
                    table.Cell().Element(CellStyle).Text(FormatFloat(qty)).FontSize(8);
                }
            }

            // Totals row
            {
                var totalM3 = batches.Sum(b => b.M3METRON ?? 0);
                table.Cell().Element(TotalStyle).Text("Tổng").FontSize(8).Bold();
                table.Cell().Element(TotalStyle).Text(totalM3.ToString("N2")).FontSize(8).Bold();

                for (var gi = 0; gi < gates.Count; gi++)
                {
                    var idx = gi;
                    var gateTotal = batches.Sum(b =>
                        b.GateQuantities.TryGetValue(idx, out var gq)
                            ? gq.SOLUONG ?? 0 : 0);
                    table.Cell().Element(TotalStyle).Text(gateTotal.ToString("N2")).FontSize(8).Bold();
                }
            }

            static IContainer CellStyle(IContainer container)
                => container.Border(0.5f).BorderColor(Colors.Grey.Lighten1)
                    .Padding(2).AlignCenter();

            static IContainer TotalStyle(IContainer container)
                => container.Background(Colors.Grey.Lighten4)
                    .Border(0.5f).BorderColor(Colors.Grey.Medium)
                    .Padding(2).AlignCenter();
        });
    }

    private static void ComposeBatchDetailCPTable(ColumnDescriptor col, PhieuXuatDetailsViewModel vm)
    {
        var gates = vm.GateTotals ?? new List<GateTotalViewModel>();
        var batches = vm.Batches ?? new List<BatchDetailViewModel>();

        col.Item().Table(table =>
        {
            // Columns: STT | m³ | [dynamic gate columns]
            table.ColumnsDefinition(columns =>
            {
                columns.ConstantColumn(55);  // Label / STT mẻ
                columns.ConstantColumn(55);  // m³
                foreach (var _ in gates)
                    columns.RelativeColumn();
            });

            // Header
            table.Header(header =>
            {
                header.Cell().Element(HeaderStyle).Text("STT").FontSize(8).Bold();
                header.Cell().Element(HeaderStyle).Text("m³").FontSize(8).Bold();
                foreach (var gate in gates)
                {
                    header.Cell().Element(HeaderStyle)
                        .Text(Safe(gate.TENCUAVL)).FontSize(7).Bold();
                }

                static IContainer HeaderStyle(IContainer container)
                    => container.Background(Colors.Grey.Lighten3)
                        .Border(0.5f).BorderColor(Colors.Grey.Medium)
                        .Padding(2).AlignCenter();
            });

            // Row 1: Cấp phối chuẩn — SOLUONGDM from ticket-level totals
            {
                table.Cell().Element(CPRowStyle).Text("CP chuẩn").FontSize(7).Bold().Italic();
                table.Cell().Element(CPRowStyle).Text("").FontSize(8);

                for (var gi = 0; gi < gates.Count; gi++)
                {
                    var dm = vm.GateDesignQuantities.TryGetValue(gi, out var val) ? val : null;
                    table.Cell().Element(CPRowStyle)
                        .Text(FormatFloat(dm)).FontSize(8).Italic();
                }
            }

            // Batch rows — SOLUONG (TĐ) per gate
            foreach (var batch in batches)
            {
                table.Cell().Element(CellStyle).Text(batch.SOTTMETRON?.ToString() ?? "").FontSize(8);
                table.Cell().Element(CellStyle).Text(FormatFloat(batch.M3METRON)).FontSize(8);

                for (var gi = 0; gi < gates.Count; gi++)
                {
                    var qty = batch.GateQuantities.TryGetValue(gi, out var gq)
                        ? gq.SOLUONG : null;
                    table.Cell().Element(CellStyle).Text(FormatFloat(qty)).FontSize(8);
                }
            }

            // Batch rows — SOLUONGCP per gate
            foreach (var batch in batches)
            {
                table.Cell().Element(CPDataStyle).Text($"{batch.SOTTMETRON?.ToString() ?? ""} CP").FontSize(7);
                table.Cell().Element(CPDataStyle).Text("").FontSize(8);

                for (var gi = 0; gi < gates.Count; gi++)
                {
                    var qty = batch.GateQuantities.TryGetValue(gi, out var gq)
                        ? gq.SOLUONGCP : null;
                    table.Cell().Element(CPDataStyle).Text(FormatFloat(qty)).FontSize(8);
                }
            }

            // Totals row — sums SOLUONG only
            {
                var totalM3 = batches.Sum(b => b.M3METRON ?? 0);
                table.Cell().Element(TotalStyle).Text("Tổng").FontSize(8).Bold();
                table.Cell().Element(TotalStyle).Text(totalM3.ToString("N2")).FontSize(8).Bold();

                for (var gi = 0; gi < gates.Count; gi++)
                {
                    var idx = gi;
                    var gateTotal = batches.Sum(b =>
                        b.GateQuantities.TryGetValue(idx, out var gq)
                            ? gq.SOLUONG ?? 0 : 0);
                    table.Cell().Element(TotalStyle).Text(gateTotal.ToString("N2")).FontSize(8).Bold();
                }
            }

            static IContainer CellStyle(IContainer container)
                => container.Border(0.5f).BorderColor(Colors.Grey.Lighten1)
                    .Padding(2).AlignCenter();

            static IContainer CPRowStyle(IContainer container)
                => container.Background(Colors.Blue.Lighten5)
                    .Border(0.5f).BorderColor(Colors.Grey.Medium)
                    .Padding(2).AlignCenter();

            static IContainer CPDataStyle(IContainer container)
                => container.Background(Colors.Orange.Lighten5)
                    .Border(0.5f).BorderColor(Colors.Grey.Lighten1)
                    .Padding(2).AlignCenter();

            static IContainer TotalStyle(IContainer container)
                => container.Background(Colors.Grey.Lighten4)
                    .Border(0.5f).BorderColor(Colors.Grey.Medium)
                    .Padding(2).AlignCenter();
        });
    }

    private static void ComposeTimestamps(ColumnDescriptor col, PhieuXuatDetailsViewModel vm)
    {
        col.Item().Row(row =>
        {
            row.RelativeItem().Text(text =>
            {
                text.Span("Giờ bắt đầu: ").Bold();
                text.Span(vm.GIOBATDAU?.ToString("HH:mm") ?? "");
            });
            row.RelativeItem().Text(text =>
            {
                text.Span("Giờ xong: ").Bold();
                text.Span(vm.GIOXONG?.ToString("HH:mm") ?? "");
            });
        });
    }

    private static void ComposeSignatureLine(ColumnDescriptor col)
    {
        col.Item().Row(row =>
        {
            row.RelativeItem().AlignCenter().Column(c =>
            {
                c.Item().AlignCenter().Text("BÊN GIAO").Bold();
                c.Item().Height(40);
                c.Item().AlignCenter().Text("(Ký, ghi rõ họ tên)").FontSize(8).Italic();
            });
            row.RelativeItem().AlignCenter().Column(c =>
            {
                c.Item().AlignCenter().Text("GIÁM SÁT A").Bold();
                c.Item().Height(40);
                c.Item().AlignCenter().Text("(Ký, ghi rõ họ tên)").FontSize(8).Italic();
            });
            row.RelativeItem().AlignCenter().Column(c =>
            {
                c.Item().AlignCenter().Text("BÊN NHẬN").Bold();
                c.Item().Height(40);
                c.Item().AlignCenter().Text("(Ký, ghi rõ họ tên)").FontSize(8).Italic();
            });
        });
    }

    // ── Helpers ─────────────────────────────────────────────────────

    private static string Safe(string? value) => value ?? "";

    private static string FormatFloat(float? value)
        => value.HasValue ? value.Value.ToString("N2") : "";
}
