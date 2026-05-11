using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VPCP.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AuditLogs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: true),
                    UserName = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    TenantId = table.Column<int>(type: "int", nullable: true),
                    Action = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    EntityType = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    EntityId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    OldValues = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NewValues = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IpAddress = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UserAgent = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Timestamp = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditLogs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DocxPlaceholders",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FieldName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    DataSource = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    FormatHint = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    IsCollection = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocxPlaceholders", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ErrorLogs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Level = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Message = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ExceptionType = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    StackTrace = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Source = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    StatusCode = table.Column<int>(type: "int", nullable: true),
                    RequestPath = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    RequestMethod = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    QueryString = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UserId = table.Column<int>(type: "int", nullable: true),
                    UserName = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    TenantId = table.Column<int>(type: "int", nullable: true),
                    IpAddress = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UserAgent = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Timestamp = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ErrorLogs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MC_DUAN",
                columns: table => new
                {
                    MADUAN = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TENDUAN = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DIADIEMXD = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    TENHANGMUC = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    MATRAM = table.Column<int>(type: "int", nullable: true),
                    MADA = table.Column<int>(type: "int", nullable: true),
                    ISSYNC = table.Column<bool>(type: "bit", nullable: true),
                    SYSCCHENGE = table.Column<bool>(type: "bit", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MC_DUAN", x => x.MADUAN);
                });

            migrationBuilder.CreateTable(
                name: "MC_LOAIVL",
                columns: table => new
                {
                    MALOAIVL = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TENLOAIVL = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    COPHAIPHUGIA = table.Column<bool>(type: "bit", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MC_LOAIVL", x => x.MALOAIVL);
                });

            migrationBuilder.CreateTable(
                name: "MC_LSDATHANG",
                columns: table => new
                {
                    STT = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MADATHANG = table.Column<int>(type: "int", nullable: true),
                    METKHOIDATHANG = table.Column<float>(type: "real", nullable: true),
                    NGAYDATHANG = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TONGSOPHIEU = table.Column<int>(type: "int", nullable: true),
                    METKHOITICHLUY = table.Column<float>(type: "real", nullable: true),
                    TENKHACHHANG = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    TENDUAN = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DIADIEMXD = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    TENHANGMUC = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DIACHI = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MC_LSDATHANG", x => x.STT);
                });

            migrationBuilder.CreateTable(
                name: "MC_LSLOAIVL",
                columns: table => new
                {
                    MALOAIVL = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TENLOAIVL = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    COPHAIPHUGIA = table.Column<bool>(type: "bit", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MC_LSLOAIVL", x => x.MALOAIVL);
                });

            migrationBuilder.CreateTable(
                name: "MC_LSTHIETBI",
                columns: table => new
                {
                    STT = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TENTHIETBI = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    THOIGIAN = table.Column<DateTime>(type: "datetime2", nullable: true),
                    NHANVIENBAOTRI = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    NHANVIENVANHANH = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    LOAI = table.Column<bool>(type: "bit", nullable: true),
                    GHICHU = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    MATRAM = table.Column<int>(type: "int", nullable: true),
                    STTLSTHIETBI = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MC_LSTHIETBI", x => x.STT);
                });

            migrationBuilder.CreateTable(
                name: "MC_LSVATLIEU",
                columns: table => new
                {
                    STT = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    THOIGIAN = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SOLUONG = table.Column<double>(type: "float", nullable: true),
                    DONGIA = table.Column<double>(type: "float", nullable: true),
                    DONVI = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    TENVL = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    LOAIVL = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    LOAI = table.Column<bool>(type: "bit", nullable: true),
                    MACHITIETNHAP = table.Column<int>(type: "int", nullable: true),
                    MATRAM = table.Column<int>(type: "int", nullable: true),
                    STTLSVATLIEU = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MC_LSVATLIEU", x => x.STT);
                });

            migrationBuilder.CreateTable(
                name: "MC_PHUGIA",
                columns: table => new
                {
                    MAPG = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TENPG = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    ISSYNC = table.Column<bool>(type: "bit", nullable: true),
                    SYSCCHENGE = table.Column<bool>(type: "bit", nullable: true),
                    MATRAM = table.Column<int>(type: "int", nullable: true),
                    MAPHUGIA = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MC_PHUGIA", x => x.MAPG);
                });

            migrationBuilder.CreateTable(
                name: "MC_THONGTINTHIETBI",
                columns: table => new
                {
                    STT = table.Column<int>(type: "int", nullable: false),
                    TENTHIETBI = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    THOIGIANVANHANH = table.Column<int>(type: "int", nullable: true),
                    THOIGIANQUATAI = table.Column<int>(type: "int", nullable: true),
                    DABAOTRI = table.Column<bool>(type: "bit", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MC_THONGTINTHIETBI", x => x.STT);
                });

            migrationBuilder.CreateTable(
                name: "MenuItemConfigs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MenuKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ParentMenuKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Order = table.Column<int>(type: "int", nullable: false),
                    IsHidden = table.Column<bool>(type: "bit", nullable: false),
                    IsGroup = table.Column<bool>(type: "bit", nullable: false),
                    Icon = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DisplayName = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MenuItemConfigs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Permissions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Module = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Permissions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SystemSettings",
                columns: table => new
                {
                    Key = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Value = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SystemSettings", x => x.Key);
                });

            migrationBuilder.CreateTable(
                name: "Tenants",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Code = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LogoUrl = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ContactEmail = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ContactPhone = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Address = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tenants", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TenantTemplates",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<int>(type: "int", nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    StoredName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    FileSizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    UploadedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UploadedByUserId = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantTemplates", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MC_LSTRON",
                columns: table => new
                {
                    STTLSTRON = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MALSTRON = table.Column<int>(type: "int", nullable: false),
                    MATRAM = table.Column<int>(type: "int", nullable: false),
                    BIENSO = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    STTLSDATHANG = table.Column<int>(type: "int", nullable: true),
                    SOPHIEU = table.Column<int>(type: "int", nullable: true),
                    NGAYTRON = table.Column<DateTime>(type: "datetime2", nullable: true),
                    GIOBATDAU = table.Column<DateTime>(type: "datetime2", nullable: true),
                    GIOXONG = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TENMACBETONG = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CUONGDO = table.Column<int>(type: "int", nullable: true),
                    COTLIEUMAX = table.Column<int>(type: "int", nullable: true),
                    DOSUT = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    TENLAIXE = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CUONGDOMAC = table.Column<int>(type: "int", nullable: true),
                    COTLIEUMAXMAC = table.Column<int>(type: "int", nullable: true),
                    DOSUTMAXMAC = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    USERNAME = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    USE_PUM = table.Column<bool>(type: "bit", nullable: true),
                    SOPHIEUTHANG = table.Column<int>(type: "int", nullable: true),
                    GIA_XETRON = table.Column<double>(type: "float", nullable: true),
                    MUC_KM = table.Column<int>(type: "int", nullable: true),
                    GIA_METRON = table.Column<double>(type: "float", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MC_LSTRON", x => x.STTLSTRON);
                    table.ForeignKey(
                        name: "FK_MC_LSTRON_MC_LSDATHANG_STTLSDATHANG",
                        column: x => x.STTLSDATHANG,
                        principalTable: "MC_LSDATHANG",
                        principalColumn: "STT",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MC_LSCUAVL",
                columns: table => new
                {
                    MACUAVL = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MATRAM = table.Column<int>(type: "int", nullable: true),
                    MALOAIVL = table.Column<int>(type: "int", nullable: true),
                    TENCUAVL = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MC_LSCUAVL", x => x.MACUAVL);
                    table.ForeignKey(
                        name: "FK_MC_LSCUAVL_MC_LSLOAIVL_MALOAIVL",
                        column: x => x.MALOAIVL,
                        principalTable: "MC_LSLOAIVL",
                        principalColumn: "MALOAIVL",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AppRoles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    TenantId = table.Column<int>(type: "int", nullable: true),
                    IsSystemRole = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    NormalizedName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppRoles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AppRoles_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AppUsers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    AvatarUrl = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    TenantId = table.Column<int>(type: "int", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastLoginAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PreferredCulture = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UserName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    NormalizedUserName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    NormalizedEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    EmailConfirmed = table.Column<bool>(type: "bit", nullable: false),
                    PasswordHash = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SecurityStamp = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PhoneNumber = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PhoneNumberConfirmed = table.Column<bool>(type: "bit", nullable: false),
                    TwoFactorEnabled = table.Column<bool>(type: "bit", nullable: false),
                    LockoutEnd = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    LockoutEnabled = table.Column<bool>(type: "bit", nullable: false),
                    AccessFailedCount = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppUsers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AppUsers_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Groups",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    TenantId = table.Column<int>(type: "int", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Groups", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Groups_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MC_KHACHHANG",
                columns: table => new
                {
                    MAKH = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MACHUTRAM = table.Column<int>(type: "int", nullable: false),
                    TENKHACHHANG = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    MAKHACHHANG = table.Column<int>(type: "int", nullable: true),
                    MATRAM = table.Column<int>(type: "int", nullable: true),
                    ISSYNC = table.Column<bool>(type: "bit", nullable: true),
                    SYSCCHENGE = table.Column<bool>(type: "bit", nullable: true),
                    DIACHI = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MC_KHACHHANG", x => x.MAKH);
                    table.ForeignKey(
                        name: "FK_MC_KHACHHANG_Tenants_MACHUTRAM",
                        column: x => x.MACHUTRAM,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MC_TRAMTRON",
                columns: table => new
                {
                    MATRAM = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MACHUTRAM = table.Column<int>(type: "int", nullable: true),
                    CONGSUAT = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SDT = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    TENTRAM = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DIADIEM = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    INPHIEUCP = table.Column<bool>(type: "bit", nullable: true),
                    TONTAI = table.Column<bool>(type: "bit", nullable: true),
                    IPMAYTRAM = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    SOTRAM = table.Column<int>(type: "int", nullable: true),
                    DATEINT1 = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DATEINT2 = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DAGHIDATE = table.Column<bool>(type: "bit", nullable: true),
                    KIEUDONGBO = table.Column<int>(type: "int", nullable: true),
                    ISSYNC = table.Column<bool>(type: "bit", nullable: true),
                    STTLSTRON = table.Column<int>(type: "int", nullable: true),
                    STATUS = table.Column<int>(type: "int", nullable: true),
                    STATUS_UPDATED_AT = table.Column<DateTime>(type: "datetime2", nullable: true),
                    KEYSEVER = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    TRAMTRON = table.Column<bool>(type: "bit", nullable: true),
                    DANHMUCMAC = table.Column<bool>(type: "bit", nullable: true),
                    DANHMUCDM = table.Column<bool>(type: "bit", nullable: true),
                    DANHMUCDH = table.Column<bool>(type: "bit", nullable: true),
                    KIEUDONGBOMAC = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MC_TRAMTRON", x => x.MATRAM);
                    table.ForeignKey(
                        name: "FK_MC_TRAMTRON_Tenants_MACHUTRAM",
                        column: x => x.MACHUTRAM,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TenantPermissions",
                columns: table => new
                {
                    TenantId = table.Column<int>(type: "int", nullable: false),
                    PermissionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GrantedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    GrantedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantPermissions", x => new { x.TenantId, x.PermissionId });
                    table.ForeignKey(
                        name: "FK_TenantPermissions_Permissions_PermissionId",
                        column: x => x.PermissionId,
                        principalTable: "Permissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TenantPermissions_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TenantButtonMappings",
                columns: table => new
                {
                    TenantId = table.Column<int>(type: "int", nullable: false),
                    ButtonIndex = table.Column<int>(type: "int", nullable: false),
                    TenantTemplateId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantButtonMappings", x => new { x.TenantId, x.ButtonIndex });
                    table.ForeignKey(
                        name: "FK_TenantButtonMappings_TenantTemplates_TenantTemplateId",
                        column: x => x.TenantTemplateId,
                        principalTable: "TenantTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "MC_LSCHITIETMETRON",
                columns: table => new
                {
                    MACHITIETMETRON = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    STTLSTRON = table.Column<int>(type: "int", nullable: false),
                    M3METRON = table.Column<float>(type: "real", nullable: true),
                    SOTTMETRON = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MC_LSCHITIETMETRON", x => x.MACHITIETMETRON);
                    table.ForeignKey(
                        name: "FK_MC_LSCHITIETMETRON_MC_LSTRON_STTLSTRON",
                        column: x => x.STTLSTRON,
                        principalTable: "MC_LSTRON",
                        principalColumn: "STTLSTRON",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MC_LSTRONLSCUAVL",
                columns: table => new
                {
                    STTLSTRON = table.Column<int>(type: "int", nullable: false),
                    MACUAVL = table.Column<int>(type: "int", nullable: false),
                    SOLUONGTHUCTE = table.Column<float>(type: "real", nullable: true),
                    SOLUONGDM = table.Column<float>(type: "real", nullable: true),
                    DOAM = table.Column<float>(type: "real", nullable: true),
                    DOSOI = table.Column<float>(type: "real", nullable: true),
                    BUSOI = table.Column<float>(type: "real", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MC_LSTRONLSCUAVL", x => new { x.STTLSTRON, x.MACUAVL });
                    table.ForeignKey(
                        name: "FK_MC_LSTRONLSCUAVL_MC_LSCUAVL_MACUAVL",
                        column: x => x.MACUAVL,
                        principalTable: "MC_LSCUAVL",
                        principalColumn: "MACUAVL",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MC_LSTRONLSCUAVL_MC_LSTRON_STTLSTRON",
                        column: x => x.STTLSTRON,
                        principalTable: "MC_LSTRON",
                        principalColumn: "STTLSTRON",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AppRoleClaims",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RoleId = table.Column<int>(type: "int", nullable: false),
                    ClaimType = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ClaimValue = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppRoleClaims", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AppRoleClaims_AppRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "AppRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "RolePermissions",
                columns: table => new
                {
                    RoleId = table.Column<int>(type: "int", nullable: false),
                    PermissionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssignedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RolePermissions", x => new { x.RoleId, x.PermissionId });
                    table.ForeignKey(
                        name: "FK_RolePermissions_AppRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "AppRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_RolePermissions_Permissions_PermissionId",
                        column: x => x.PermissionId,
                        principalTable: "Permissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AppUserClaims",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    ClaimType = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ClaimValue = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppUserClaims", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AppUserClaims_AppUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AppUserLogins",
                columns: table => new
                {
                    LoginProvider = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    ProviderKey = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    ProviderDisplayName = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UserId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppUserLogins", x => new { x.LoginProvider, x.ProviderKey });
                    table.ForeignKey(
                        name: "FK_AppUserLogins_AppUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AppUserRoles",
                columns: table => new
                {
                    UserId = table.Column<int>(type: "int", nullable: false),
                    RoleId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppUserRoles", x => new { x.UserId, x.RoleId });
                    table.ForeignKey(
                        name: "FK_AppUserRoles_AppRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "AppRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AppUserRoles_AppUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AppUserTokens",
                columns: table => new
                {
                    UserId = table.Column<int>(type: "int", nullable: false),
                    LoginProvider = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Value = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppUserTokens", x => new { x.UserId, x.LoginProvider, x.Name });
                    table.ForeignKey(
                        name: "FK_AppUserTokens_AppUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "GroupRoles",
                columns: table => new
                {
                    GroupId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoleId = table.Column<int>(type: "int", nullable: false),
                    AssignedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GroupRoles", x => new { x.GroupId, x.RoleId });
                    table.ForeignKey(
                        name: "FK_GroupRoles_AppRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "AppRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_GroupRoles_Groups_GroupId",
                        column: x => x.GroupId,
                        principalTable: "Groups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "UserGroups",
                columns: table => new
                {
                    UserId = table.Column<int>(type: "int", nullable: false),
                    GroupId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssignedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserGroups", x => new { x.UserId, x.GroupId });
                    table.ForeignKey(
                        name: "FK_UserGroups_AppUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_UserGroups_Groups_GroupId",
                        column: x => x.GroupId,
                        principalTable: "Groups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MC_DATHANG",
                columns: table => new
                {
                    MADATHANG = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MAKH = table.Column<int>(type: "int", nullable: true),
                    METKHOIDATHANG = table.Column<float>(type: "real", nullable: true),
                    NGAYDATHANG = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TONGSOPHIEU = table.Column<int>(type: "int", nullable: true),
                    METKHOITICHLUY = table.Column<float>(type: "real", nullable: true),
                    MADUAN = table.Column<int>(type: "int", nullable: true),
                    MATRAM = table.Column<int>(type: "int", nullable: true),
                    MADH = table.Column<int>(type: "int", nullable: true),
                    ISSYNC = table.Column<bool>(type: "bit", nullable: true),
                    SYSCCHENGE = table.Column<bool>(type: "bit", nullable: true),
                    MAMACBETONG = table.Column<int>(type: "int", nullable: true),
                    HOATDONG = table.Column<bool>(type: "bit", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MC_DATHANG", x => x.MADATHANG);
                    table.ForeignKey(
                        name: "FK_MC_DATHANG_MC_DUAN_MADUAN",
                        column: x => x.MADUAN,
                        principalTable: "MC_DUAN",
                        principalColumn: "MADUAN",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MC_DATHANG_MC_KHACHHANG_MAKH",
                        column: x => x.MAKH,
                        principalTable: "MC_KHACHHANG",
                        principalColumn: "MAKH",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MC_CUAVL",
                columns: table => new
                {
                    MACUAVL = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    STTCUAVL = table.Column<int>(type: "int", nullable: false),
                    MATRAM = table.Column<int>(type: "int", nullable: false),
                    MALOAIVL = table.Column<int>(type: "int", nullable: true),
                    TENCUAVL = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    HESOCHUYEN = table.Column<double>(type: "float", nullable: true),
                    DONVITINH = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MC_CUAVL", x => x.MACUAVL);
                    table.ForeignKey(
                        name: "FK_MC_CUAVL_MC_LOAIVL_MALOAIVL",
                        column: x => x.MALOAIVL,
                        principalTable: "MC_LOAIVL",
                        principalColumn: "MALOAIVL",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MC_CUAVL_MC_TRAMTRON_MATRAM",
                        column: x => x.MATRAM,
                        principalTable: "MC_TRAMTRON",
                        principalColumn: "MATRAM",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MC_MACBETONG",
                columns: table => new
                {
                    MAMACBETONG = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MATRAM = table.Column<int>(type: "int", nullable: false),
                    TENMACBETONG = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CUONGDO = table.Column<int>(type: "int", nullable: true),
                    COTLIEUMAX = table.Column<int>(type: "int", nullable: true),
                    DOSUT = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    MAMACBT = table.Column<int>(type: "int", nullable: true),
                    ISSYNC = table.Column<bool>(type: "bit", nullable: true),
                    SYSCCHENGE = table.Column<bool>(type: "bit", nullable: true),
                    DONGIA = table.Column<double>(type: "float", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MC_MACBETONG", x => x.MAMACBETONG);
                    table.ForeignKey(
                        name: "FK_MC_MACBETONG_MC_TRAMTRON_MATRAM",
                        column: x => x.MATRAM,
                        principalTable: "MC_TRAMTRON",
                        principalColumn: "MATRAM",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MC_XE",
                columns: table => new
                {
                    MAXE = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MATRAM = table.Column<int>(type: "int", nullable: true),
                    MACHUTRAM = table.Column<int>(type: "int", nullable: true),
                    BIENSO = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    TENLAIXE = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    MABX = table.Column<int>(type: "int", nullable: true),
                    ISSYNC = table.Column<bool>(type: "bit", nullable: true),
                    SYSCCHENGE = table.Column<bool>(type: "bit", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MC_XE", x => x.MAXE);
                    table.ForeignKey(
                        name: "FK_MC_XE_MC_TRAMTRON_MATRAM",
                        column: x => x.MATRAM,
                        principalTable: "MC_TRAMTRON",
                        principalColumn: "MATRAM",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MC_XE_Tenants_MACHUTRAM",
                        column: x => x.MACHUTRAM,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MC_LSCHITIETMETRONLSCUAVL",
                columns: table => new
                {
                    MACHITIETMETRON = table.Column<int>(type: "int", nullable: false),
                    MACUAVL = table.Column<int>(type: "int", nullable: false),
                    SOLUONG = table.Column<float>(type: "real", nullable: true),
                    SOLUONGT = table.Column<float>(type: "real", nullable: true),
                    SOLUONGCP = table.Column<float>(type: "real", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MC_LSCHITIETMETRONLSCUAVL", x => new { x.MACHITIETMETRON, x.MACUAVL });
                    table.ForeignKey(
                        name: "FK_MC_LSCHITIETMETRONLSCUAVL_MC_LSCHITIETMETRON_MACHITIETMETRON",
                        column: x => x.MACHITIETMETRON,
                        principalTable: "MC_LSCHITIETMETRON",
                        principalColumn: "MACHITIETMETRON",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MC_LSCHITIETMETRONLSCUAVL_MC_LSCUAVL_MACUAVL",
                        column: x => x.MACUAVL,
                        principalTable: "MC_LSCUAVL",
                        principalColumn: "MACUAVL",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MC_DATHANGTRAMTRON",
                columns: table => new
                {
                    MATRAM = table.Column<int>(type: "int", nullable: false),
                    MADATHANG = table.Column<int>(type: "int", nullable: false),
                    SOLUONG = table.Column<float>(type: "real", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MC_DATHANGTRAMTRON", x => new { x.MATRAM, x.MADATHANG });
                    table.ForeignKey(
                        name: "FK_MC_DATHANGTRAMTRON_MC_DATHANG_MADATHANG",
                        column: x => x.MADATHANG,
                        principalTable: "MC_DATHANG",
                        principalColumn: "MADATHANG",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MC_DATHANGTRAMTRON_MC_TRAMTRON_MATRAM",
                        column: x => x.MATRAM,
                        principalTable: "MC_TRAMTRON",
                        principalColumn: "MATRAM",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MC_SOLUONGVL",
                columns: table => new
                {
                    MAMACBETONG = table.Column<int>(type: "int", nullable: false),
                    MACUAVL = table.Column<int>(type: "int", nullable: false),
                    SOLUONG = table.Column<float>(type: "real", nullable: true),
                    TENCUAVL = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    MALOAIPG = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MC_SOLUONGVL", x => new { x.MAMACBETONG, x.MACUAVL });
                    table.ForeignKey(
                        name: "FK_MC_SOLUONGVL_MC_CUAVL_MACUAVL",
                        column: x => x.MACUAVL,
                        principalTable: "MC_CUAVL",
                        principalColumn: "MACUAVL",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MC_SOLUONGVL_MC_MACBETONG_MAMACBETONG",
                        column: x => x.MAMACBETONG,
                        principalTable: "MC_MACBETONG",
                        principalColumn: "MAMACBETONG",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AppRoleClaims_RoleId",
                table: "AppRoleClaims",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "IX_AppRoles_TenantId",
                table: "AppRoles",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "RoleNameIndex",
                table: "AppRoles",
                column: "NormalizedName",
                unique: true,
                filter: "[NormalizedName] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AppUserClaims_UserId",
                table: "AppUserClaims",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AppUserLogins_UserId",
                table: "AppUserLogins",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AppUserRoles_RoleId",
                table: "AppUserRoles",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "EmailIndex",
                table: "AppUsers",
                column: "NormalizedEmail");

            migrationBuilder.CreateIndex(
                name: "IX_AppUsers_TenantId",
                table: "AppUsers",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "UserNameIndex",
                table: "AppUsers",
                column: "NormalizedUserName",
                unique: true,
                filter: "[NormalizedUserName] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_TenantId",
                table: "AuditLogs",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_Timestamp",
                table: "AuditLogs",
                column: "Timestamp");

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_UserId",
                table: "AuditLogs",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_DocxPlaceholders_FieldName",
                table: "DocxPlaceholders",
                column: "FieldName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ErrorLogs_Level",
                table: "ErrorLogs",
                column: "Level");

            migrationBuilder.CreateIndex(
                name: "IX_ErrorLogs_StatusCode",
                table: "ErrorLogs",
                column: "StatusCode");

            migrationBuilder.CreateIndex(
                name: "IX_ErrorLogs_Timestamp",
                table: "ErrorLogs",
                column: "Timestamp");

            migrationBuilder.CreateIndex(
                name: "IX_GroupRoles_RoleId",
                table: "GroupRoles",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "IX_Groups_TenantId",
                table: "Groups",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_MC_CUAVL_MALOAIVL",
                table: "MC_CUAVL",
                column: "MALOAIVL");

            migrationBuilder.CreateIndex(
                name: "IX_MC_CUAVL_MATRAM",
                table: "MC_CUAVL",
                column: "MATRAM");

            migrationBuilder.CreateIndex(
                name: "IX_MC_DATHANG_MADUAN",
                table: "MC_DATHANG",
                column: "MADUAN");

            migrationBuilder.CreateIndex(
                name: "IX_MC_DATHANG_MAKH",
                table: "MC_DATHANG",
                column: "MAKH");

            migrationBuilder.CreateIndex(
                name: "IX_MC_DATHANGTRAMTRON_MADATHANG",
                table: "MC_DATHANGTRAMTRON",
                column: "MADATHANG");

            migrationBuilder.CreateIndex(
                name: "IX_MC_KHACHHANG_MACHUTRAM",
                table: "MC_KHACHHANG",
                column: "MACHUTRAM");

            migrationBuilder.CreateIndex(
                name: "IX_MC_LSCHITIETMETRON_STTLSTRON",
                table: "MC_LSCHITIETMETRON",
                column: "STTLSTRON");

            migrationBuilder.CreateIndex(
                name: "IX_MC_LSCHITIETMETRONLSCUAVL_MACUAVL",
                table: "MC_LSCHITIETMETRONLSCUAVL",
                column: "MACUAVL");

            migrationBuilder.CreateIndex(
                name: "IX_MC_LSCUAVL_MALOAIVL",
                table: "MC_LSCUAVL",
                column: "MALOAIVL");

            migrationBuilder.CreateIndex(
                name: "IX_MC_LSTRON_STTLSDATHANG",
                table: "MC_LSTRON",
                column: "STTLSDATHANG");

            migrationBuilder.CreateIndex(
                name: "IX_MC_LSTRONLSCUAVL_MACUAVL",
                table: "MC_LSTRONLSCUAVL",
                column: "MACUAVL");

            migrationBuilder.CreateIndex(
                name: "IX_MC_MACBETONG_MATRAM",
                table: "MC_MACBETONG",
                column: "MATRAM");

            migrationBuilder.CreateIndex(
                name: "IX_MC_SOLUONGVL_MACUAVL",
                table: "MC_SOLUONGVL",
                column: "MACUAVL");

            migrationBuilder.CreateIndex(
                name: "IX_MC_TRAMTRON_MACHUTRAM",
                table: "MC_TRAMTRON",
                column: "MACHUTRAM");

            migrationBuilder.CreateIndex(
                name: "IX_MC_XE_MACHUTRAM",
                table: "MC_XE",
                column: "MACHUTRAM");

            migrationBuilder.CreateIndex(
                name: "IX_MC_XE_MATRAM",
                table: "MC_XE",
                column: "MATRAM");

            migrationBuilder.CreateIndex(
                name: "IX_MenuItemConfigs_MenuKey",
                table: "MenuItemConfigs",
                column: "MenuKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Permissions_Code",
                table: "Permissions",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RolePermissions_PermissionId",
                table: "RolePermissions",
                column: "PermissionId");

            migrationBuilder.CreateIndex(
                name: "IX_TenantButtonMappings_TenantTemplateId",
                table: "TenantButtonMappings",
                column: "TenantTemplateId");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPermissions_PermissionId",
                table: "TenantPermissions",
                column: "PermissionId");

            migrationBuilder.CreateIndex(
                name: "IX_Tenants_Code",
                table: "Tenants",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantTemplates_TenantId",
                table: "TenantTemplates",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_UserGroups_GroupId",
                table: "UserGroups",
                column: "GroupId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AppRoleClaims");

            migrationBuilder.DropTable(
                name: "AppUserClaims");

            migrationBuilder.DropTable(
                name: "AppUserLogins");

            migrationBuilder.DropTable(
                name: "AppUserRoles");

            migrationBuilder.DropTable(
                name: "AppUserTokens");

            migrationBuilder.DropTable(
                name: "AuditLogs");

            migrationBuilder.DropTable(
                name: "DocxPlaceholders");

            migrationBuilder.DropTable(
                name: "ErrorLogs");

            migrationBuilder.DropTable(
                name: "GroupRoles");

            migrationBuilder.DropTable(
                name: "MC_DATHANGTRAMTRON");

            migrationBuilder.DropTable(
                name: "MC_LSCHITIETMETRONLSCUAVL");

            migrationBuilder.DropTable(
                name: "MC_LSTHIETBI");

            migrationBuilder.DropTable(
                name: "MC_LSTRONLSCUAVL");

            migrationBuilder.DropTable(
                name: "MC_LSVATLIEU");

            migrationBuilder.DropTable(
                name: "MC_PHUGIA");

            migrationBuilder.DropTable(
                name: "MC_SOLUONGVL");

            migrationBuilder.DropTable(
                name: "MC_THONGTINTHIETBI");

            migrationBuilder.DropTable(
                name: "MC_XE");

            migrationBuilder.DropTable(
                name: "MenuItemConfigs");

            migrationBuilder.DropTable(
                name: "RolePermissions");

            migrationBuilder.DropTable(
                name: "SystemSettings");

            migrationBuilder.DropTable(
                name: "TenantButtonMappings");

            migrationBuilder.DropTable(
                name: "TenantPermissions");

            migrationBuilder.DropTable(
                name: "UserGroups");

            migrationBuilder.DropTable(
                name: "MC_DATHANG");

            migrationBuilder.DropTable(
                name: "MC_LSCHITIETMETRON");

            migrationBuilder.DropTable(
                name: "MC_LSCUAVL");

            migrationBuilder.DropTable(
                name: "MC_CUAVL");

            migrationBuilder.DropTable(
                name: "MC_MACBETONG");

            migrationBuilder.DropTable(
                name: "AppRoles");

            migrationBuilder.DropTable(
                name: "TenantTemplates");

            migrationBuilder.DropTable(
                name: "Permissions");

            migrationBuilder.DropTable(
                name: "AppUsers");

            migrationBuilder.DropTable(
                name: "Groups");

            migrationBuilder.DropTable(
                name: "MC_DUAN");

            migrationBuilder.DropTable(
                name: "MC_KHACHHANG");

            migrationBuilder.DropTable(
                name: "MC_LSTRON");

            migrationBuilder.DropTable(
                name: "MC_LSLOAIVL");

            migrationBuilder.DropTable(
                name: "MC_LOAIVL");

            migrationBuilder.DropTable(
                name: "MC_TRAMTRON");

            migrationBuilder.DropTable(
                name: "MC_LSDATHANG");

            migrationBuilder.DropTable(
                name: "Tenants");
        }
    }
}
