using _2321050056_NgoGiaLoc_baithiPTPMQL.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace _2321050056_NgoGiaLoc_baithiPTPMQL.Controllers;

[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
[Authorize]
public sealed class ExcelImportController(ExcelImportService importService) : Controller
{
    private const long MaxFileBytes = 5 * 1024 * 1024;

    [HttpGet]
    public IActionResult Index() => View();

    [HttpGet]
    public IActionResult Template() => File(ExcelImportService.CreateTemplate(),
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "HUMG_ExcelImport_Template.xlsx");

    [HttpPost]
    [RequestSizeLimit(MaxFileBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxFileBytes)]
    public async Task<IActionResult> Preview(IFormFile? file, string mode = "Append", CancellationToken cancellationToken = default)
    {
        if (file is null || file.Length == 0)
        {
            ViewBag.UploadError = "Chọn một tệp .xlsx trước khi xem trước.";
            return View("Index");
        }
        if (file.Length > MaxFileBytes)
        {
            ViewBag.UploadError = "Tệp vượt quá giới hạn 5 MB.";
            return View("Index");
        }
        if (!Path.GetExtension(file.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            ViewBag.UploadError = "Chỉ chấp nhận tệp .xlsx.";
            return View("Index");
        }

        await using var stream = file.OpenReadStream();
        var preview = await importService.PreviewAsync(stream, mode,
            User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? string.Empty, cancellationToken);
        ViewBag.Mode = mode;
        return View("Index", preview);
    }

    [HttpPost]
    public async Task<IActionResult> Confirm(string token, CancellationToken cancellationToken)
    {
        try
        {
            var result = await importService.ConfirmAsync(token,
                User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? string.Empty, cancellationToken);
            TempData["ImportSuccess"] = $"Đã thêm {result.Added}, cập nhật {result.Updated}, bỏ qua {result.Skipped} bản ghi.";
            return RedirectToAction(nameof(Index));
        }
        catch (InvalidOperationException exception)
        {
            ViewBag.UploadError = exception.Message;
            return View("Index");
        }
    }
}
