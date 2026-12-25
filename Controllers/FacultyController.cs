using _2321050056_NgoGiaLoc_baithiPTPMQL.Data;
using _2321050056_NgoGiaLoc_baithiPTPMQL.Models;
using _2321050056_NgoGiaLoc_baithiPTPMQL.Models.Crud;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace _2321050056_NgoGiaLoc_baithiPTPMQL.Controllers;

public sealed class FacultyController(ApplicationDbContext db) : CrudController
{
    [HttpGet]
    public IActionResult Index() => View("CrudIndex", new CrudPage(
        "Khoa", "khoa", "facultyId", "_FacultyEditor",
        [new("facultyId", "Mã khoa"), new("facultyName", "Tên khoa")],
        DeleteNote: "Những kết quả thi thuộc khoa này sẽ được bỏ liên kết với khoa."));

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        Success("Đã tải danh sách khoa.", await db.Faculties.AsNoTracking().OrderBy(item => item.FacultyId).ToListAsync(cancellationToken));

    [HttpGet]
    public async Task<IActionResult> Details([FromQuery] string? id, CancellationToken cancellationToken)
    {
        var faculty = await db.Faculties.AsNoTracking().SingleOrDefaultAsync(item => item.FacultyId == id, cancellationToken);
        return faculty is null ? Missing() : Success("Đã tải thông tin khoa.", faculty);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateFacultyInput input, CancellationToken cancellationToken)
    {
        var faculty = new Faculty { FacultyId = input.FacultyId.Trim(), FacultyName = input.FacultyName.Trim() };
        if (await db.Faculties.AnyAsync(item => item.FacultyId == faculty.FacultyId, cancellationToken))
        {
            return Failure(StatusCodes.Status409Conflict, "Mã khoa đã tồn tại.", new() { ["facultyId"] = ["Hãy nhập mã khoa khác."] });
        }

        db.Faculties.Add(faculty);
        await db.SaveChangesAsync(cancellationToken);
        return Success("Đã thêm khoa.", faculty, StatusCodes.Status201Created);
    }

    [HttpPut]
    public async Task<IActionResult> Edit([FromQuery] string? id, [FromBody] FacultyInput input, CancellationToken cancellationToken)
    {
        var faculty = await db.Faculties.SingleOrDefaultAsync(item => item.FacultyId == id, cancellationToken);
        if (faculty is null)
        {
            return Missing();
        }

        faculty.FacultyName = input.FacultyName.Trim();
        await db.SaveChangesAsync(cancellationToken);
        return Success("Đã cập nhật khoa.", faculty);
    }

    [HttpDelete]
    public async Task<IActionResult> Delete([FromQuery] string? id, CancellationToken cancellationToken)
    {
        var faculty = await db.Faculties.SingleOrDefaultAsync(item => item.FacultyId == id, cancellationToken);
        if (faculty is null)
        {
            return Missing();
        }

        db.Faculties.Remove(faculty);
        await db.SaveChangesAsync(cancellationToken);
        return Success("Đã xóa khoa.");
    }
}
