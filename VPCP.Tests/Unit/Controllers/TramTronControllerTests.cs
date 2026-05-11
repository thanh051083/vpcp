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
using Moq;

namespace VPCP.Tests.Unit.Controllers;

/// <summary>
/// Tests for TramTronController: CRUD, tenant scoping, duplicate TENTRAM,
/// delete-with-children guard, and ISSYNC null enforcement.
/// </summary>
public class TramTronControllerTests
{
    // ── Shared helpers ──

    private static (Mock<IAuditService> audit, Mock<ITenantContext> tenant) CreateMocks(
        int tenantId = 1, bool isSuperAdmin = false)
    {
        var audit = new Mock<IAuditService>();
        audit.Setup(a => a.LogAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<object>(), It.IsAny<object>()))
            .Returns(Task.CompletedTask);

        var tenant = new Mock<ITenantContext>();
        tenant.Setup(t => t.IsSuperAdmin).Returns(isSuperAdmin);
        tenant.Setup(t => t.TenantId).Returns(tenantId);
        return (audit, tenant);
    }

    private static TempDataDictionary MakeTempData()
        => new(new DefaultHttpContext(), Mock.Of<ITempDataProvider>());

    // ══════════════════════════════════════════════════════════════════════
    //  Create
    // ══════════════════════════════════════════════════════════════════════

    #region Create

    [Fact]
    public async Task Create_ValidTramTron_SavesAndRedirects()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks(tenantId: 10);
        var ctrl = new TramTronController(db.Context, audit.Object, tenant.Object, new Microsoft.Extensions.Caching.Memory.MemoryCache(new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions()), LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var model = new TramTronViewModel { TENTRAM = "Trạm A", SOTRAM = 1 };
        var result = await ctrl.Create(model);

        result.Should().BeOfType<RedirectToActionResult>();
        var saved = db.Context.McTramtrons.Single();
        saved.TENTRAM.Should().Be("Trạm A");
        saved.MACHUTRAM.Should().Be(10);
        saved.ISSYNC.Should().BeNull();
    }

    [Fact]
    public async Task Create_DuplicateTENTRAM_SameTenant_ReturnsValidationError()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks(tenantId: 1);
        db.Context.McTramtrons.Add(new McTramtron { TENTRAM = "Trạm A", MACHUTRAM = 1 });
        await db.Context.SaveChangesAsync();

        var ctrl = new TramTronController(db.Context, audit.Object, tenant.Object, new Microsoft.Extensions.Caching.Memory.MemoryCache(new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions()), LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        var model = new TramTronViewModel { TENTRAM = "trạm a" }; // case-insensitive

        var result = await ctrl.Create(model);

        result.Should().BeOfType<ViewResult>();
        ctrl.ModelState.IsValid.Should().BeFalse();
        ctrl.ModelState["TENTRAM"]!.Errors.Should().ContainSingle()
            .Which.ErrorMessage.Should().Contain("đã tồn tại");
    }

    [Fact]
    public async Task Create_DuplicateTENTRAM_DifferentTenant_Succeeds()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks(tenantId: 2);
        db.Context.McTramtrons.Add(new McTramtron { TENTRAM = "Trạm A", MACHUTRAM = 1 });
        await db.Context.SaveChangesAsync();

        var ctrl = new TramTronController(db.Context, audit.Object, tenant.Object, new Microsoft.Extensions.Caching.Memory.MemoryCache(new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions()), LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        var model = new TramTronViewModel { TENTRAM = "Trạm A" };

        var result = await ctrl.Create(model);

        result.Should().BeOfType<RedirectToActionResult>();
        db.Context.McTramtrons.Count().Should().Be(2);
    }

    [Fact]
    public async Task Create_TrimsWhitespace()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks();
        var ctrl = new TramTronController(db.Context, audit.Object, tenant.Object, new Microsoft.Extensions.Caching.Memory.MemoryCache(new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions()), LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var model = new TramTronViewModel
        {
            TENTRAM = "  Trạm B  ",
            DIADIEM = "  123 Nguyễn Huệ  ",
            SDT = "  0901234567  ",
            CONGSUAT = "  60m3/h  "
        };
        await ctrl.Create(model);

        var saved = db.Context.McTramtrons.Single();
        saved.TENTRAM.Should().Be("Trạm B");
        saved.DIADIEM.Should().Be("123 Nguyễn Huệ");
        saved.SDT.Should().Be("0901234567");
        saved.CONGSUAT.Should().Be("60m3/h");
    }

    #endregion

    // ══════════════════════════════════════════════════════════════════════
    //  Edit
    // ══════════════════════════════════════════════════════════════════════

    #region Edit

    [Fact]
    public async Task Edit_ValidUpdate_SavesAndNullsISSYNC()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks(tenantId: 1);
        var entity = new McTramtron
        {
            TENTRAM = "Old Name",
            MACHUTRAM = 1,
            ISSYNC = true // pre-set to non-null to verify it gets cleared
        };
        db.Context.McTramtrons.Add(entity);
        await db.Context.SaveChangesAsync();

        var ctrl = new TramTronController(db.Context, audit.Object, tenant.Object, new Microsoft.Extensions.Caching.Memory.MemoryCache(new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions()), LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        var model = new TramTronViewModel
        {
            MATRAM = entity.MATRAM,
            TENTRAM = "New Name",
            SOTRAM = 2
        };

        var result = await ctrl.Edit(model);

        result.Should().BeOfType<RedirectToActionResult>();
        var updated = db.Context.McTramtrons.Single();
        updated.TENTRAM.Should().Be("New Name");
        updated.SOTRAM.Should().Be(2);
        updated.ISSYNC.Should().BeNull("ISSYNC must be nulled on every edit per K008");
    }

    [Fact]
    public async Task Edit_DuplicateTENTRAM_ExcludesSelf()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks(tenantId: 1);
        var entity = new McTramtron { TENTRAM = "Trạm A", MACHUTRAM = 1 };
        db.Context.McTramtrons.Add(entity);
        await db.Context.SaveChangesAsync();

        var ctrl = new TramTronController(db.Context, audit.Object, tenant.Object, new Microsoft.Extensions.Caching.Memory.MemoryCache(new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions()), LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        // Save with same name — should succeed (self-exclusion)
        var model = new TramTronViewModel { MATRAM = entity.MATRAM, TENTRAM = "Trạm A" };

        var result = await ctrl.Edit(model);

        result.Should().BeOfType<RedirectToActionResult>();
    }

    [Fact]
    public async Task Edit_DuplicateTENTRAM_OtherEntity_ReturnsValidationError()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks(tenantId: 1);
        var e1 = new McTramtron { TENTRAM = "Alpha", MACHUTRAM = 1 };
        var e2 = new McTramtron { TENTRAM = "Beta", MACHUTRAM = 1 };
        db.Context.McTramtrons.AddRange(e1, e2);
        await db.Context.SaveChangesAsync();

        var ctrl = new TramTronController(db.Context, audit.Object, tenant.Object, new Microsoft.Extensions.Caching.Memory.MemoryCache(new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions()), LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        // Try to rename Beta to Alpha
        var model = new TramTronViewModel { MATRAM = e2.MATRAM, TENTRAM = "Alpha" };

        var result = await ctrl.Edit(model);

        result.Should().BeOfType<ViewResult>();
        ctrl.ModelState.IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task Edit_OtherTenantEntity_ReturnsNotFound()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks(tenantId: 1, isSuperAdmin: false);
        // Entity belongs to tenant 2
        var entity = new McTramtron { TENTRAM = "Other Tenant", MACHUTRAM = 2 };
        db.Context.McTramtrons.Add(entity);
        await db.Context.SaveChangesAsync();

        var ctrl = new TramTronController(db.Context, audit.Object, tenant.Object, new Microsoft.Extensions.Caching.Memory.MemoryCache(new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions()), LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        var model = new TramTronViewModel { MATRAM = entity.MATRAM, TENTRAM = "Hacked" };

        var result = await ctrl.Edit(model);

        result.Should().BeOfType<NotFoundResult>();
    }

    #endregion

    // ══════════════════════════════════════════════════════════════════════
    //  Delete
    // ══════════════════════════════════════════════════════════════════════

    #region Delete

    [Fact]
    public async Task Delete_NoChildren_RemovesEntity()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks(tenantId: 1);
        var entity = new McTramtron { TENTRAM = "Empty Station", MACHUTRAM = 1 };
        db.Context.McTramtrons.Add(entity);
        await db.Context.SaveChangesAsync();

        var ctrl = new TramTronController(db.Context, audit.Object, tenant.Object, new Microsoft.Extensions.Caching.Memory.MemoryCache(new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions()), LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var result = await ctrl.Delete(entity.MATRAM);

        result.Should().BeOfType<RedirectToActionResult>();
        db.Context.McTramtrons.Should().BeEmpty();
    }

    [Fact]
    public async Task Delete_WithCuavlChildren_ReturnsFriendlyError()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks(tenantId: 1);
        var station = new McTramtron { TENTRAM = "Has Gates", MACHUTRAM = 1 };
        db.Context.McTramtrons.Add(station);
        await db.Context.SaveChangesAsync();

        db.Context.McCuavls.Add(new McCuavl { MATRAM = station.MATRAM, STTCUAVL = 1 });
        await db.Context.SaveChangesAsync();

        var ctrl = new TramTronController(db.Context, audit.Object, tenant.Object, new Microsoft.Extensions.Caching.Memory.MemoryCache(new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions()), LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var result = await ctrl.Delete(station.MATRAM);

        result.Should().BeOfType<RedirectToActionResult>();
        db.Context.McTramtrons.Should().ContainSingle("entity should NOT be deleted");
        ctrl.TempData["Error"].Should().NotBeNull();
        ctrl.TempData["Error"]!.ToString().Should().Contain("TramTron_HasChildren");
    }

    [Fact]
    public async Task Delete_WithMacbetongChildren_ReturnsFriendlyError()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks(tenantId: 1);
        var station = new McTramtron { TENTRAM = "Has Macs", MACHUTRAM = 1 };
        db.Context.McTramtrons.Add(station);
        await db.Context.SaveChangesAsync();

        db.Context.McMacbetongs.Add(new McMacbetong { MATRAM = station.MATRAM });
        await db.Context.SaveChangesAsync();

        var ctrl = new TramTronController(db.Context, audit.Object, tenant.Object, new Microsoft.Extensions.Caching.Memory.MemoryCache(new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions()), LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var result = await ctrl.Delete(station.MATRAM);

        result.Should().BeOfType<RedirectToActionResult>();
        db.Context.McTramtrons.Should().ContainSingle("entity should NOT be deleted");
        ctrl.TempData["Error"].Should().NotBeNull();
        ctrl.TempData["Error"]!.ToString().Should().Contain("TramTron_HasChildren");
    }

    [Fact]
    public async Task Delete_OtherTenantEntity_ReturnsNotFound()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks(tenantId: 1, isSuperAdmin: false);
        var entity = new McTramtron { TENTRAM = "Other Tenant", MACHUTRAM = 2 };
        db.Context.McTramtrons.Add(entity);
        await db.Context.SaveChangesAsync();

        var ctrl = new TramTronController(db.Context, audit.Object, tenant.Object, new Microsoft.Extensions.Caching.Memory.MemoryCache(new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions()), LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var result = await ctrl.Delete(entity.MATRAM);

        result.Should().BeOfType<NotFoundResult>();
        db.Context.McTramtrons.Should().ContainSingle("entity should still exist");
    }

    #endregion

    // ══════════════════════════════════════════════════════════════════════
    //  Index — Tenant Scoping
    // ══════════════════════════════════════════════════════════════════════

    #region Index

    [Fact]
    public async Task Index_TenantAdmin_OnlySeesOwnTenantStations()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks(tenantId: 1, isSuperAdmin: false);
        db.Context.McTramtrons.AddRange(
            new McTramtron { TENTRAM = "Mine", MACHUTRAM = 1 },
            new McTramtron { TENTRAM = "Other", MACHUTRAM = 2 });
        await db.Context.SaveChangesAsync();

        var ctrl = new TramTronController(db.Context, audit.Object, tenant.Object, new Microsoft.Extensions.Caching.Memory.MemoryCache(new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions()), LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var result = await ctrl.Index();

        var viewResult = result.Should().BeOfType<ViewResult>().Subject;
        var items = viewResult.Model.Should().BeAssignableTo<List<TramTronViewModel>>().Subject;
        items.Should().ContainSingle();
        items[0].TENTRAM.Should().Be("Mine");
    }

    [Fact]
    public async Task Index_SuperAdmin_SeesAllStations()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks(tenantId: 1, isSuperAdmin: true);
        db.Context.McTramtrons.AddRange(
            new McTramtron { TENTRAM = "T1", MACHUTRAM = 1 },
            new McTramtron { TENTRAM = "T2", MACHUTRAM = 2 },
            new McTramtron { TENTRAM = "T3", MACHUTRAM = 3 });
        await db.Context.SaveChangesAsync();

        var ctrl = new TramTronController(db.Context, audit.Object, tenant.Object, new Microsoft.Extensions.Caching.Memory.MemoryCache(new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions()), LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var result = await ctrl.Index();

        var viewResult = result.Should().BeOfType<ViewResult>().Subject;
        var items = viewResult.Model.Should().BeAssignableTo<List<TramTronViewModel>>().Subject;
        items.Should().HaveCount(3);
    }

    #endregion
}
