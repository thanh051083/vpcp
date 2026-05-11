using VPCP.Core.Entities;
using VPCP.Core.Interfaces;
using VPCP.Infrastructure.Data;
using VPCP.Tests.Helpers;
using VPCP.Web.Controllers;
using VPCP.Web.Resources;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Moq;

namespace VPCP.Tests.Unit.Controllers;

/// <summary>
/// Unit tests for TenantTemplatesController.
/// Tests: upload validation, cross-tenant isolation, button mapping upsert.
/// </summary>
public class TenantTemplatesControllerTests
{
    private static (Mock<IAuditService> audit, Mock<ITenantContext> tenant) Mocks(int tenantId)
    {
        var audit = new Mock<IAuditService>();
        audit.Setup(a => a.LogAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(),
                It.IsAny<object?>(), It.IsAny<object?>()))
            .Returns(Task.CompletedTask);

        var tenant = new Mock<ITenantContext>() { CallBase = true };
        tenant.Setup(t => t.TenantId).Returns(tenantId);
        tenant.Setup(t => t.IsSuperAdmin).Returns(false);
        return (audit, tenant);
    }

    private static TempDataDictionary MakeTempData()
        => new(new DefaultHttpContext(), Mock.Of<ITempDataProvider>());

    private static Mock<IWebHostEnvironment> MakeEnv()
    {
        var env = new Mock<IWebHostEnvironment>();
        env.Setup(e => e.WebRootPath).Returns(Path.GetTempPath());
        return env;
    }

    private static IFormFile MakeFormFile(string fileName, long sizeBytes)
    {
        var file = new Mock<IFormFile>();
        file.Setup(f => f.FileName).Returns(fileName);
        file.Setup(f => f.Length).Returns(sizeBytes);
        file.Setup(f => f.CopyToAsync(It.IsAny<Stream>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        return file.Object;
    }

    private static TenantTemplatesController MakeController(
        AppDbContext db,
        Mock<IAuditService> audit,
        Mock<ITenantContext> tenant,
        Mock<IWebHostEnvironment> env)
    {
        var ctrl = new TenantTemplatesController(
            db,
            audit.Object,
            tenant.Object,
            env.Object,
            LocalizerHelper.CreateMock<SharedResources>(),
            Mock.Of<IPermissionService>())
        {
            TempData = MakeTempData()
        };
        return ctrl;
    }

    // ══════════════════════════════════════════════════════════════════════
    //  Upload — extension validation
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Upload_RejectsDocm_ReturnsTempDataError()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = Mocks(tenantId: 1);
        var env = MakeEnv();
        var ctrl = MakeController(db.Context, audit, tenant, env);

        var file = MakeFormFile("template.docm", 100);
        var result = await ctrl.Upload(file, "My Template");

        result.Should().BeOfType<RedirectToActionResult>();
        ctrl.TempData["Error"].Should().NotBeNull();
        ctrl.TempData["Error"]!.ToString().Should().NotBeEmpty();
        db.Context.TenantTemplates.Should().BeEmpty();
    }

    // ══════════════════════════════════════════════════════════════════════
    //  Upload — file size validation
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Upload_RejectsFileTooLarge_ReturnsTempDataError()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = Mocks(tenantId: 1);
        var env = MakeEnv();
        var ctrl = MakeController(db.Context, audit, tenant, env);

        // 5MB + 1 byte should be rejected
        var file = MakeFormFile("template.docx", 5 * 1024 * 1024 + 1);
        var result = await ctrl.Upload(file, "My Template");

        result.Should().BeOfType<RedirectToActionResult>();
        ctrl.TempData["Error"].Should().NotBeNull();
        db.Context.TenantTemplates.Should().BeEmpty();
    }

    // ══════════════════════════════════════════════════════════════════════
    //  Upload — valid file creates TenantTemplate record
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Upload_ValidDocx_CreatesTemplateRecord()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = Mocks(tenantId: 1);
        var env = MakeEnv();
        var ctrl = MakeController(db.Context, audit, tenant, env);

        var file = MakeFormFile("my-template.docx", 1024);
        var result = await ctrl.Upload(file, "My Template");

        result.Should().BeOfType<RedirectToActionResult>();
        ctrl.TempData["Success"].Should().NotBeNull();
        db.Context.TenantTemplates.Should().HaveCount(1);
        var record = db.Context.TenantTemplates.First();
        record.TenantId.Should().Be(1);
        record.DisplayName.Should().Be("My Template");
        record.FileName.Should().Be("my-template.docx");
        record.StoredName.Should().EndWith(".docx");
        // StoredName must be a Guid (path traversal safe)
        Guid.TryParse(Path.GetFileNameWithoutExtension(record.StoredName), out _).Should().BeTrue();
    }

    // ══════════════════════════════════════════════════════════════════════
    //  Delete — cross-tenant returns NotFound
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Delete_CrossTenant_ReturnsNotFound()
    {
        using var db = new TestDbFactory();

        // Seed a template for tenant 2
        var template = new TenantTemplate
        {
            TenantId = 2,
            FileName = "t2.docx",
            DisplayName = "T2 Template",
            StoredName = $"{Guid.NewGuid()}.docx",
            FileSizeBytes = 1024
        };
        db.Context.TenantTemplates.Add(template);
        db.Context.SaveChanges();

        // Tenant 1 tries to delete tenant 2's template
        var (audit, tenant) = Mocks(tenantId: 1);
        var env = MakeEnv();
        var ctrl = MakeController(db.Context, audit, tenant, env);

        var result = await ctrl.Delete(template.Id);

        result.Should().BeOfType<NotFoundResult>();
        // Template should NOT be deleted
        db.Context.TenantTemplates.Where(t => !t.IsDeleted).Should().HaveCount(1);
    }

    // ══════════════════════════════════════════════════════════════════════
    //  SaveButtonMapping — upserts TenantButtonMapping row
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task SaveButtonMapping_ValidTemplateId_UpsertsMappingRow()
    {
        using var db = new TestDbFactory();

        // Seed a template for tenant 1
        var template = new TenantTemplate
        {
            TenantId = 1,
            FileName = "t1.docx",
            DisplayName = "T1 Template",
            StoredName = $"{Guid.NewGuid()}.docx",
            FileSizeBytes = 1024,
            IsDeleted = false
        };
        db.Context.TenantTemplates.Add(template);
        db.Context.SaveChanges();

        var (audit, tenant) = Mocks(tenantId: 1);
        var env = MakeEnv();
        var ctrl = MakeController(db.Context, audit, tenant, env);

        // Map button 1 to the template
        var result = await ctrl.SaveButtonMapping(template.Id, null, null, null);

        result.Should().BeOfType<RedirectToActionResult>();
        ctrl.TempData["Success"].Should().NotBeNull();

        var mapping = db.Context.TenantButtonMappings.FirstOrDefault(m => m.TenantId == 1 && m.ButtonIndex == 1);
        mapping.Should().NotBeNull();
        mapping!.TenantTemplateId.Should().Be(template.Id);
    }

    // ══════════════════════════════════════════════════════════════════════
    //  Index — returns only current tenant's templates
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Index_ReturnsTemplatesForCurrentTenantOnly()
    {
        using var db = new TestDbFactory();

        // Seed templates for tenant 1 and tenant 2
        db.Context.TenantTemplates.AddRange(
            new TenantTemplate
            {
                TenantId = 1,
                FileName = "t1.docx",
                DisplayName = "T1 Template",
                StoredName = $"{Guid.NewGuid()}.docx",
                FileSizeBytes = 1024
            },
            new TenantTemplate
            {
                TenantId = 2,
                FileName = "t2.docx",
                DisplayName = "T2 Template",
                StoredName = $"{Guid.NewGuid()}.docx",
                FileSizeBytes = 1024
            }
        );
        db.Context.SaveChanges();

        var (audit, tenant) = Mocks(tenantId: 1);
        var env = MakeEnv();
        var ctrl = MakeController(db.Context, audit, tenant, env);
        // Add mock HttpContext with empty UserPermissions
        ctrl.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext()
        };
        ctrl.ControllerContext.HttpContext.Items["UserPermissions"] = new HashSet<string>();

        var result = await ctrl.Index();

        result.Should().BeOfType<ViewResult>();
        // ViewBag.Templates should contain only tenant 1's template
        var view = (ViewResult)result;
        var templates = view.ViewData["Templates"] as List<TenantTemplate>;
        templates.Should().NotBeNull();
        templates!.Should().HaveCount(1);
        templates[0].TenantId.Should().Be(1);
        templates[0].DisplayName.Should().Be("T1 Template");
    }
}
