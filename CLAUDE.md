# CLAUDE.md — VPCP Project Guide

Multi-tenant ASP.NET Core MVC 9 portal. Forked from CIE codebase — new project, clean DB, new repo.

## Quick Context

- **Stack:** .NET 9, ASP.NET Core MVC 9, EF Core 8 (SQL Server), Identity 8, Serilog, ClosedXML, MiniWord, QuestPDF, SixLabors.ImageSharp, Tabler UI (CDN), jQuery 3.7.1.
- **Projects:** `VPCP.Core` (domain) → `VPCP.Infrastructure` (persistence + auth + middleware) → `VPCP.Web` (controllers + views + composition). `VPCP.Tests` xUnit.
- **Data:** Single `AppDbContext` with Identity-based portal schema + legacy `MC_*` tables (read-only, synced 1-way from stations).
- **Deploy:** GitHub Actions → self-hosted Windows runner → IIS via `robocopy /MIR`.
- **Language:** Vietnamese primary. English UI support (user-level setting).

## Working with This Codebase

### Invariants (DO NOT break)

- **Multi-tenant:** Every tenant-scoped query filters explicitly by `_tenantContext.TenantId` (no global EF query filters for tenancy). Global filters are used only for soft-delete `IsDeleted`.
- **Authorization:** Every controller action needs `[HasPermission("Module.Action")]`. New permissions go in `VPCP.Core/Constants/PermissionCodes.cs` with correct `SystemOnly[]` / `TenantAssignable[]` classification AND seed row in `VPCP.Infrastructure/Data/DbSeeder.cs`.
- **Audit:** Every significant write calls `IAuditService.LogAsync`. Add new action strings to `VPCP.Core/Constants/AuditActions.cs` + `All[]` filter array.
- **Legacy `MC_*` / `LS_*` tables:** Portal NEVER writes — data is synced 1-way from batching stations. Don't add write paths to these POCOs.
- **Middleware order in `Program.cs` is load-bearing.**

### Conventions

- Controllers live flat in `VPCP.Web/Controllers/` (no areas/subfolders). Views in `VPCP.Web/Views/<Controller>/`.
- New entities: POCO → `VPCP.Core/Entities/` (use `BaseEntity` for Guid PK or `BaseEntityInt` for int). Register in `AppDbContext` + generate migration in `VPCP.Infrastructure/Migrations/`.
- Services: interface in `VPCP.Core/Interfaces/`, impl in `VPCP.Infrastructure/Services/` (or `VPCP.Web/Services/` if web-only). Register in `VPCP.Infrastructure/DependencyInjection.cs` or `Program.cs`.
- Tests: unit tests in `VPCP.Tests/Unit/` (use `TestDbFactory` for in-memory EF).

### Commands

- **Run:** `dotnet run --project VPCP.Web` (dev server `http://localhost:5284`).
- **Migrate DB:** `dotnet run --project VPCP.Web -- --migrate`.
- **Seed:** `dotnet run --project VPCP.Web -- --seed` (permissions + demo tenant + demo data).
- **Full init:** `dotnet run --project VPCP.Web -- --dbinit` (migrate + seed + fixup).
- **Unit tests:** `dotnet test VPCP.Tests/VPCP.Tests.csproj`.

## Known Issues

- `Microsoft.EntityFrameworkCore.*` packages are 8.0.* while target framework is `net9.0` — intentional, working at time of writing.
