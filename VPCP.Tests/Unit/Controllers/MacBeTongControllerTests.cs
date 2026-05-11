using VPCP.Core.Constants;
using VPCP.Core.Entities.Legacy;
using VPCP.Core.Interfaces;
using VPCP.Infrastructure.Data;
using VPCP.Tests.Helpers;
using VPCP.Web.Controllers;
using VPCP.Web.Models;
using VPCP.Web.Resources;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace VPCP.Tests.Unit.Controllers;

/// <summary>
/// Tests for MacBeTongController: Index projection (UX-02 TongKhoiLuong face-value sum)
/// and tenant/station scoping through the existing shared-view render path.
/// </summary>
public class MacBeTongControllerTests
{
    // ── Shared helpers (mirror CuaVatLieuControllerTests skeleton) ──

    private static (Mock<IAuditService> audit, Mock<ITenantContext> tenant) CreateMocks(
        int tenantId = 1, bool isSuperAdmin = false, int? stationId = null)
    {
        var audit = new Mock<IAuditService>();
        audit.Setup(a => a.LogAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<object>(), It.IsAny<object>()))
            .Returns(Task.CompletedTask);

        var tenant = new Mock<ITenantContext>();
        tenant.Setup(t => t.IsSuperAdmin).Returns(isSuperAdmin);
        tenant.Setup(t => t.TenantId).Returns(tenantId);
        tenant.Setup(t => t.StationId).Returns(stationId);
        return (audit, tenant);
    }

    private static TempDataDictionary MakeTempData()
        => new(new DefaultHttpContext(), Mock.Of<ITempDataProvider>());

    /// <summary>
    /// Seeds one tenant's station, N McCuavl gates with caller-supplied DONVITINH per bin,
    /// one McMacbetong recipe, and N McSoluongvl rows linking the recipe to each gate with
    /// the caller-supplied SOLUONG values. When <paramref name="soluongs"/> is empty, no
    /// McSoluongvl rows are created (exercises the NULL TongKhoiLuong branch — D-07).
    /// Returns the station's MATRAM so the caller can scope ITenantContext.StationId.
    /// </summary>
    private static async Task<int> SeedRecipeWithMixedUnitsAsync(
        AppDbContext ctx,
        int tenantId,
        string[] donViTinhPerBin,
        double?[] soluongs)
    {
        var station = new McTramtron { TENTRAM = "Station A", MACHUTRAM = tenantId };
        ctx.McTramtrons.Add(station);
        await ctx.SaveChangesAsync();

        var gates = donViTinhPerBin.Select((dv, idx) => new McCuavl
        {
            STTCUAVL = idx + 1,
            MATRAM = station.MATRAM,
            TENCUAVL = $"Bin {idx + 1}",
            HESOCHUYEN = 1.0,
            DONVITINH = dv
        }).ToList();
        ctx.McCuavls.AddRange(gates);
        await ctx.SaveChangesAsync();

        var recipe = new McMacbetong
        {
            MATRAM = station.MATRAM,
            TENMACBETONG = "Recipe A",
            CUONGDO = 200,
            COTLIEUMAX = 20,
            DOSUT = "10",
            DONGIA = 1_000_000.0
        };
        ctx.McMacbetongs.Add(recipe);
        await ctx.SaveChangesAsync();

        if (soluongs.Length > 0)
        {
            // Map each caller-supplied SOLUONG to the corresponding seeded gate (gate index 0..N-1).
            for (var i = 0; i < soluongs.Length && i < gates.Count; i++)
            {
                ctx.McSoluongvls.Add(new McSoluongvl
                {
                    MAMACBETONG = recipe.MAMACBETONG,
                    MACUAVL = gates[i].MACUAVL,
                    SOLUONG = (float?)soluongs[i]
                });
            }
            await ctx.SaveChangesAsync();
        }

        return station.MATRAM;
    }

    // ══════════════════════════════════════════════════════════════════════
    //  Index — UX-02 TongKhoiLuong face-value sum projection
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Index_IncludesTongKhoiLuongProjection_SumsAllBinsFaceValue()
    {
        using var db = new TestDbFactory();
        // 3 bins: 2×kg + 1×lít; 3 quantities: 100 + 200 + 50 = 350 (face-value sum ignores DONVITINH per D-05)
        var stationId = await SeedRecipeWithMixedUnitsAsync(
            db.Context,
            tenantId: 1,
            donViTinhPerBin: new[] { "kg", "kg", "lít" },
            soluongs: new double?[] { 100.0, 200.0, 50.0 });
        var (audit, tenant) = CreateMocks(tenantId: 1, stationId: stationId);
        var ctrl = new MacBeTongController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var result = await ctrl.Index();

        var view = result.Should().BeOfType<ViewResult>().Subject;
        var items = view.Model.Should().BeAssignableTo<List<MacBeTongViewModel>>().Subject;
        items.Should().ContainSingle("one recipe seeded");
        items[0].TongKhoiLuong.Should().Be(350.0, "face-value sum across all bins regardless of DONVITINH (UX-02 D-05)");
    }

    [Fact]
    public async Task Index_AllStationsBranch_TongKhoiLuongSumsCorrectly()
    {
        using var db = new TestDbFactory();
        var stationId = await SeedRecipeWithMixedUnitsAsync(
            db.Context,
            tenantId: 1,
            donViTinhPerBin: new[] { "kg", "kg", "lít" },
            soluongs: new double?[] { 100.0, 200.0, 50.0 });
        var (audit, tenant) = CreateMocks(tenantId: 1, isSuperAdmin: true, stationId: null);
        var ctrl = new MacBeTongController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var result = await ctrl.Index();

        var view = result.Should().BeOfType<ViewResult>().Subject;
        var items = view.Model.Should().BeAssignableTo<List<MacBeTongViewModel>>().Subject;
        items.Should().ContainSingle();
        items[0].TongKhoiLuong.Should().Be(350.0, "all-stations branch must also eager-load SoluongvlList for TongKhoiLuong (WR-01 fix)");
    }

    [Fact]
    public async Task Index_RecipeWithoutBinQuantities_TongKhoiLuongIsNull()
    {
        using var db = new TestDbFactory();
        // Recipe seeded with zero McSoluongvl rows → TongKhoiLuong is null (view renders em-dash per D-07)
        var stationId = await SeedRecipeWithMixedUnitsAsync(
            db.Context,
            tenantId: 1,
            donViTinhPerBin: new[] { "kg" },
            soluongs: System.Array.Empty<double?>());
        var (audit, tenant) = CreateMocks(tenantId: 1, stationId: stationId);
        var ctrl = new MacBeTongController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var result = await ctrl.Index();

        var view = result.Should().BeOfType<ViewResult>().Subject;
        var items = view.Model.Should().BeAssignableTo<List<MacBeTongViewModel>>().Subject;
        items.Should().ContainSingle();
        items[0].TongKhoiLuong.Should().BeNull("recipe has zero McSoluongvl rows → NULL (D-07 renders em-dash in the view)");
    }
}
