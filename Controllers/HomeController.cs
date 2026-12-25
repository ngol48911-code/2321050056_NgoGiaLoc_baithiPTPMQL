using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using _2321050056_NgoGiaLoc_baithiPTPMQL.Models;

namespace _2321050056_NgoGiaLoc_baithiPTPMQL.Controllers;

public class HomeController : Controller
{
    [HttpGet]
    public IActionResult Index()
    {
        ViewData["Title"] = "Tổng quan";
        ViewBag.Semester = "Học kỳ I · Năm học 2026–2027";

        var model = new DashboardViewModel(
            CandidateCount: 328,
            PassedCount: 286,
            ExamSessionCount: 4,
            FacultyCount: 8,
            RecentResults:
            [
                new("2621050001", "Nguyễn Minh Anh", "Công nghệ thông tin", "Tháng 12/2026", 8.5m, true),
                new("2621050002", "Trần Hoàng Nam", "Cơ điện", "Tháng 12/2026", 7.0m, true),
                new("2621050003", "Lê Thu Hà", "Kinh tế và Quản trị kinh doanh", "Tháng 12/2026", 4.0m, false),
                new("2621050004", "Phạm Đức Huy", "Trắc địa – Bản đồ", "Tháng 11/2026", 9.0m, true)
            ]);

        return View(nameof(Index), model);
    }

    [HttpGet]
    [Route("tong-quan")]
    public IActionResult Overview() => Index();

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult DemoNotification()
    {
        TempData["Notification"] = "Thông báo mẫu đã được hiển thị thành công.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public IActionResult Module(string? id)
    {
        return id switch
        {
            "ket-qua-thi" => RedirectToAction("Index", "ExamResult"),
            "dot-thi" => RedirectToAction("Index", "ExamSession"),
            "khoa" => RedirectToAction("Index", "Faculty"),
            "phan-quyen" => View(model: "Phân quyền"),
            "nhap-excel" => View(model: "Nhập Excel"),
            _ => NotFound()
        };
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Status([FromRoute] int id)
    {
        if (id is not (StatusCodes.Status403Forbidden or StatusCodes.Status404NotFound))
        {
            return StatusCode(Response.StatusCode >= 400 ? Response.StatusCode : StatusCodes.Status404NotFound);
        }

        Response.StatusCode = id;
        return View(id == StatusCodes.Status403Forbidden ? "403" : "404");
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
