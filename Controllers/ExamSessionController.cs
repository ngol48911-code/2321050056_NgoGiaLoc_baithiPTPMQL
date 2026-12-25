using _2321050056_NgoGiaLoc_baithiPTPMQL.Data;
using _2321050056_NgoGiaLoc_baithiPTPMQL.Models;
using _2321050056_NgoGiaLoc_baithiPTPMQL.Models.Crud;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace _2321050056_NgoGiaLoc_baithiPTPMQL.Controllers;

public sealed class ExamSessionController(ApplicationDbContext db) : CrudController
{
    [HttpGet]
    public IActionResult Index() => View("CrudIndex", new CrudPage(
        "Đợt thi", "đợt thi", "sessionId", "_ExamSessionEditor",
        [new("sessionId", "Mã đợt thi"), new("sessionName", "Tên đợt thi"), new("examDate", "Ngày thi", "date"), new("passScore", "Điểm đạt", "score")]));

    [HttpGet]
    public Task<JsonResult> List(CancellationToken cancellationToken, string? keyword, int page = 1, int pageSize = 10)
    {
        var term = PrepareSearch(db, keyword);
        var query = term.Length == 0 ? db.ExamSessions : db.ExamSessions.FromSql($"""
            SELECT * FROM ExamSessions
            WHERE humg_matches(SessionId, {term}) OR humg_matches(SessionName, {term})
            """);
        return PaginatedListAsync("Đã tải danh sách đợt thi.",
            query.AsNoTracking().OrderByDescending(item => item.ExamDate).ThenBy(item => item.SessionId),
            page, pageSize, cancellationToken, ToRow);
    }

    [HttpGet]
    public async Task<IActionResult> Details([FromQuery] string? id, CancellationToken cancellationToken)
    {
        var session = await db.ExamSessions.AsNoTracking().SingleOrDefaultAsync(item => item.SessionId == id, cancellationToken);
        return session is null ? Missing() : Success("Đã tải thông tin đợt thi.", ToRow(session));
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateExamSessionInput input, CancellationToken cancellationToken)
    {
        var session = new ExamSession { SessionId = input.SessionId.Trim() };
        if (await db.ExamSessions.AnyAsync(item => item.SessionId == session.SessionId, cancellationToken))
        {
            return Failure(StatusCodes.Status409Conflict, "Mã đợt thi đã tồn tại.", new() { ["sessionId"] = ["Hãy nhập mã đợt thi khác."] });
        }

        ApplyInput(session, input);
        db.ExamSessions.Add(session);
        await db.SaveChangesAsync(cancellationToken);
        return Success("Đã thêm đợt thi.", ToRow(session), StatusCodes.Status201Created);
    }

    [HttpPut]
    public async Task<IActionResult> Edit([FromQuery] string? id, [FromBody] ExamSessionInput input, CancellationToken cancellationToken)
    {
        var session = await db.ExamSessions.SingleOrDefaultAsync(item => item.SessionId == id, cancellationToken);
        if (session is null)
        {
            return Missing();
        }

        ApplyInput(session, input);
        await db.SaveChangesAsync(cancellationToken);
        return Success("Đã cập nhật đợt thi.", ToRow(session));
    }

    [HttpDelete]
    public async Task<IActionResult> Delete([FromQuery] string? id, CancellationToken cancellationToken)
    {
        var session = await db.ExamSessions.SingleOrDefaultAsync(item => item.SessionId == id, cancellationToken);
        if (session is null)
        {
            return Missing();
        }

        if (await db.ExamResults.AnyAsync(item => item.SessionId == id, cancellationToken))
        {
            return Failure(StatusCodes.Status409Conflict, "Đợt thi đã có kết quả nên chưa thể xóa.");
        }

        db.ExamSessions.Remove(session);
        await db.SaveChangesAsync(cancellationToken);
        return Success("Đã xóa đợt thi.");
    }

    private static void ApplyInput(ExamSession session, ExamSessionInput input)
    {
        session.SessionName = input.SessionName.Trim();
        session.ExamDate = input.ExamDate!.Value.ToDateTime(TimeOnly.MinValue);
        session.PassScore = input.PassScore!.Value;
    }

    private static object ToRow(ExamSession session) => new
    {
        session.SessionId,
        session.SessionName,
        ExamDate = DateOnly.FromDateTime(session.ExamDate),
        session.PassScore
    };
}
