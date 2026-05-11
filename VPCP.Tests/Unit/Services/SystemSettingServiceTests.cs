using VPCP.Core.Constants;
using VPCP.Core.Entities;
using VPCP.Infrastructure.Services;
using VPCP.Tests.Helpers;
using FluentAssertions;
using Microsoft.Extensions.Caching.Memory;

namespace VPCP.Tests.Unit.Services;

public class SystemSettingServiceTests : IDisposable
{
    private readonly TestDbFactory _db;
    private readonly SystemSettingService _sut;

    public SystemSettingServiceTests()
    {
        _db = new TestDbFactory();
        var cache = new MemoryCache(new MemoryCacheOptions());
        _sut = new SystemSettingService(_db.Context, cache);
    }

    [Fact]
    public async Task GetAsync_Returns_Null_For_Missing_Key()
    {
        var result = await _sut.GetAsync("nonexistent");
        result.Should().BeNull();
    }

    [Fact]
    public async Task SetAsync_Creates_And_Retrieves_Setting()
    {
        await _sut.SetAsync(SettingKeys.SiteName, "Test Portal", "admin");

        var result = await _sut.GetAsync(SettingKeys.SiteName);
        result.Should().Be("Test Portal");
    }

    [Fact]
    public async Task SetAsync_Updates_Existing_Setting()
    {
        await _sut.SetAsync(SettingKeys.SmtpHost, "old.host.com");
        await _sut.SetAsync(SettingKeys.SmtpHost, "new.host.com");

        var result = await _sut.GetAsync(SettingKeys.SmtpHost);
        result.Should().Be("new.host.com");
    }

    [Fact]
    public async Task SetManyAsync_Saves_Multiple_Settings()
    {
        var settings = new Dictionary<string, string?>
        {
            [SettingKeys.SmtpHost] = "smtp.test.com",
            [SettingKeys.SmtpPort] = "587",
            [SettingKeys.SmtpUseSsl] = "true"
        };

        await _sut.SetManyAsync(settings, "admin");

        var all = await _sut.GetAllAsync();
        all[SettingKeys.SmtpHost].Should().Be("smtp.test.com");
        all[SettingKeys.SmtpPort].Should().Be("587");
        all[SettingKeys.SmtpUseSsl].Should().Be("true");
    }

    [Fact]
    public async Task GetAllAsync_Returns_Empty_When_No_Settings()
    {
        var all = await _sut.GetAllAsync();
        all.Should().BeEmpty();
    }

    [Fact]
    public void SettingKeys_Has_Expected_Constants()
    {
        SettingKeys.LogoUrl.Should().Be("System.LogoUrl");
        SettingKeys.FaviconUrl.Should().Be("System.FaviconUrl");
        SettingKeys.SmtpHost.Should().Be("Smtp.Host");
        SettingKeys.SmtpFromEmail.Should().Be("Smtp.FromEmail");
    }

    public void Dispose() => _db.Dispose();
}
