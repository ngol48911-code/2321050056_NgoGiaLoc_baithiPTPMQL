using System.Globalization;
using System.Text;
using System.Text.Json;
using _2321050056_NgoGiaLoc_baithiPTPMQL.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Core.Infrastructure;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace _2321050056_NgoGiaLoc_baithiPTPMQL.Controllers;

[AutoValidateAntiforgeryToken]
[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
[CrudResponse]
public abstract class CrudController : Controller
{
    protected static JsonResult Success(string message, object? data = null, int statusCode = StatusCodes.Status200OK)
        => new(new { success = true, message, data }) { StatusCode = statusCode };

    protected static JsonResult Failure(int statusCode, string message, Dictionary<string, string[]>? errors = null)
        => new(new { success = false, message, errors }) { StatusCode = statusCode };

    protected static JsonResult Missing() => Failure(StatusCodes.Status404NotFound, "Không tìm thấy bản ghi.");

    protected static JsonResult InvalidFields(Dictionary<string, string[]> errors)
        => Failure(StatusCodes.Status400BadRequest, "Vui lòng kiểm tra dữ liệu đã nhập.", errors);

    protected static string PrepareSearch(DbContext db, string? keyword)
    {
        var term = FoldSearchText(keyword?.Trim());
        if (term.Length > 0)
        {
            var connection = (SqliteConnection)db.Database.GetDbConnection();
            connection.CreateFunction<string?, string, bool>(
                "humg_matches", (value, search) => FoldSearchText(value).Contains(search, StringComparison.Ordinal),
                isDeterministic: true);
        }
        return term;
    }

    private static string FoldSearchText(string? value)
    {
        var normalized = (value ?? string.Empty).Normalize(NormalizationForm.FormD);
        var folded = new StringBuilder(normalized.Length);
        foreach (var character in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
            {
                folded.Append(character is 'đ' or 'Đ' ? 'd' : char.ToLowerInvariant(character));
            }
        }
        return folded.ToString();
    }

    protected static async Task<JsonResult> PaginatedListAsync<T>(
        string message, IQueryable<T> query, int page, int pageSize, CancellationToken cancellationToken,
        Func<T, object>? format = null)
    {
        pageSize = Math.Clamp(pageSize, 1, 100);
        var totalCount = await query.CountAsync(cancellationToken);
        var totalPages = (int)Math.Ceiling((double)totalCount / pageSize);
        page = Math.Clamp(page, 1, Math.Max(1, totalPages));
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);

        return new JsonResult(new
        {
            success = true,
            message,
            data = format is null ? (object)items : items.Select(format),
            pagination = new { page, pageSize, totalCount, totalPages }
        });
    }

    [AttributeUsage(AttributeTargets.Class)]
    private sealed class CrudResponseAttribute : ActionFilterAttribute, IAlwaysRunResultFilter
    {
        public override void OnActionExecuting(ActionExecutingContext context)
        {
            if (context.ModelState.IsValid)
            {
                return;
            }

            var errors = context.ModelState
                .Where(pair => pair.Value is { Errors.Count: > 0 })
                .GroupBy(pair => JsonNamingPolicy.CamelCase.ConvertName(pair.Key.TrimStart('$', '.')))
                .ToDictionary(group => group.Key, group => group.SelectMany(pair => pair.Value!.Errors.Select(error =>
                    pair.Key.StartsWith('$') || error.Exception is not null ? "Giá trị không đúng định dạng." : error.ErrorMessage))
                    .Distinct().ToArray());
            context.Result = InvalidFields(errors);
        }

        public override void OnActionExecuted(ActionExecutedContext context)
        {
            var exception = context.Exception;
            if (exception is null or OperationCanceledException)
            {
                return;
            }

            context.Result = exception switch
            {
                ExamResultSequenceExhaustedException exhausted => Failure(StatusCodes.Status409Conflict, exhausted.Message),
                DbUpdateConcurrencyException => Failure(StatusCodes.Status409Conflict, "Bản ghi đã thay đổi. Vui lòng tải lại danh sách."),
                DbUpdateException { InnerException: SqliteException { SqliteExtendedErrorCode: 1555 or 2067 } }
                    => Failure(StatusCodes.Status409Conflict, "Mã này đã tồn tại."),
                DbUpdateException { InnerException: SqliteException { SqliteErrorCode: 19 } }
                    => Failure(StatusCodes.Status409Conflict, "Dữ liệu liên quan đã thay đổi hoặc không hợp lệ. Vui lòng kiểm tra lại."),
                SqliteException { SqliteErrorCode: 5 or 6 }
                    or DbUpdateException { InnerException: SqliteException { SqliteErrorCode: 5 or 6 } }
                    => Failure(StatusCodes.Status503ServiceUnavailable, "Cơ sở dữ liệu đang bận. Vui lòng thử lại."),
                _ => null
            };
            if (context.Result is null)
            {
                var logger = context.HttpContext.RequestServices.GetRequiredService<ILogger<CrudController>>();
                logger.LogError(exception, "CRUD action {Action} failed.", context.ActionDescriptor.DisplayName);
                context.Result = Failure(StatusCodes.Status500InternalServerError, "Máy chủ chưa xử lý được yêu cầu. Vui lòng thử lại.");
            }
            context.ExceptionHandled = true;
        }

        public override void OnResultExecuting(ResultExecutingContext context)
        {
            if (context.Result is IAntiforgeryValidationFailedResult)
            {
                context.Result = Failure(StatusCodes.Status400BadRequest, "Yêu cầu đã hết hiệu lực. Vui lòng mở lại trang rồi thử lại.");
            }
            else if (context.Result is UnsupportedMediaTypeResult)
            {
                context.Result = Failure(StatusCodes.Status415UnsupportedMediaType, "Yêu cầu phải gửi dữ liệu JSON.");
            }
        }
    }
}
