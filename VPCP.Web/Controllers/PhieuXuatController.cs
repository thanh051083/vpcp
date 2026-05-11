using VPCP.Core.Constants;
using VPCP.Core.Entities.Legacy;
using VPCP.Core.Interfaces;
using VPCP.Infrastructure.Authorization;
using VPCP.Infrastructure.Data;
using VPCP.Web.Models;
using VPCP.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace VPCP.Web.Controllers;

[Authorize]
[HasPermission(PermissionCodes.PhieuXuatView)]
public class PhieuXuatController : Controller
{
    private readonly AppDbContext _context;
    private readonly ITenantContext _tenantContext;
    private readonly IDocxExportService _docxService;
    private readonly IWebHostEnvironment _env;
    private readonly IAuditService _auditService;

    public PhieuXuatController(
        AppDbContext context,
        ITenantContext tenantContext,
        IDocxExportService docxService,
        IWebHostEnvironment env,
        IAuditService auditService)
    {
        _context = context;
        _tenantContext = tenantContext;
        _docxService = docxService;
        _env = env;
        _auditService = auditService;
    }

    public async Task<IActionResult> Index(
        string? timeFilter = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        DateTime? date = null,  // legacy single-date link from Details view
        string? bienSo = null,
        string? laiXe = null,
        string? khachHang = null)
    {
        DateTime from, to;
        string effectiveFilter;
        if (date.HasValue && timeFilter == null && fromDate == null)
        {
            from = to = date.Value.Date;
            effectiveFilter = "custom";
        }
        else
        {
            (from, to, effectiveFilter) = VPCP.Web.Helpers.DateRangeHelper.Resolve(timeFilter, fromDate, toDate);
        }

        var fromStart = from.Date;
        var toEnd = to.Date.AddDays(1); // exclusive upper bound

        // Base query: tickets in date range, excluding sentinel MALSTRON
        var query = _context.McLstrons
            .AsNoTracking()
            .Where(l => l.MALSTRON != 1000000000
                && l.NGAYTRON.HasValue
                && l.NGAYTRON.Value >= fromStart
                && l.NGAYTRON.Value < toEnd);

        // Station scoping (3 branches — K011)
        if (_tenantContext.StationId.HasValue)
        {
            query = query.Where(l => l.MATRAM == _tenantContext.StationId.Value);
        }
        else if (_tenantContext.IsTenantAdmin)
        {
            var tenantId = _tenantContext.TenantId;
            var stationIds = await _context.McTramtrons
                .AsNoTracking()
                .Where(t => t.MACHUTRAM == tenantId)
                .Select(t => t.MATRAM)
                .ToListAsync();

            query = query.Where(l => stationIds.Contains(l.MATRAM));
        }
        // else: SuperAdmin without station → no additional filter

        // ── Text filters (case-insensitive contains) ──
        if (!string.IsNullOrWhiteSpace(bienSo))
        {
            var bs = bienSo.Trim();
            query = query.Where(l => l.BIENSO != null && l.BIENSO.Contains(bs));
        }
        if (!string.IsNullOrWhiteSpace(laiXe))
        {
            var lx = laiXe.Trim();
            query = query.Where(l => l.TENLAIXE != null && l.TENLAIXE.Contains(lx));
        }
        if (!string.IsNullOrWhiteSpace(khachHang))
        {
            var kh = khachHang.Trim();
            query = query.Where(l => l.Lsdathang != null && l.Lsdathang.TENKHACHHANG != null
                && l.Lsdathang.TENKHACHHANG.Contains(kh));
        }

        var items = await query
            .Include(l => l.Lsdathang)
            .Include(l => l.LschitietmetronList)
            .OrderByDescending(l => l.NGAYTRON)
            .ThenByDescending(l => l.STTLSTRON)
            .Select(l => new PhieuXuatListItemViewModel
            {
                STTLSTRON = l.STTLSTRON,
                SOPHIEU = l.SOPHIEU,
                BIENSO = l.BIENSO,
                TENLAIXE = l.TENLAIXE,
                NGAYTRON = l.NGAYTRON,
                GIOBATDAU = l.GIOBATDAU,
                GIOXONG = l.GIOXONG,
                TENMACBETONG = l.TENMACBETONG,
                TotalM3 = l.LschitietmetronList.Sum(d => (double?)(d.M3METRON ?? 0f)) ?? 0,
                TENKHACHHANG = l.Lsdathang != null ? l.Lsdathang.TENKHACHHANG : null,
                MATRAM = l.MATRAM
            })
            .ToListAsync();

        // VIS-06: Project station sync status for badge display.
        // Single bulk query — never per-row. Pattern from TramTronController.cs:70-76.
        var ticketStationIds = items.Select(i => i.MATRAM).Distinct().ToList();
        var stationStatuses = await _context.McTramtrons
            .AsNoTracking()
            .Where(t => ticketStationIds.Contains(t.MATRAM))
            .Select(t => new { t.MATRAM, t.TENTRAM, t.STATUS_UPDATED_AT })
            .ToDictionaryAsync(t => t.MATRAM);

        foreach (var item in items)
        {
            if (stationStatuses.TryGetValue(item.MATRAM, out var st))
            {
                item.TenTram = st.TENTRAM;
                item.IsStationOnline = st.STATUS_UPDATED_AT.HasValue
                    && (DateTime.Now - st.STATUS_UPDATED_AT.Value).TotalMinutes <= 2;
            }
        }

        var model = new PhieuXuatIndexViewModel
        {
            TimeFilter = effectiveFilter,
            FromDate = from,
            ToDate = to,
            FilterBienSo = bienSo?.Trim(),
            FilterLaiXe = laiXe?.Trim(),
            FilterKhachHang = khachHang?.Trim(),
            Items = items,
            HasStation = _tenantContext.StationId.HasValue,
            StationName = _tenantContext.StationName
        };

        return View(model);
    }

    public async Task<IActionResult> Details(long id)
    {
        var ticket = await LoadTicketWithDetails(id);
        if (ticket == null)
            return NotFound();

        if (!await IsTicketInScope(ticket))
        {
            var date = ticket.NGAYTRON?.ToString("yyyy-MM-dd");
            return RedirectToAction(nameof(Index), date != null ? new { date } : null);
        }

        var station = await _context.McTramtrons
            .AsNoTracking()
            .Where(t => t.MATRAM == ticket.MATRAM)
            .Select(t => new { t.TENTRAM, t.INPHIEUCP })
            .FirstOrDefaultAsync();
        var vm = BuildDetailsViewModel(ticket, station?.INPHIEUCP ?? false);
        vm.TENTRAM = station?.TENTRAM;

        // Populate dynamic DOCX export buttons for this tenant
        var buttonMappings = await _context.TenantButtonMappings
            .Where(m => m.TenantId == _tenantContext.TenantId && m.TenantTemplateId != null)
            .Join(_context.TenantTemplates.Where(t => !t.IsDeleted && t.TenantId == _tenantContext.TenantId),
                m => m.TenantTemplateId,
                t => t.Id,
                (m, t) => new { m.ButtonIndex, t.DisplayName })
            .OrderBy(x => x.ButtonIndex)
            .ToListAsync();
        ViewBag.ButtonMappings = buttonMappings.Select(x => (x.ButtonIndex, x.DisplayName)).ToList();

        ViewBag.SelectedDate = ticket.NGAYTRON?.ToString("yyyy-MM-dd");
        return View(vm);
    }

    [HasPermission(PermissionCodes.PhieuXuatView)]
    public async Task<IActionResult> ExportDocx(int id, int buttonIndex)
    {
        // Step 1: Load ticket (same pattern as Details)
        var ticket = await LoadTicketWithDetails(id);
        if (ticket == null) return NotFound();

        // Step 2: Tenant scope check
        if (!await IsTicketInScope(ticket))
            return RedirectToAction(nameof(Index));

        // Step 3: Load station data
        var station = await _context.McTramtrons
            .AsNoTracking()
            .Where(t => t.MATRAM == ticket.MATRAM)
            .Select(t => new { t.TENTRAM, t.INPHIEUCP })
            .FirstOrDefaultAsync();

        var vm = BuildDetailsViewModel(ticket, station?.INPHIEUCP ?? false);
        vm.TENTRAM = station?.TENTRAM;

        // Step 4: Look up button mapping for this tenant + buttonIndex
        var mapping = await _context.TenantButtonMappings
            .FirstOrDefaultAsync(m => m.TenantId == _tenantContext.TenantId && m.ButtonIndex == buttonIndex);
        if (mapping?.TenantTemplateId == null)
            return NotFound();

        // Step 5: Load template with cross-tenant guard (D-18)
        var template = await _context.TenantTemplates
            .FirstOrDefaultAsync(t => t.Id == mapping.TenantTemplateId
                && t.TenantId == _tenantContext.TenantId
                && !t.IsDeleted);
        if (template == null) return NotFound();

        // Step 6: Build file paths (D-11, D-12)
        var templatePath = Path.Combine(_env.WebRootPath, "uploads", "tenants",
            template.TenantId.ToString(), "templates", template.StoredName);

        if (!System.IO.File.Exists(templatePath))
        {
            TempData["Error"] = "File template không tồn tại trên server. Vui lòng upload lại template.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var now = DateTime.Now;
        var outputPath = Path.Combine(_env.WebRootPath, "uploads", "tenants",
            template.TenantId.ToString(), "exports",
            now.Year.ToString(), now.Month.ToString("D2"),
            $"{id}-{buttonIndex}-{now:yyyyMMddHHmmss}.docx");

        // Step 7: Render via IDocxExportService
        var result = await _docxService.RenderAsync(vm, templatePath, outputPath);

        // Step 8: Audit export (D-17 / TPL-06)
        await _auditService.LogAsync(AuditActions.TemplateExport, "TenantTemplate", template.Id.ToString(),
            newValues: new { PhieuXuatId = id, ButtonIndex = buttonIndex, TenantId = template.TenantId });

        // Step 9: Return file for download
        return PhysicalFile(result,
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            $"phieuxuat-{id}-btn{buttonIndex}.docx");
    }

    // ── Private Helpers ─────────────────────────────────────────────

    private async Task<bool> GetInPhieuCP(int matram)
    {
        return await _context.McTramtrons
            .AsNoTracking()
            .Where(t => t.MATRAM == matram)
            .Select(t => t.INPHIEUCP ?? false)
            .FirstOrDefaultAsync();
    }

    private async Task<McLstron?> LoadTicketWithDetails(long id)
    {
        return await _context.McLstrons
            .AsNoTracking()
            .Include(l => l.Lsdathang)
            .Include(l => l.LstronlscuavlList).ThenInclude(lv => lv.Lscuavl).ThenInclude(c => c!.Lsloaivl)
            .Include(l => l.LschitietmetronList).ThenInclude(ct => ct.LschitietmetronlscuavlList).ThenInclude(cv => cv.Lscuavl)
            .FirstOrDefaultAsync(l => l.STTLSTRON == id);
    }

    private async Task<bool> IsTicketInScope(McLstron ticket)
    {
        if (_tenantContext.StationId.HasValue)
        {
            return ticket.MATRAM == _tenantContext.StationId.Value;
        }

        if (_tenantContext.IsTenantAdmin)
        {
            var tenantId = _tenantContext.TenantId;
            var stationIds = await _context.McTramtrons
                .AsNoTracking()
                .Where(t => t.MACHUTRAM == tenantId)
                .Select(t => t.MATRAM)
                .ToListAsync();

            return stationIds.Contains(ticket.MATRAM);
        }

        // SuperAdmin — no restriction
        return true;
    }

    private PhieuXuatDetailsViewModel BuildDetailsViewModel(McLstron ticket, bool inPhieuCP)
    {
        // ── Ordered gate list from MC_LSTRONLSCUAVL (by MACUAVL) ──
        // This defines the column order — all mapping is by ordinal index
        var orderedGates = ticket.LstronlscuavlList
            .OrderBy(lv => lv.MACUAVL)
            .ToList();

        // Gate totals: one entry per gate in order
        var gateTotals = orderedGates
            .Select(lv => new GateTotalViewModel
            {
                TENCUAVL = lv.Lscuavl?.TENCUAVL ?? "",
                SOLUONGTHUCTE = lv.SOLUONGTHUCTE,
            })
            .ToList();

        // ── Batch details: map by ordinal position (MACUAVL sorted, then index 0,1,2...) ──
        var batches = ticket.LschitietmetronList
            .OrderBy(ct => ct.SOTTMETRON)
            .Select(ct =>
            {
                var gateQty = ct.LschitietmetronlscuavlList
                    .OrderBy(cv => cv.MACUAVL)
                    .Select((cv, idx) => new { Index = idx, cv })
                    .ToDictionary(
                        x => x.Index,
                        x => new BatchGateQuantity
                        {
                            SOLUONG = x.cv.SOLUONG,
                            SOLUONGT = x.cv.SOLUONGT,
                            SOLUONGCP = x.cv.SOLUONGCP
                        });
                return new BatchDetailViewModel
                {
                    SOTTMETRON = ct.SOTTMETRON,
                    M3METRON = ct.M3METRON,
                    GateQuantities = gateQty
                };
            })
            .ToList();

        // ── Design quantities: SOLUONGDM per ordinal index ──
        var designQuantities = orderedGates
            .Select((lv, idx) => new { Index = idx, lv.SOLUONGDM })
            .ToDictionary(x => x.Index, x => x.SOLUONGDM);

        // ── Material groups: group gates by LOAIVL type for "Tổng khối lượng" table ──
        var loaivlOrder = new[] { "XIMANG", "CAT", "DA", "NUOC", "PHUGIA" };
        var loaivlDisplayNames = new Dictionary<string, string>
        {
            ["XIMANG"] = "XI MĂNG", ["CAT"] = "CÁT", ["DA"] = "ĐÁ",
            ["NUOC"] = "NƯỚC", ["PHUGIA"] = "PHU GIA"
        };

        var gateRecordsWithType = ticket.LstronlscuavlList
            .Where(lv => lv.Lscuavl?.Lsloaivl != null)
            .OrderBy(lv => lv.MACUAVL)
            .ToList();

        var materialGroups = loaivlOrder
            .Select(loai => new MaterialGroupViewModel
            {
                TENLOAIVL = loai,
                DisplayName = loaivlDisplayNames.GetValueOrDefault(loai, loai),
                DonViTinh = loai == "NUOC" ? "Lít" : "Kg",
                Gates = gateRecordsWithType
                    .Where(lv => lv.Lscuavl!.Lsloaivl!.TENLOAIVL == loai)
                    .Select((lv, idx) => new MaterialGateViewModel
                    {
                        GateIndex = idx + 1,
                        TENCUAVL = lv.Lscuavl!.TENCUAVL ?? "",
                        SOLUONGTHUCTE = lv.SOLUONGTHUCTE
                    })
                    .ToList()
            })
            .Where(mg => mg.Gates.Any())
            .ToList();

        // ── Bù vật liệu: only for CÁT and ĐÁ gates ──
        var buVatLieuTypes = new[] { "CAT", "DA" };
        var buVatLieuList = gateRecordsWithType
            .Where(lv => buVatLieuTypes.Contains(lv.Lscuavl!.Lsloaivl!.TENLOAIVL ?? ""))
            .Select(lv => new GateBuVatLieuViewModel
            {
                TENCUAVL = lv.Lscuavl!.TENCUAVL ?? "",
                DOAM = lv.DOAM,
                BUSOI = lv.BUSOI,
                DOSOI = lv.DOSOI
            })
            .ToList();

        // ── Phụ gia names ──
        var phuGiaNames = gateRecordsWithType
            .Where(lv => lv.Lscuavl!.Lsloaivl!.COPHAIPHUGIA == true)
            .Select(lv => lv.Lscuavl!.TENCUAVL ?? "")
            .Where(n => !string.IsNullOrEmpty(n))
            .ToList();

        return new PhieuXuatDetailsViewModel
        {
            STTLSTRON = ticket.STTLSTRON,
            MALSTRON = ticket.MALSTRON,
            SOPHIEU = ticket.SOPHIEU,
            BIENSO = ticket.BIENSO,
            TENLAIXE = ticket.TENLAIXE,
            NGAYTRON = ticket.NGAYTRON,
            GIOBATDAU = ticket.GIOBATDAU,
            GIOXONG = ticket.GIOXONG,
            TENMACBETONG = ticket.TENMACBETONG,
            CUONGDO = ticket.CUONGDO,
            COTLIEUMAX = ticket.COTLIEUMAX,
            DOSUT = ticket.DOSUT,
            USERNAME = ticket.USERNAME,

            // From Lsdathang
            TENKHACHHANG = ticket.Lsdathang?.TENKHACHHANG,
            TENDUAN = ticket.Lsdathang?.TENDUAN,
            DIADIEMXD = ticket.Lsdathang?.DIADIEMXD,
            TENHANGMUC = ticket.Lsdathang?.TENHANGMUC,
            DIACHI = ticket.Lsdathang?.DIACHI,
            MADATHANG = ticket.Lsdathang?.MADATHANG,
            NGAYDATHANG = ticket.Lsdathang?.NGAYDATHANG,
            METKHOIDATHANG = ticket.Lsdathang?.METKHOIDATHANG,
            METKHOITICHLUY = ticket.Lsdathang?.METKHOITICHLUY,
            TONGSOPHIEU = ticket.Lsdathang?.TONGSOPHIEU,

            GateTotals = gateTotals,
            MaterialGroups = materialGroups,
            BuVatLieuList = buVatLieuList,
            Batches = batches,
            GateDesignQuantities = designQuantities,
            InPhieuCP = inPhieuCP,
            TenPhuGia = phuGiaNames.Any() ? string.Join(", ", phuGiaNames) : null
        };
    }
}
