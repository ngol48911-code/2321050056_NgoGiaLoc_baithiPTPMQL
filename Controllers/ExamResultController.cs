using _2321050056_NgoGiaLoc_baithiPTPMQL.Data;
using _2321050056_NgoGiaLoc_baithiPTPMQL.Models;
using _2321050056_NgoGiaLoc_baithiPTPMQL.Models.Crud;
using _2321050056_NgoGiaLoc_baithiPTPMQL.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace _2321050056_NgoGiaLoc_baithiPTPMQL.Controllers;

public sealed class ExamResultController(ApplicationDbContext db, ExamResultService service) : CrudController
{
    [HttpGet]
    public IActionResult Index() => View("CrudIndex", new CrudPage(
        "Kết quả thi", "kết quả thi", "id", "_ExamResultEditor",
        [
            new("id", "Mã kết quả"),
            new("studentCode", "Mã sinh viên"),
            new("fullName", "Họ và tên"),
            new("enrollmentYear", "Năm nhập học", ShowInTable: false),
            new("trainingSystem", "Hệ đào tạo", ShowInTable: false),
            new("majorCode", "Mã ngành", ShowInTable: false),
            new("facultyName", "Khoa"),
            new("sessionName", "Đợt thi"),
            new("theoryScore", "Điểm lý thuyết", "score", ShowInTable: false),
            new("practiceScore", "Điểm thực hành", "score", ShowInTable: false),
            new("totalScore", "Điểm tổng", "total"),
            new("isPassed", "Kết quả", "pass")
        ],
        HasLookups: true));

    [HttpGet]
    public Task<JsonResult> List(
        CancellationToken cancellationToken, string? keyword, string? facultyId, string? sessionId, bool? isPassed,
        int page = 1, int pageSize = 10)
    {
        var term = PrepareSearch(db, keyword);
        var query = term.Length == 0 ? db.ExamResults : db.ExamResults.FromSql($"""
            SELECT r.* FROM ExamResults AS r
            WHERE humg_matches(r.Id, {term}) OR humg_matches(r.StudentCode, {term}) OR humg_matches(r.FullName, {term})
                OR humg_matches(r.FacultyId, {term})
                OR EXISTS (
                    SELECT 1 FROM Faculties AS f
                    WHERE f.FacultyId = r.FacultyId AND humg_matches(f.FacultyName, {term})
                )
            """);
        if (!string.IsNullOrWhiteSpace(facultyId))
        {
            query = query.Where(item => item.FacultyId == facultyId);
        }
        if (!string.IsNullOrWhiteSpace(sessionId))
        {
            query = query.Where(item => item.SessionId == sessionId);
        }
        if (isPassed is { } passed)
        {
            query = query.Where(item => item.IsPassed == passed);
        }

        return PaginatedListAsync("Đã tải danh sách kết quả thi.", Project(query.OrderBy(item => item.Id)),
            page, pageSize, cancellationToken);
    }

    [HttpGet]
    public async Task<IActionResult> Details([FromQuery] string? id, CancellationToken cancellationToken)
    {
        var result = await FindRowAsync(id, cancellationToken);
        return result is null ? Missing() : Success("Đã tải chi tiết kết quả thi.", result);
    }

    [HttpGet]
    public async Task<IActionResult> Options(CancellationToken cancellationToken)
    {
        var faculties = await db.Faculties.OrderBy(item => item.FacultyName)
            .Select(item => new { Value = item.FacultyId, Label = item.FacultyName }).ToListAsync(cancellationToken);
        var sessions = await db.ExamSessions.OrderByDescending(item => item.ExamDate).ThenBy(item => item.SessionId)
            .Select(item => new { Value = item.SessionId, Label = item.SessionName }).ToListAsync(cancellationToken);
        return Success("Đã tải danh mục.", new { FacultyId = faculties, SessionId = sessions });
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] ExamResultInput input, CancellationToken cancellationToken)
    {
        var result = new ExamResult();
        input.ApplyTo(result);
        var errors = await ValidateReferencesAsync(result, cancellationToken);
        if (errors.Count > 0)
        {
            return InvalidFields(errors);
        }

        await service.CreateAsync(result, cancellationToken);
        var row = await FindRowAsync(result.Id, cancellationToken);
        return Success("Đã thêm kết quả thi.", row, StatusCodes.Status201Created);
    }

    [HttpPut]
    public async Task<IActionResult> Edit([FromQuery] string? id, [FromBody] ExamResultInput input, CancellationToken cancellationToken)
    {
        var result = await db.ExamResults.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (result is null)
        {
            return Missing();
        }

        input.ApplyTo(result);
        var errors = await ValidateReferencesAsync(result, cancellationToken);
        if (errors.Count > 0)
        {
            return InvalidFields(errors);
        }

        await db.SaveChangesAsync(cancellationToken);
        var row = await FindRowAsync(result.Id, cancellationToken);
        return Success("Đã cập nhật kết quả thi.", row);
    }

    [HttpDelete]
    public async Task<IActionResult> Delete([FromQuery] string? id, CancellationToken cancellationToken)
    {
        var count = await db.ExamResults.Where(item => item.Id == id).ExecuteDeleteAsync(cancellationToken);
        return count == 0 ? Missing() : Success("Đã xóa kết quả thi.");
    }

    private Task<ResultRow?> FindRowAsync(string? id, CancellationToken cancellationToken) =>
        Project(db.ExamResults.Where(item => item.Id == id)).SingleOrDefaultAsync(cancellationToken);

    private static IQueryable<ResultRow> Project(IQueryable<ExamResult> query) => query.AsNoTracking().Select(item => new ResultRow(
        item.Id, item.StudentCode, item.FullName, item.EnrollmentYear, item.TrainingSystem, item.MajorCode,
        item.FacultyId, item.Faculty == null ? null : item.Faculty.FacultyName,
        item.SessionId, item.ExamSession.SessionName, item.TheoryScore, item.PracticeScore, item.TotalScore, item.IsPassed));

    private async Task<Dictionary<string, string[]>> ValidateReferencesAsync(ExamResult result, CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        if (result.FacultyId is not null && !await db.Faculties.AnyAsync(item => item.FacultyId == result.FacultyId, cancellationToken))
        {
            errors["facultyId"] = ["Khoa đã chọn không tồn tại."];
        }

        if (!await db.ExamSessions.AnyAsync(item => item.SessionId == result.SessionId, cancellationToken))
        {
            errors["sessionId"] = ["Đợt thi đã chọn không tồn tại."];
        }

        return errors;
    }

    private sealed record ResultRow(
        string Id, string StudentCode, string FullName, int EnrollmentYear, string TrainingSystem, string MajorCode,
        string? FacultyId, string? FacultyName, string SessionId, string SessionName,
        double TheoryScore, double PracticeScore, double TotalScore, bool IsPassed);
}
