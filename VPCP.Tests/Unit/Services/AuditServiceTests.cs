using VPCP.Core.Interfaces;
using VPCP.Infrastructure.Services;
using VPCP.Tests.Helpers;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace VPCP.Tests.Unit.Services;

public class AuditServiceTests : IDisposable
{
    private readonly TestDbFactory _db;
    private readonly ILogger<AuditService> _logger = NullLogger<AuditService>.Instance;

    public AuditServiceTests()
    {
        _db = new TestDbFactory();
    }

    private AuditService CreateSut(TenantContext? tenantContext = null)
    {
        var httpContext = new Mock<IHttpContextAccessor>();
        httpContext.Setup(h => h.HttpContext).Returns((HttpContext?)null);
        return new AuditService(_db.Context, httpContext.Object,
            tenantContext ?? new TenantContext(), _logger);
    }

    [Fact]
    public async Task LogAsync_Creates_AuditLog_Entry()
    {
        var tenantContext = new TenantContext();
        tenantContext.SetTenant(1, "Test");
        var sut = CreateSut(tenantContext);

        await sut.LogAsync("TestAction", "TestEntity", "123");

        _db.Context.AuditLogs.Should().HaveCount(1);
        var log = _db.Context.AuditLogs.First();
        log.Action.Should().Be("TestAction");
        log.EntityType.Should().Be("TestEntity");
        log.EntityId.Should().Be("123");
        log.TenantId.Should().Be(tenantContext.TenantId);
    }

    [Fact]
    public async Task LogAsync_Serializes_Values_As_Json()
    {
        var sut = CreateSut();

        var oldVal = new { Name = "Old" };
        var newVal = new { Name = "New" };
        await sut.LogAsync("Update", "Entity", "1", oldVal, newVal);

        var log = _db.Context.AuditLogs.First();
        log.OldValues.Should().Contain("Old");
        log.NewValues.Should().Contain("New");
    }

    [Fact]
    public async Task LogAsync_Handles_Null_Values()
    {
        var sut = CreateSut();

        await sut.LogAsync("SimpleAction");

        var log = _db.Context.AuditLogs.First();
        log.EntityType.Should().BeNull();
        log.OldValues.Should().BeNull();
        log.NewValues.Should().BeNull();
    }

    [Fact]
    public async Task LogAsync_Writes_Multiple_Logs()
    {
        var sut = CreateSut();

        await sut.LogAsync("Action1", "Type1");
        await sut.LogAsync("Action2", "Type2");
        await sut.LogAsync("Action3", "Type3");

        _db.Context.AuditLogs.Should().HaveCount(3);
    }

    public void Dispose() => _db.Dispose();
}
