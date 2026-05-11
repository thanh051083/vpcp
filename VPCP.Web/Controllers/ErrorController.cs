using System.Data.Common;
using System.Net.Sockets;
using VPCP.Core.Interfaces;
using VPCP.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace VPCP.Web.Controllers;

/// <summary>
/// Handles all unhandled exceptions and HTTP error status codes.
/// Classifies exceptions into user-friendly error categories with
/// Vietnamese descriptions and actionable suggestions.
///
/// IMPORTANT: This controller must be maximally resilient. It runs during error
/// re-execution when the normal pipeline has already failed. Any dependency
/// that could throw (DB, session, tenant resolution) must be wrapped in try/catch.
/// The view uses _ErrorLayout.cshtml which has ZERO DI/DB dependencies.
/// </summary>
[AllowAnonymous]
[IgnoreAntiforgeryToken]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public class ErrorController : Controller
{
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<ErrorController> _logger;

    public ErrorController(IWebHostEnvironment env, ILogger<ErrorController> logger)
    {
        _env = env;
        _logger = logger;
    }

    /// <summary>
    /// Main error handler — invoked by UseExceptionHandler("/Error/Handle").
    /// Extracts the exception from IExceptionHandlerPathFeature, classifies it,
    /// and renders a user-friendly error page.
    /// </summary>
    [Route("/Error/Handle")]
    public IActionResult Handle()
    {
        var exceptionFeature = HttpContext.Features.Get<IExceptionHandlerPathFeature>();
        var exception = exceptionFeature?.Error;
        var path = exceptionFeature?.Path;

        var model = ClassifyException(exception, path);

        // Show technical details in Development or to SuperAdmin
        var isSuperAdmin = false;
        try
        {
            var tenantContext = HttpContext.RequestServices.GetService<ITenantContext>();
            isSuperAdmin = tenantContext?.IsSuperAdmin ?? false;
        }
        catch { /* tenant resolution may fail during error handling — safe to ignore */ }

        model.ShowTechnicalDetails = _env.IsDevelopment() || isSuperAdmin;

        Response.StatusCode = model.StatusCode > 0 ? model.StatusCode : 500;
        return View("Error", model);
    }

    /// <summary>
    /// HTTP status code handler — invoked by UseStatusCodePagesWithReExecute("/Error/Status/{0}").
    /// Handles 404, 403, etc. without an exception.
    /// </summary>
    [Route("/Error/Status/{statusCode:int}")]
    public IActionResult Status(int statusCode)
    {
        var model = ClassifyStatusCode(statusCode);

        var isSuperAdmin = false;
        try
        {
            var tenantContext = HttpContext.RequestServices.GetService<ITenantContext>();
            isSuperAdmin = tenantContext?.IsSuperAdmin ?? false;
        }
        catch { }

        model.ShowTechnicalDetails = _env.IsDevelopment() || isSuperAdmin;
        model.RequestId = System.Diagnostics.Activity.Current?.Id ?? HttpContext.TraceIdentifier;

        Response.StatusCode = statusCode;
        return View("Error", model);
    }

    // ── Exception classification ──

    private ErrorViewModel ClassifyException(Exception? exception, string? path)
    {
        var model = new ErrorViewModel
        {
            RequestId = System.Diagnostics.Activity.Current?.Id ?? HttpContext.TraceIdentifier,
            StatusCode = 500,
            Timestamp = DateTime.Now
        };

        if (exception == null)
        {
            model.Title = "Lỗi không xác định";
            model.Description = "Đã xảy ra lỗi nhưng không có thông tin chi tiết.";
            model.Icon = "ti-alert-triangle";
            model.IconColor = "var(--tblr-warning)";
            model.Category = "unknown";
            model.Suggestions = new List<string>
            {
                "Thử tải lại trang",
                "Quay về trang chủ và thử lại"
            };
            return model;
        }

        // Unwrap AggregateException
        var ex = exception is AggregateException agg ? agg.InnerException ?? exception : exception;

        // Technical details (only shown conditionally in the view)
        model.ExceptionType = ex.GetType().FullName;
        model.TechnicalDetail = ex.Message;
        model.Message = ex.Message;

        // ── Classify by exception type ──

        if (IsDbConnectionError(ex))
        {
            model.Title = "Không thể kết nối cơ sở dữ liệu";
            model.Description = "Hệ thống không thể kết nối đến máy chủ cơ sở dữ liệu. "
                + "Điều này thường xảy ra khi máy chủ SQL Server đang tắt, mạng nội bộ bị gián đoạn, "
                + "hoặc thông tin kết nối không chính xác.";
            model.Icon = "ti-database-off";
            model.IconColor = "var(--tblr-danger)";
            model.Category = "database";
            model.Suggestions = new List<string>
            {
                "Kiểm tra máy chủ SQL Server có đang hoạt động không",
                "Kiểm tra kết nối mạng giữa web server và database server",
                "Thử tải lại trang sau 30 giây",
                "Liên hệ bộ phận IT nếu lỗi vẫn tiếp tục"
            };
        }
        else if (IsDbTimeoutError(ex))
        {
            model.Title = "Hết thời gian chờ cơ sở dữ liệu";
            model.Description = "Truy vấn cơ sở dữ liệu mất quá lâu và bị hết thời gian chờ. "
                + "Điều này có thể xảy ra khi hệ thống đang xử lý nhiều dữ liệu hoặc máy chủ đang quá tải.";
            model.Icon = "ti-clock-off";
            model.IconColor = "var(--tblr-orange)";
            model.Category = "database";
            model.Suggestions = new List<string>
            {
                "Thử lại sau vài phút",
                "Giảm bớt phạm vi tìm kiếm/lọc dữ liệu nếu có thể",
                "Liên hệ quản trị viên nếu lỗi xảy ra thường xuyên"
            };
        }
        else if (IsNetworkError(ex))
        {
            model.Title = "Lỗi kết nối mạng";
            model.Description = "Hệ thống không thể kết nối đến một dịch vụ bên ngoài. "
                + "Kiểm tra kết nối mạng hoặc tường lửa.";
            model.Icon = "ti-wifi-off";
            model.IconColor = "var(--tblr-danger)";
            model.Category = "network";
            model.Suggestions = new List<string>
            {
                "Kiểm tra kết nối mạng của bạn",
                "Thử tải lại trang",
                "Liên hệ bộ phận IT nếu sự cố kéo dài"
            };
        }
        else if (ex is UnauthorizedAccessException || ex is Microsoft.AspNetCore.Http.BadHttpRequestException badReq && badReq.StatusCode == 401)
        {
            model.StatusCode = 401;
            model.Title = "Phiên đăng nhập đã hết hạn";
            model.Description = "Phiên làm việc của bạn đã hết hạn hoặc bạn chưa đăng nhập. "
                + "Vui lòng đăng nhập lại để tiếp tục.";
            model.Icon = "ti-lock";
            model.IconColor = "var(--tblr-yellow)";
            model.Category = "auth";
            model.Suggestions = new List<string>
            {
                "Đăng nhập lại",
                "Kiểm tra xem tài khoản có bị khóa không"
            };
        }
        else if (ex is InvalidOperationException ioe && ioe.Message.Contains("session", StringComparison.OrdinalIgnoreCase))
        {
            model.Title = "Phiên làm việc không hợp lệ";
            model.Description = "Phiên làm việc hiện tại gặp sự cố. Vui lòng đăng nhập lại.";
            model.Icon = "ti-lock-question";
            model.IconColor = "var(--tblr-yellow)";
            model.Category = "auth";
            model.Suggestions = new List<string>
            {
                "Xóa cache trình duyệt và đăng nhập lại",
                "Thử dùng trình duyệt ẩn danh (Incognito)"
            };
        }
        else if (ex is TaskCanceledException || ex is OperationCanceledException)
        {
            model.Title = "Yêu cầu bị hủy";
            model.Description = "Yêu cầu đã bị hủy, có thể do bạn chuyển trang trước khi xử lý xong "
                + "hoặc hệ thống mất quá lâu để phản hồi.";
            model.Icon = "ti-player-stop";
            model.IconColor = "var(--tblr-muted)";
            model.Category = "cancelled";
            model.Suggestions = new List<string>
            {
                "Thử lại thao tác vừa rồi",
                "Nếu trang tải chậm, hãy đợi thêm vài giây"
            };
        }
        else if (ex is OutOfMemoryException)
        {
            model.Title = "Hệ thống quá tải";
            model.Description = "Máy chủ đang sử dụng quá nhiều bộ nhớ. Điều này có thể xảy ra khi "
                + "xử lý báo cáo lớn hoặc nhiều người dùng cùng lúc.";
            model.Icon = "ti-cpu";
            model.IconColor = "var(--tblr-danger)";
            model.Category = "server";
            model.Suggestions = new List<string>
            {
                "Thử lại sau vài phút",
                "Giảm phạm vi dữ liệu (ví dụ: khoảng thời gian ngắn hơn)",
                "Liên hệ quản trị viên"
            };
        }
        else if (ex is IOException)
        {
            model.Title = "Lỗi đọc/ghi dữ liệu";
            model.Description = "Hệ thống gặp sự cố khi đọc hoặc ghi tệp tin. "
                + "Có thể do ổ đĩa đầy hoặc quyền truy cập bị hạn chế.";
            model.Icon = "ti-file-alert";
            model.IconColor = "var(--tblr-orange)";
            model.Category = "server";
            model.Suggestions = new List<string>
            {
                "Thử lại thao tác",
                "Liên hệ quản trị viên nếu lỗi lặp lại"
            };
        }
        else
        {
            // Generic / unclassified exception
            model.Title = "Đã xảy ra lỗi hệ thống";
            model.Description = "Hệ thống gặp lỗi không mong muốn khi xử lý yêu cầu của bạn. "
                + "Lỗi đã được ghi nhận và sẽ được xem xét.";
            model.Icon = "ti-alert-triangle";
            model.IconColor = "var(--tblr-warning)";
            model.Category = "unknown";
            model.Suggestions = new List<string>
            {
                "Thử tải lại trang",
                "Quay về trang chủ và thử lại",
                "Liên hệ quản trị viên nếu lỗi lặp lại"
            };
        }

        return model;
    }

    private ErrorViewModel ClassifyStatusCode(int statusCode)
    {
        return statusCode switch
        {
            404 => new ErrorViewModel
            {
                StatusCode = 404,
                Title = "Không tìm thấy trang",
                Description = "Trang bạn yêu cầu không tồn tại hoặc đã được di chuyển.",
                Icon = "ti-file-unknown",
                IconColor = "var(--tblr-muted)",
                Category = "notfound",
                Suggestions = new List<string>
                {
                    "Kiểm tra lại đường dẫn URL",
                    "Quay về trang chủ",
                    "Sử dụng thanh điều hướng bên trái để tìm trang cần truy cập"
                }
            },
            403 => new ErrorViewModel
            {
                StatusCode = 403,
                Title = "Truy cập bị từ chối",
                Description = "Bạn không có quyền truy cập trang này. "
                    + "Liên hệ quản trị viên nếu bạn cần được cấp quyền.",
                Icon = "ti-lock-off",
                IconColor = "var(--tblr-danger)",
                Category = "auth",
                Suggestions = new List<string>
                {
                    "Kiểm tra bạn đã đăng nhập đúng tài khoản",
                    "Liên hệ quản trị viên để được cấp quyền",
                    "Quay về trang chủ"
                }
            },
            401 => new ErrorViewModel
            {
                StatusCode = 401,
                Title = "Chưa đăng nhập",
                Description = "Bạn cần đăng nhập để truy cập trang này.",
                Icon = "ti-login",
                IconColor = "var(--tblr-yellow)",
                Category = "auth",
                Suggestions = new List<string>
                {
                    "Đăng nhập lại",
                    "Phiên làm việc có thể đã hết hạn"
                }
            },
            408 => new ErrorViewModel
            {
                StatusCode = 408,
                Title = "Hết thời gian chờ",
                Description = "Yêu cầu mất quá lâu để xử lý. Hãy thử lại.",
                Icon = "ti-clock-off",
                IconColor = "var(--tblr-orange)",
                Category = "network",
                Suggestions = new List<string>
                {
                    "Thử tải lại trang",
                    "Kiểm tra kết nối mạng"
                }
            },
            429 => new ErrorViewModel
            {
                StatusCode = 429,
                Title = "Quá nhiều yêu cầu",
                Description = "Bạn đã gửi quá nhiều yêu cầu trong thời gian ngắn. Vui lòng chờ một chút.",
                Icon = "ti-hand-stop",
                IconColor = "var(--tblr-orange)",
                Category = "server",
                Suggestions = new List<string>
                {
                    "Chờ 30 giây rồi thử lại",
                    "Tránh nhấn nút nhiều lần liên tiếp"
                }
            },
            502 or 503 => new ErrorViewModel
            {
                StatusCode = statusCode,
                Title = "Hệ thống đang bảo trì",
                Description = "Hệ thống hiện không khả dụng, có thể đang trong quá trình bảo trì hoặc nâng cấp.",
                Icon = "ti-settings-cog",
                IconColor = "var(--tblr-muted)",
                Category = "server",
                Suggestions = new List<string>
                {
                    "Thử lại sau vài phút",
                    "Liên hệ bộ phận IT nếu sự cố kéo dài"
                }
            },
            _ => new ErrorViewModel
            {
                StatusCode = statusCode,
                Title = $"Lỗi {statusCode}",
                Description = "Đã xảy ra lỗi khi xử lý yêu cầu của bạn.",
                Icon = "ti-alert-triangle",
                IconColor = "var(--tblr-warning)",
                Category = "unknown",
                Suggestions = new List<string>
                {
                    "Thử tải lại trang",
                    "Quay về trang chủ"
                }
            }
        };
    }

    // ── Exception type detection helpers ──

    /// <summary>
    /// Detects database connection failures — walks the full inner exception chain.
    /// Covers: SqlException (network/login), DbException, SocketException to DB port, etc.
    /// </summary>
    private static bool IsDbConnectionError(Exception ex)
    {
        var current = ex;
        while (current != null)
        {
            var typeName = current.GetType().FullName ?? "";
            var msg = current.Message ?? "";

            // Microsoft.Data.SqlClient.SqlException with network-related errors
            if (typeName.Contains("SqlException", StringComparison.OrdinalIgnoreCase))
            {
                if (msg.Contains("network-related", StringComparison.OrdinalIgnoreCase)
                    || msg.Contains("connection was forcibly closed", StringComparison.OrdinalIgnoreCase)
                    || msg.Contains("server was not found", StringComparison.OrdinalIgnoreCase)
                    || msg.Contains("login failed", StringComparison.OrdinalIgnoreCase)
                    || msg.Contains("Cannot open database", StringComparison.OrdinalIgnoreCase)
                    || msg.Contains("not accessible", StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            // Generic DbException with connection keywords
            if (current is DbException && msg.Contains("connect", StringComparison.OrdinalIgnoreCase))
                return true;

            // Socket-level failure (inner exception of SqlException)
            if (current is SocketException)
                return true;

            // EF Core's "An exception occurred while iterating" wrapping a SQL error
            if (typeName.Contains("RetryLimitExceededException", StringComparison.OrdinalIgnoreCase))
                return true;

            // InvalidOperationException from connection pool exhaustion
            if (current is InvalidOperationException
                && (msg.Contains("connection pool", StringComparison.OrdinalIgnoreCase)
                    || msg.Contains("timeout expired", StringComparison.OrdinalIgnoreCase)
                    || msg.Contains("connection string", StringComparison.OrdinalIgnoreCase)))
                return true;

            current = current.InnerException;
        }
        return false;
    }

    /// <summary>
    /// Detects database timeout errors (query took too long).
    /// </summary>
    private static bool IsDbTimeoutError(Exception ex)
    {
        var current = ex;
        while (current != null)
        {
            var typeName = current.GetType().FullName ?? "";
            var msg = current.Message ?? "";

            if (typeName.Contains("SqlException", StringComparison.OrdinalIgnoreCase)
                && (msg.Contains("Timeout expired", StringComparison.OrdinalIgnoreCase)
                    || msg.Contains("execution timeout", StringComparison.OrdinalIgnoreCase)))
                return true;

            if (current is TimeoutException)
                return true;

            current = current.InnerException;
        }
        return false;
    }

    /// <summary>
    /// Detects non-DB network failures (HTTP calls, external APIs).
    /// </summary>
    private static bool IsNetworkError(Exception ex)
    {
        var current = ex;
        while (current != null)
        {
            if (current is HttpRequestException)
                return true;
            if (current is SocketException se && !IsDbConnectionError(ex))
                return true;

            current = current.InnerException;
        }
        return false;
    }
}
