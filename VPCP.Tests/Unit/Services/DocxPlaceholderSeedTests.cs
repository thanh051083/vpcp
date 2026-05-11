using VPCP.Infrastructure.Data;
using VPCP.Tests.Helpers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace VPCP.Tests.Unit.Services;

public class DocxPlaceholderSeedTests : IDisposable
{
    private readonly TestDbFactory _db;

    public DocxPlaceholderSeedTests()
    {
        _db = new TestDbFactory();
    }

    [Fact]
    public async Task Seed_Creates32Rows()
    {
        await DbSeeder.SeedDocxPlaceholdersAsync(_db.Context, NullLogger.Instance);

        var count = await _db.Context.DocxPlaceholders.CountAsync();
        Assert.Equal(32, count);
    }

    [Fact]
    public async Task Seed_IsIdempotent()
    {
        await DbSeeder.SeedDocxPlaceholdersAsync(_db.Context, NullLogger.Instance);
        await DbSeeder.SeedDocxPlaceholdersAsync(_db.Context, NullLogger.Instance); // second call

        var count = await _db.Context.DocxPlaceholders.CountAsync();
        Assert.Equal(32, count);
    }

    [Fact]
    public async Task Seed_AllScalarFieldNamesAreUnique()
    {
        await DbSeeder.SeedDocxPlaceholdersAsync(_db.Context, NullLogger.Instance);

        var names = await _db.Context.DocxPlaceholders.Select(p => p.FieldName).ToListAsync();
        Assert.Equal(names.Count, names.Distinct().Count());
    }

    [Fact]
    public async Task Seed_Has28ScalarAnd4CollectionFields()
    {
        await DbSeeder.SeedDocxPlaceholdersAsync(_db.Context, NullLogger.Instance);

        var scalarCount = await _db.Context.DocxPlaceholders.CountAsync(p => !p.IsCollection);
        var collectionCount = await _db.Context.DocxPlaceholders.CountAsync(p => p.IsCollection);
        Assert.Equal(28, scalarCount);
        Assert.Equal(4, collectionCount);
    }

    public void Dispose() => _db.Dispose();
}
