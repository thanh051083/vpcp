using VPCP.Core.Entities;
using VPCP.Core.Entities.Legacy;
using VPCP.Core.Interfaces;
using VPCP.Infrastructure.Data;
using VPCP.Tests.Helpers;
using VPCP.Web.Controllers;
using VPCP.Web.Models;
using VPCP.Web.Services;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Moq;

namespace VPCP.Tests.Unit.Controllers;

/// <summary>
/// Unit tests for PhieuXuatController.ExportDocx action.
/// Tests: unmapped slot → NotFound, null templateId → NotFound,
/// cross-tenant template → NotFound, valid mapping → calls RenderAsync and returns file.
/// </summary>
public class ExportDocxTests
{
    private static Mock<ITenantContext> CreateTenantMock(
        int tenantId = 1, bool isTenantAdmin = false, int? stationId = null)
    {
        var tenant = new Mock<ITenantContext>();
        tenant.Setup(t => t.TenantId).Returns(tenantId);
        tenant.Setup(t => t.IsSuperAdmin).Returns(false);
        tenant.Setup(t => t.IsTenantAdmin).Returns(isTenantAdmin);
        tenant.Setup(t => t.StationId).Returns(stationId);
        tenant.Setup(t => t.StationName).Returns((string?)null);
        return tenant;
    }

    private static Mock<IWebHostEnvironment> CreateEnvMock()
    {
        var env = new Mock<IWebHostEnvironment>();
        env.Setup(e => e.WebRootPath).Returns(Path.GetTempPath());
        return env;
    }

    private static Mock<IDocxExportService> CreateDocxServiceMock(string returnPath = "/tmp/output.docx")
    {
        var svc = new Mock<IDocxExportService>();
        svc.Setup(s => s.RenderAsync(
                It.IsAny<PhieuXuatDetailsViewModel>(),
                It.IsAny<string>(),
                It.IsAny<string>()))
            .ReturnsAsync(returnPath);
        return svc;
    }

    private static PhieuXuatController CreateController(
        AppDbContext db,
        ITenantContext tenantContext,
        IDocxExportService? docxService = null,
        IWebHostEnvironment? env = null)
    {
        var mockDocx = docxService ?? CreateDocxServiceMock().Object;
        var mockEnv = env ?? CreateEnvMock().Object;
        var auditService = Mock.Of<IAuditService>();
        var ctrl = new PhieuXuatController(db, tenantContext, mockDocx, mockEnv, auditService);
        ctrl.TempData = new TempDataDictionary(new DefaultHttpContext(), Mock.Of<ITempDataProvider>());
        return ctrl;
    }

    /// <summary>
    /// Seed a minimal McLstron ticket for a given station.
    /// </summary>
    private static async Task SeedTicket(AppDbContext db, int sttlstron, int matram)
    {
        db.McLstrons.Add(new McLstron
        {
            STTLSTRON = sttlstron,
            MATRAM = matram,
            MALSTRON = sttlstron + 1000,
            NGAYTRON = DateTime.Today,
            BIENSO = "51A-99999",
            TENMACBETONG = "M300",
            SOPHIEU = 1,
            TENLAIXE = "Nguyễn Văn A"
        });
        await db.SaveChangesAsync();
    }

    // ══════════════════════════════════════════════════════════════════════
    //  ExportDocx — unmapped slot → NotFound
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task ExportDocx_NoMapping_ReturnsNotFound()
    {
        using var db = new TestDbFactory();
        await SeedTicket(db.Context, sttlstron: 1, matram: 10);

        // Station 10 owned by tenant 1
        db.Context.McTramtrons.Add(new McTramtron
        {
            MATRAM = 10,
            MACHUTRAM = 1,
            TENTRAM = "Trạm Test"
        });
        await db.Context.SaveChangesAsync();

        var tenant = CreateTenantMock(tenantId: 1, stationId: 10);
        var ctrl = CreateController(db.Context, tenant.Object);

        // buttonIndex 1 has no TenantButtonMapping row for tenant 1
        var result = await ctrl.ExportDocx(id: 1, buttonIndex: 1);

        result.Should().BeOfType<NotFoundResult>();
    }

    // ══════════════════════════════════════════════════════════════════════
    //  ExportDocx — mapping exists but TenantTemplateId is null → NotFound
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task ExportDocx_MappingWithNullTemplateId_ReturnsNotFound()
    {
        using var db = new TestDbFactory();
        await SeedTicket(db.Context, sttlstron: 2, matram: 10);

        db.Context.McTramtrons.Add(new McTramtron
        {
            MATRAM = 10,
            MACHUTRAM = 1,
            TENTRAM = "Trạm Test"
        });

        // Mapping with null template (button not configured)
        db.Context.TenantButtonMappings.Add(new TenantButtonMapping
        {
            TenantId = 1,
            ButtonIndex = 2,
            TenantTemplateId = null
        });
        await db.Context.SaveChangesAsync();

        var tenant = CreateTenantMock(tenantId: 1, stationId: 10);
        var ctrl = CreateController(db.Context, tenant.Object);

        var result = await ctrl.ExportDocx(id: 2, buttonIndex: 2);

        result.Should().BeOfType<NotFoundResult>();
    }

    // ══════════════════════════════════════════════════════════════════════
    //  ExportDocx — cross-tenant template ID (D-18) → NotFound
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task ExportDocx_CrossTenantTemplateId_ReturnsNotFound()
    {
        using var db = new TestDbFactory();
        await SeedTicket(db.Context, sttlstron: 3, matram: 10);

        db.Context.McTramtrons.Add(new McTramtron
        {
            MATRAM = 10,
            MACHUTRAM = 1,
            TENTRAM = "Trạm Test"
        });

        // Template belongs to tenant 2
        var template = new TenantTemplate
        {
            TenantId = 2,
            FileName = "t2.docx",
            DisplayName = "T2 Template",
            StoredName = $"{Guid.NewGuid()}.docx",
            FileSizeBytes = 1024,
            IsDeleted = false
        };
        db.Context.TenantTemplates.Add(template);
        await db.Context.SaveChangesAsync();

        // Tenant 1's button mapping points to tenant 2's template (attack scenario)
        db.Context.TenantButtonMappings.Add(new TenantButtonMapping
        {
            TenantId = 1,
            ButtonIndex = 1,
            TenantTemplateId = template.Id
        });
        await db.Context.SaveChangesAsync();

        // Requesting as tenant 1 — template query adds TenantId == 1 guard → NotFound
        var tenant = CreateTenantMock(tenantId: 1, stationId: 10);
        var ctrl = CreateController(db.Context, tenant.Object);

        var result = await ctrl.ExportDocx(id: 3, buttonIndex: 1);

        result.Should().BeOfType<NotFoundResult>();
    }

    // ══════════════════════════════════════════════════════════════════════
    //  ExportDocx — valid mapping → calls RenderAsync and returns PhysicalFile
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task ExportDocx_ValidMapping_CallsRenderAsyncAndReturnsFile()
    {
        using var db = new TestDbFactory();
        await SeedTicket(db.Context, sttlstron: 4, matram: 10);

        db.Context.McTramtrons.Add(new McTramtron
        {
            MATRAM = 10,
            MACHUTRAM = 1,
            TENTRAM = "Trạm Test"
        });

        // Template belongs to tenant 1
        var template = new TenantTemplate
        {
            TenantId = 1,
            FileName = "t1.docx",
            DisplayName = "Mẫu tổng hợp",
            StoredName = $"{Guid.NewGuid()}.docx",
            FileSizeBytes = 1024,
            IsDeleted = false
        };
        db.Context.TenantTemplates.Add(template);
        await db.Context.SaveChangesAsync();

        db.Context.TenantButtonMappings.Add(new TenantButtonMapping
        {
            TenantId = 1,
            ButtonIndex = 1,
            TenantTemplateId = template.Id
        });
        await db.Context.SaveChangesAsync();

        // Create the template file at the path the controller will check via File.Exists
        var templateDir = Path.Combine(Path.GetTempPath(), "uploads", "tenants", "1", "templates");
        Directory.CreateDirectory(templateDir);
        var templateFilePath = Path.Combine(templateDir, template.StoredName);
        File.WriteAllBytes(templateFilePath, new byte[] { 0x50, 0x4B });

        // Create temp output file so PhysicalFile doesn't fail
        var tempOutput = Path.Combine(Path.GetTempPath(), "phieuxuat-4-btn1-test.docx");
        File.WriteAllBytes(tempOutput, new byte[] { 0x50, 0x4B }); // minimal DOCX header

        var docxSvc = new Mock<IDocxExportService>();
        docxSvc.Setup(s => s.RenderAsync(
                It.IsAny<PhieuXuatDetailsViewModel>(),
                It.IsAny<string>(),
                It.IsAny<string>()))
            .ReturnsAsync(tempOutput);

        var tenant = CreateTenantMock(tenantId: 1, stationId: 10);
        var ctrl = CreateController(db.Context, tenant.Object, docxService: docxSvc.Object);

        var result = await ctrl.ExportDocx(id: 4, buttonIndex: 1);

        // RenderAsync must have been called once
        docxSvc.Verify(s => s.RenderAsync(
            It.IsAny<PhieuXuatDetailsViewModel>(),
            It.IsAny<string>(),
            It.IsAny<string>()), Times.Once);

        // Result must be a PhysicalFileResult
        result.Should().BeOfType<PhysicalFileResult>();
        var fileResult = (PhysicalFileResult)result;
        fileResult.ContentType.Should().Be(
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document");
        fileResult.FileDownloadName.Should().StartWith("phieuxuat-4-btn1");

        // Cleanup
        if (File.Exists(tempOutput)) File.Delete(tempOutput);
        if (File.Exists(templateFilePath)) File.Delete(templateFilePath);
    }
}
