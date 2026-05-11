using VPCP.Web.Models;
using VPCP.Web.Services;
using ClosedXML.Excel;
using FluentAssertions;

namespace VPCP.Tests.Unit.Services;

/// <summary>
/// Tests for ThongKeExcelService: valid xlsx output, empty data,
/// dynamic gate columns, header block content, totals accuracy.
/// </summary>
public class ThongKeExcelServiceTests
{
    private const int HeaderRow = 7;
    private const int DataStartRow = 8;

    private static ThongKeExcelService CreateService() => new();

    /// <summary>
    /// Build a ViewModel with N data rows and optional gate columns.
    /// </summary>
    private static ThongKeIndexViewModel BuildModel(
        int rowCount = 0,
        int gateCount = 0,
        string? stationName = null,
        string? filterKH = null,
        string? filterDuAn = null)
    {
        var gates = Enumerable.Range(1, gateCount).Select(i => $"Cửa {i}").ToList();

        var rows = Enumerable.Range(1, rowCount).Select(i => new ThongKeRowViewModel
        {
            STTLSTRON = i,
            NGAYTRON = new DateTime(2026, 3, 1).AddDays(i - 1),
            GIOBATDAU = new DateTime(2026, 3, 1, 8, 0, 0),
            GIOXONG = new DateTime(2026, 3, 1, 8, 30, 0),
            TENKHACHHANG = $"KH {i}",
            TENDUAN = $"Dự án {i}",
            BIENSO = $"51A-{i:000}",
            TENMACBETONG = "M300",
            M3METRON = 10.0 + i,
            GateQuantities = gates.ToDictionary(
                g => g,
                g => new ThongKeGateQuantity { SOLUONG = 100f * i + gates.IndexOf(g) + 1, SOLUONGT = 0f })
        }).ToList();

        var totalM3 = rows.Sum(r => r.M3METRON);
        var gateTotals = new Dictionary<string, ThongKeGateQuantity>();
        foreach (var g in gates)
        {
            gateTotals[g] = new ThongKeGateQuantity
            {
                SOLUONG = (float)rows.Sum(r =>
                    r.GateQuantities.TryGetValue(g, out var qty) ? qty.SOLUONG : 0),
                SOLUONGT = (float)rows.Sum(r =>
                    r.GateQuantities.TryGetValue(g, out var qty) ? qty.SOLUONGT : 0)
            };
        }

        return new ThongKeIndexViewModel
        {
            FromDate = new DateTime(2026, 3, 1),
            ToDate = new DateTime(2026, 3, 31),
            FilterKhachHang = filterKH,
            FilterDuAn = filterDuAn,
            Rows = rows,
            GateColumns = gates,
            TotalM3 = totalM3,
            GateTotals = gateTotals,
            HasStation = stationName != null,
            StationName = stationName
        };
    }

    private static XLWorkbook OpenWorkbook(byte[] bytes)
    {
        return new XLWorkbook(new MemoryStream(bytes));
    }

    // ══════════════════════════════════════════════════════════════════════
    //  Valid xlsx — with data
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public void ValidXlsx_WithData_ProducesCorrectStructure()
    {
        var svc = CreateService();
        var model = BuildModel(rowCount: 3, gateCount: 2, stationName: "Trạm 1");

        var bytes = svc.Generate(model);

        bytes.Should().NotBeEmpty();

        using var wb = OpenWorkbook(bytes);
        wb.Worksheets.Should().HaveCount(1);

        var ws = wb.Worksheet(1);
        ws.Name.Should().Be("Thống kê");

        // Header row (7) + 3 data rows (8-10) + 1 totals row (11)
        // Row 7 is column headers
        ws.Cell(HeaderRow, 1).GetString().Should().Be("STT");
        ws.Cell(HeaderRow, 9).GetString().Should().Be("M³");

        // First data row
        ws.Cell(DataStartRow, 5).GetString().Should().Be("KH 1");
        ws.Cell(DataStartRow, 8).GetString().Should().Be("M300");

        // Third data row
        ws.Cell(DataStartRow + 2, 5).GetString().Should().Be("KH 3");

        // Totals row at row 11
        var totalsRow = DataStartRow + 3; // 8 + 3 = 11
        ws.Cell(totalsRow, 1).GetString().Should().Be("Tổng cộng");
    }

    // ══════════════════════════════════════════════════════════════════════
    //  Valid xlsx — empty data
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public void ValidXlsx_EmptyData_ProducesValidWorkbook()
    {
        var svc = CreateService();
        var model = BuildModel(rowCount: 0, gateCount: 0, stationName: "Trạm 1");

        var bytes = svc.Generate(model);

        bytes.Should().NotBeEmpty();

        using var wb = OpenWorkbook(bytes);
        var ws = wb.Worksheet(1);

        // Column headers still present
        ws.Cell(HeaderRow, 1).GetString().Should().Be("STT");
        ws.Cell(HeaderRow, 9).GetString().Should().Be("M³");

        // No data rows, no totals row — row 8 should be empty
        ws.Cell(DataStartRow, 1).IsEmpty().Should().BeTrue("no data rows when model has 0 rows");
    }

    // ══════════════════════════════════════════════════════════════════════
    //  Dynamic gate columns
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public void DynamicGateColumns_AddsHeadersAndData()
    {
        var svc = CreateService();
        var model = BuildModel(rowCount: 2, gateCount: 3, stationName: "Trạm A");

        var bytes = svc.Generate(model);
        using var wb = OpenWorkbook(bytes);
        var ws = wb.Worksheet(1);

        // 9 fixed columns + 3 gates × 2 columns each → cols 10-15
        ws.Cell(HeaderRow, 10).GetString().Should().Be("Cửa 1");
        ws.Cell(HeaderRow, 11).GetString().Should().Be("T. Cửa 1");
        ws.Cell(HeaderRow, 12).GetString().Should().Be("Cửa 2");
        ws.Cell(HeaderRow, 14).GetString().Should().Be("Cửa 3");

        // Row 1 data: gate 1 SOLUONG = 100*1+1 = 101 (col 10)
        ws.Cell(DataStartRow, 10).GetDouble().Should().BeApproximately(101.0, 0.01);
        // Row 2 data: gate 2 SOLUONG = 100*2+2 = 202 (col 12)
        ws.Cell(DataStartRow + 1, 12).GetDouble().Should().BeApproximately(202.0, 0.01);

        // Totals row: gate 1 SOLUONG total = 101 + 201 = 302 (col 10)
        var totalsRow = DataStartRow + 2;
        ws.Cell(totalsRow, 10).GetDouble().Should().BeApproximately(302.0, 0.01);
    }

    // ══════════════════════════════════════════════════════════════════════
    //  No gate columns
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public void NoGateColumns_OnlyFixedColumnsPresent()
    {
        var svc = CreateService();
        var model = BuildModel(rowCount: 1, gateCount: 0, stationName: "Trạm X");

        var bytes = svc.Generate(model);
        using var wb = OpenWorkbook(bytes);
        var ws = wb.Worksheet(1);

        // Column 9 = M³ (last fixed), column 10 should be empty
        ws.Cell(HeaderRow, 9).GetString().Should().Be("M³");
        ws.Cell(HeaderRow, 10).IsEmpty().Should().BeTrue("no gate columns when GateColumns is empty");
    }

    // ══════════════════════════════════════════════════════════════════════
    //  Header block: station name and date range
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public void HeaderBlock_ContainsStationAndDateRange()
    {
        var svc = CreateService();
        var model = BuildModel(rowCount: 1, stationName: "Trạm Bình Dương");

        var bytes = svc.Generate(model);
        using var wb = OpenWorkbook(bytes);
        var ws = wb.Worksheet(1);

        // Row 1: title
        ws.Cell(1, 1).GetString().Should().Contain("TỔNG HỢP CHI TIẾT TRỘN CẤP PHỐI");

        // Row 3: station
        ws.Cell(3, 1).GetString().Should().Contain("Trạm Bình Dương");

        // Row 4: date range
        var dateCell = ws.Cell(4, 1).GetString();
        dateCell.Should().Contain("01/03/2026");
        dateCell.Should().Contain("31/03/2026");
    }

    [Fact]
    public void HeaderBlock_NullStation_ShowsTatCaTram()
    {
        var svc = CreateService();
        var model = BuildModel(rowCount: 0, stationName: null);

        var bytes = svc.Generate(model);
        using var wb = OpenWorkbook(bytes);
        var ws = wb.Worksheet(1);

        ws.Cell(3, 1).GetString().Should().Contain("Tất cả trạm");
    }

    // ══════════════════════════════════════════════════════════════════════
    //  Totals row: sums correctly
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public void TotalsRow_SumsCorrectly()
    {
        var svc = CreateService();

        // 2 rows with known values
        var gates = new List<string> { "Cát", "Đá" };

        var row1 = new ThongKeRowViewModel
        {
            STTLSTRON = 1,
            NGAYTRON = new DateTime(2026, 3, 5),
            GIOBATDAU = new DateTime(2026, 3, 5, 8, 0, 0),
            GIOXONG = new DateTime(2026, 3, 5, 8, 30, 0),
            TENKHACHHANG = "KH A",
            TENDUAN = "DA 1",
            BIENSO = "51A-001",
            TENMACBETONG = "M300",
            M3METRON = 7.5,
            GateQuantities = new Dictionary<string, ThongKeGateQuantity>
            {
                { "Cát", new ThongKeGateQuantity { SOLUONG = 150f, SOLUONGT = 10f } },
                { "Đá", new ThongKeGateQuantity { SOLUONG = 300f, SOLUONGT = 20f } }
            }
        };

        var row2 = new ThongKeRowViewModel
        {
            STTLSTRON = 2,
            NGAYTRON = new DateTime(2026, 3, 6),
            GIOBATDAU = new DateTime(2026, 3, 6, 9, 0, 0),
            GIOXONG = new DateTime(2026, 3, 6, 9, 45, 0),
            TENKHACHHANG = "KH B",
            TENDUAN = "DA 2",
            BIENSO = "51A-002",
            TENMACBETONG = "M400",
            M3METRON = 12.5,
            GateQuantities = new Dictionary<string, ThongKeGateQuantity>
            {
                { "Cát", new ThongKeGateQuantity { SOLUONG = 250f, SOLUONGT = 15f } },
                { "Đá", new ThongKeGateQuantity { SOLUONG = 100f, SOLUONGT = 5f } }
            }
        };

        var model = new ThongKeIndexViewModel
        {
            FromDate = new DateTime(2026, 3, 1),
            ToDate = new DateTime(2026, 3, 31),
            Rows = new List<ThongKeRowViewModel> { row1, row2 },
            GateColumns = gates,
            TotalM3 = 20.0,
            GateTotals = new Dictionary<string, ThongKeGateQuantity>
            {
                { "Cát", new ThongKeGateQuantity { SOLUONG = 400f, SOLUONGT = 25f } },
                { "Đá", new ThongKeGateQuantity { SOLUONG = 400f, SOLUONGT = 25f } }
            },
            HasStation = true,
            StationName = "Trạm Test"
        };

        var bytes = svc.Generate(model);
        using var wb = OpenWorkbook(bytes);
        var ws = wb.Worksheet(1);

        // Data rows at 8, 9. Totals at row 10.
        var totalsRow = DataStartRow + 2;

        // M³ total
        ws.Cell(totalsRow, 9).GetDouble().Should().BeApproximately(20.0, 0.01);

        // Gate totals: col 10 = Cát SOLUONG, col 11 = Cát SOLUONGT, col 12 = Đá SOLUONG, col 13 = Đá SOLUONGT
        ws.Cell(totalsRow, 10).GetDouble().Should().BeApproximately(400.0, 0.01);
        ws.Cell(totalsRow, 12).GetDouble().Should().BeApproximately(400.0, 0.01);
    }

    // ══════════════════════════════════════════════════════════════════════
    //  Negative: null gate quantities — no crash
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public void NullGateQuantities_NoCrash_CellsEmpty()
    {
        var svc = CreateService();

        var gates = new List<string> { "Cửa 1", "Cửa 2" };

        // Row where gate 1 has a value, gate 2 is missing from dict entirely
        var row = new ThongKeRowViewModel
        {
            STTLSTRON = 1,
            M3METRON = 5.0,
            GateQuantities = new Dictionary<string, ThongKeGateQuantity>
            {
                { "Cửa 1", new ThongKeGateQuantity { SOLUONG = 50f, SOLUONGT = 5f } }
            }
        };

        var model = new ThongKeIndexViewModel
        {
            FromDate = DateTime.Today,
            ToDate = DateTime.Today,
            Rows = new List<ThongKeRowViewModel> { row },
            GateColumns = gates,
            TotalM3 = 5.0,
            GateTotals = new Dictionary<string, ThongKeGateQuantity>
            {
                { "Cửa 1", new ThongKeGateQuantity { SOLUONG = 50f, SOLUONGT = 5f } },
                { "Cửa 2", new ThongKeGateQuantity { SOLUONG = 0f, SOLUONGT = 0f } }
            },
            HasStation = true,
            StationName = "Trạm Test"
        };

        var bytes = svc.Generate(model);

        bytes.Should().NotBeEmpty("should not crash on missing gate quantities");

        using var wb = OpenWorkbook(bytes);
        var ws = wb.Worksheet(1);

        // Gate 1 has value (col 10 = SOLUONG, col 11 = SOLUONGT)
        ws.Cell(DataStartRow, 10).GetDouble().Should().BeApproximately(50.0, 0.01);
        // Gate 2 is missing → cells should be empty
        ws.Cell(DataStartRow, 12).IsEmpty().Should().BeTrue("missing gate quantity results in empty cell");
    }

    // ══════════════════════════════════════════════════════════════════════
    //  Header block: filters shown
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public void HeaderBlock_WithFilters_ShowsFilterLine()
    {
        var svc = CreateService();
        var model = BuildModel(rowCount: 0, stationName: "Trạm 1",
            filterKH: "Alpha", filterDuAn: "Metro");

        var bytes = svc.Generate(model);
        using var wb = OpenWorkbook(bytes);
        var ws = wb.Worksheet(1);

        // Row 5 should contain filter info
        var filterCell = ws.Cell(5, 1).GetString();
        filterCell.Should().Contain("Alpha");
        filterCell.Should().Contain("Metro");
    }
}
