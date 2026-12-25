using System.Globalization;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using _2321050056_NgoGiaLoc_baithiPTPMQL.Data;
using _2321050056_NgoGiaLoc_baithiPTPMQL.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace _2321050056_NgoGiaLoc_baithiPTPMQL.Services;

public sealed class ExcelImportService(IDbContextFactory<ApplicationDbContext> contextFactory, IMemoryCache cache)
{
    private static readonly TimeSpan PreviewLifetime = TimeSpan.FromMinutes(15);
    private const int MaxRows = 5000;

    public async Task<ExcelPreviewResult> PreviewAsync(Stream stream, string mode, string userId, CancellationToken cancellationToken)
    {
        if (mode is not ("Append" or "Overwrite"))
            return ExcelPreviewResult.Invalid(["Chế độ nhập không hợp lệ."]);

        using var workbook = new XLWorkbook(stream);
        var errors = new List<string>();
        var faculties = ReadFaculties(workbook, errors);
        var sessions = ReadSessions(workbook, errors);
        var results = ReadResults(workbook, errors);
        if (errors.Count > 0) return ExcelPreviewResult.Invalid(errors);

        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var facultyIds = (await db.Faculties.Select(item => item.FacultyId).ToListAsync(cancellationToken))
            .Concat(faculties.Select(item => item.FacultyId)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var sessionIds = (await db.ExamSessions.Select(item => item.SessionId).ToListAsync(cancellationToken))
            .Concat(sessions.Select(item => item.SessionId)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var result in results)
        {
            if (!sessionIds.Contains(result.Value.SessionId))
                errors.Add($"ExamResults, dòng {result.Row}: không tìm thấy SessionId '{result.Value.SessionId}'.");
            if (result.Value.FacultyId is not null && !facultyIds.Contains(result.Value.FacultyId))
                errors.Add($"ExamResults, dòng {result.Row}: không tìm thấy FacultyId '{result.Value.FacultyId}'.");
        }

        var existingFacultyIds = await db.Faculties.Select(item => item.FacultyId).ToListAsync(cancellationToken);
        var existingSessionIds = await db.ExamSessions.Select(item => item.SessionId).ToListAsync(cancellationToken);
        var existingResultIds = await db.ExamResults.Select(item => item.Id).ToListAsync(cancellationToken);
        var duplicateCount = 0;
        if (mode == "Append")
        {
            duplicateCount += faculties.Count(item => existingFacultyIds.Contains(item.FacultyId, StringComparer.OrdinalIgnoreCase));
            duplicateCount += sessions.Count(item => existingSessionIds.Contains(item.SessionId, StringComparer.OrdinalIgnoreCase));
            duplicateCount += results.Count(item => existingResultIds.Contains(item.Value.Id, StringComparer.Ordinal));
        }

        if (errors.Count > 0) return ExcelPreviewResult.Invalid(errors);
        var token = Guid.NewGuid().ToString("N");
        var plan = new ImportPlan(userId, mode, faculties, sessions, results);
        cache.Set(CacheKey(token), plan, PreviewLifetime);
        return new ExcelPreviewResult(token, true, errors, faculties.Count + sessions.Count + results.Count,
            duplicateCount, PreviewLifetime.TotalMinutes);
    }

    public async Task<ExcelImportResult> ConfirmAsync(string token, string userId, CancellationToken cancellationToken)
    {
        if (!cache.TryGetValue<ImportPlan>(CacheKey(token), out var plan) || plan is null ||
            plan.UserId != userId || plan.CreatedAt.Add(PreviewLifetime) <= DateTimeOffset.UtcNow)
            throw new InvalidOperationException("Bản xem trước đã hết hạn hoặc không hợp lệ. Hãy tải tệp và xem trước lại.");

        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var added = 0;
        var updated = 0;
        var skipped = 0;

        foreach (var item in plan.Faculties)
        {
            var existing = await db.Faculties.FindAsync([item.FacultyId], cancellationToken);
            if (existing is null)
            {
                db.Faculties.Add(new Faculty { FacultyId = item.FacultyId, FacultyName = item.FacultyName });
                added++;
            }
            else if (plan.Mode == "Append")
            {
                skipped++;
            }
            else if (existing.FacultyName != item.FacultyName)
            {
                existing.FacultyName = item.FacultyName;
                updated++;
            }
        }

        foreach (var item in plan.Sessions)
        {
            var existing = await db.ExamSessions.FindAsync([item.SessionId], cancellationToken);
            if (existing is null)
            {
                db.ExamSessions.Add(new ExamSession
                {
                    SessionId = item.SessionId, SessionName = item.SessionName,
                    ExamDate = item.ExamDate, PassScore = item.PassScore
                });
                added++;
            }
            else if (plan.Mode == "Append")
            {
                skipped++;
            }
            else if (existing.SessionName != item.SessionName || existing.ExamDate != item.ExamDate ||
                     existing.PassScore != item.PassScore)
            {
                existing.SessionName = item.SessionName;
                existing.ExamDate = item.ExamDate;
                existing.PassScore = item.PassScore;
                updated++;
            }
        }

        foreach (var item in plan.Results)
        {
            var input = item.Value;
            var existing = await db.ExamResults.FindAsync([input.Id], cancellationToken);
            if (existing is null)
            {
                db.ExamResults.Add(ToEntity(input));
                added++;
            }
            else if (plan.Mode == "Append")
            {
                skipped++;
            }
            else if (HasDifference(existing, input))
            {
                existing.StudentCode = input.StudentCode;
                existing.FullName = input.FullName;
                existing.EnrollmentYear = input.EnrollmentYear;
                existing.TrainingSystem = input.TrainingSystem;
                existing.MajorCode = input.MajorCode;
                existing.FacultyId = input.FacultyId;
                existing.SessionId = input.SessionId;
                existing.TheoryScore = input.TheoryScore;
                existing.PracticeScore = input.PracticeScore;
                updated++;
            }

            var prefix = $"{input.EnrollmentYear % 100:D2}{input.TrainingSystem}{input.MajorCode}";
            var serial = int.Parse(input.Id.AsSpan(6, 4), CultureInfo.InvariantCulture);
            var sequence = await db.NumberSequences.FindAsync([prefix], cancellationToken);
            if (sequence is null)
                db.NumberSequences.Add(new NumberSequence { Prefix = prefix, LastNumber = serial });
            else if (sequence.LastNumber < serial)
                sequence.LastNumber = serial;
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        cache.Remove(CacheKey(token));
        return new ExcelImportResult(added, updated, skipped);
    }

    public static byte[] CreateTemplate()
    {
        using var workbook = new XLWorkbook();
        AddSheet(workbook, "Faculties", ["FacultyId", "FacultyName"]);
        AddSheet(workbook, "ExamSessions", ["SessionId", "SessionName", "ExamDate", "PassScore"]);
        AddSheet(workbook, "ExamResults",
            ["Id", "StudentCode", "FullName", "EnrollmentYear", "TrainingSystem", "MajorCode", "FacultyId", "SessionId", "TheoryScore", "PracticeScore"]);
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static void AddSheet(XLWorkbook workbook, string name, string[] headers)
    {
        var sheet = workbook.Worksheets.Add(name);
        for (var index = 0; index < headers.Length; index++)
        {
            sheet.Cell(1, index + 1).Value = headers[index];
            sheet.Cell(1, index + 1).Style.Font.Bold = true;
        }
        sheet.Columns().AdjustToContents();
        var textColumns = name switch
        {
            "Faculties" => new[] { 1 },
            "ExamSessions" => new[] { 1 },
            _ => new[] { 1, 2, 5, 6, 7, 8 }
        };
        foreach (var column in textColumns)
            sheet.Column(column).Style.NumberFormat.Format = "@";
    }

    private static List<FacultyRow> ReadFaculties(XLWorkbook workbook, List<string> errors)
    {
        var output = new List<FacultyRow>();
        var sheet = GetSheet(workbook, "Faculties", ["FacultyId", "FacultyName"], errors);
        if (sheet is null) return output;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in DataRows(sheet, errors))
        {
            var id = ReadText(row.Cell(1), "FacultyId", row.RowNumber(), errors);
            var name = ReadText(row.Cell(2), "FacultyName", row.RowNumber(), errors);
            if (id.Length == 0 && name.Length == 0) continue;
            if (id.Length == 0 || name.Length == 0) errors.Add($"Faculties, dòng {row.RowNumber()}: thiếu mã hoặc tên khoa.");
            else if (!seen.Add(id)) errors.Add($"Faculties, dòng {row.RowNumber()}: mã '{id}' bị lặp trong tệp.");
            else output.Add(new FacultyRow(id, name));
        }
        return output;
    }

    private static List<SessionRow> ReadSessions(XLWorkbook workbook, List<string> errors)
    {
        var output = new List<SessionRow>();
        var sheet = GetSheet(workbook, "ExamSessions", ["SessionId", "SessionName", "ExamDate", "PassScore"], errors);
        if (sheet is null) return output;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in DataRows(sheet, errors))
        {
            var line = row.RowNumber();
            var id = ReadText(row.Cell(1), "SessionId", line, errors);
            var name = ReadText(row.Cell(2), "SessionName", line, errors);
            if (id.Length == 0 && name.Length == 0) continue;
            if (id.Length == 0 || name.Length == 0) errors.Add($"ExamSessions, dòng {line}: thiếu mã hoặc tên đợt thi.");
            if (!seen.Add(id) && id.Length > 0) errors.Add($"ExamSessions, dòng {line}: mã '{id}' bị lặp trong tệp.");
            if (!TryDate(row.Cell(3), out var date)) errors.Add($"ExamSessions, dòng {line}: ExamDate phải là ngày hợp lệ.");
            if (!TryNumber(row.Cell(4), out var passScore) || passScore is < 0 or > 10)
                errors.Add($"ExamSessions, dòng {line}: PassScore phải từ 0 đến 10.");
            if (id.Length > 0 && name.Length > 0 && date != default && passScore is >= 0 and <= 10)
                output.Add(new SessionRow(id, name, date, passScore));
        }
        return output;
    }

    private static List<ResultRow> ReadResults(XLWorkbook workbook, List<string> errors)
    {
        var output = new List<ResultRow>();
        var sheet = GetSheet(workbook, "ExamResults",
            ["Id", "StudentCode", "FullName", "EnrollmentYear", "TrainingSystem", "MajorCode", "FacultyId", "SessionId", "TheoryScore", "PracticeScore"], errors);
        if (sheet is null) return output;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in DataRows(sheet, errors))
        {
            var line = row.RowNumber();
            var id = ReadText(row.Cell(1), "Id", line, errors);
            var studentCode = ReadText(row.Cell(2), "StudentCode", line, errors);
            var fullName = ReadText(row.Cell(3), "FullName", line, errors);
            if (id.Length == 0 && studentCode.Length == 0 && fullName.Length == 0) continue;
            if (!Regex.IsMatch(id, @"^\d{10}$", RegexOptions.CultureInvariant))
                errors.Add($"ExamResults, dòng {line}: Id phải gồm đúng 10 chữ số và được lưu dạng Text.");
            else if (!seen.Add(id)) errors.Add($"ExamResults, dòng {line}: Id '{id}' bị lặp trong tệp.");
            else if (!int.TryParse(id.AsSpan(6, 4), NumberStyles.None, CultureInfo.InvariantCulture, out var serial) || serial is < 1 or > 9999)
                errors.Add($"ExamResults, dòng {line}: bốn chữ số cuối của Id phải từ 0001 đến 9999.");

            if (!TryInteger(row.Cell(4), out var year) || year is < 2000 or > 2099)
                errors.Add($"ExamResults, dòng {line}: EnrollmentYear phải là số nguyên từ 2000 đến 2099.");
            var training = ReadText(row.Cell(5), "TrainingSystem", line, errors);
            var major = ReadText(row.Cell(6), "MajorCode", line, errors);
            if (training is not ("21" or "22" or "23")) errors.Add($"ExamResults, dòng {line}: TrainingSystem chỉ nhận 21, 22 hoặc 23.");
            if (major is not ("01" or "02" or "03" or "04" or "05")) errors.Add($"ExamResults, dòng {line}: MajorCode phải từ 01 đến 05.");
            if (Regex.IsMatch(id, @"^\d{10}$") && year is >= 2000 and <= 2099 &&
                training is "21" or "22" or "23" && major is "01" or "02" or "03" or "04" or "05" &&
                id[..6] != $"{year % 100:D2}{training}{major}")
                errors.Add($"ExamResults, dòng {line}: tiền tố Id không khớp EnrollmentYear/TrainingSystem/MajorCode.");
            var facultyText = ReadText(row.Cell(7), "FacultyId", line, errors, allowEmpty: true);
            var session = ReadText(row.Cell(8), "SessionId", line, errors);
            if (!TryNumber(row.Cell(9), out var theory) || theory is < 0 or > 10)
                errors.Add($"ExamResults, dòng {line}: TheoryScore phải là số từ 0 đến 10.");
            if (!TryNumber(row.Cell(10), out var practice) || practice is < 0 or > 10)
                errors.Add($"ExamResults, dòng {line}: PracticeScore phải là số từ 0 đến 10.");
            if (studentCode.Length == 0 || fullName.Length is < 1 or > 120 || session.Length == 0)
                errors.Add($"ExamResults, dòng {line}: thiếu mã người học, họ tên hoặc mã đợt thi.");
            if (Regex.IsMatch(id, @"^\d{10}$") && studentCode.Length > 0 && fullName.Length is >= 1 and <= 120 &&
                year is >= 2000 and <= 2099 && training is "21" or "22" or "23" &&
                major is "01" or "02" or "03" or "04" or "05" && session.Length > 0 &&
                theory is >= 0 and <= 10 && practice is >= 0 and <= 10)
                output.Add(new ResultRow(line, new ResultData(id, studentCode, fullName.Trim(), year, training, major,
                    facultyText.Length == 0 ? null : facultyText, session, theory, practice)));
        }
        return output;
    }

    private static IXLWorksheet? GetSheet(XLWorkbook workbook, string name, string[] headers, List<string> errors)
    {
        var sheet = workbook.Worksheets.FirstOrDefault(item => item.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (sheet is null) return null;
        var lastRow = sheet.LastRowUsed()?.RowNumber() ?? 1;
        var lastColumn = sheet.LastColumnUsed()?.ColumnNumber() ?? headers.Length;
        if (lastRow > MaxRows + 1)
            errors.Add($"{name}: vượt quá giới hạn {MaxRows} dòng dữ liệu.");
        for (var col = 1; col <= lastColumn; col++)
        for (var row = 1; row <= Math.Min(lastRow, MaxRows + 1); row++)
            if (sheet.Cell(row, col).HasFormula)
                errors.Add($"{name}, ô {sheet.Cell(row, col).Address}: không chấp nhận công thức.");
        if (headers.Length != lastColumn && lastColumn != 1)
            errors.Add($"{name}: số cột không đúng mẫu.");
        for (var index = 0; index < headers.Length; index++)
            if (!sheet.Cell(1, index + 1).GetString().Trim().Equals(headers[index], StringComparison.OrdinalIgnoreCase))
                errors.Add($"{name}: tiêu đề cột {index + 1} phải là {headers[index]}.");
        return sheet;
    }

    private static IEnumerable<IXLRow> DataRows(IXLWorksheet sheet, List<string> errors)
    {
        var lastRow = Math.Min(sheet.LastRowUsed()?.RowNumber() ?? 1, MaxRows + 1);
        return Enumerable.Range(2, Math.Max(0, lastRow - 1)).Select(sheet.Row);
    }

    private static string ReadText(IXLCell cell, string column, int row, List<string> errors, bool allowEmpty = false)
    {
        if (cell.IsEmpty()) return string.Empty;
        if (cell.DataType != XLDataType.Text)
        {
            errors.Add($"{cell.Worksheet.Name}, dòng {row}: {column} phải được lưu dạng Text.");
            return string.Empty;
        }
        return cell.GetString().Trim();
    }

    private static bool TryNumber(IXLCell cell, out double value)
    {
        value = 0;
        if (cell.DataType != XLDataType.Number) return false;
        value = cell.GetDouble();
        return double.IsFinite(value);
    }

    private static bool TryInteger(IXLCell cell, out int value)
    {
        value = 0;
        return TryNumber(cell, out var number) && number == Math.Truncate(number) && number is >= int.MinValue and <= int.MaxValue &&
            (value = (int)number) == number;
    }

    private static bool TryDate(IXLCell cell, out DateTime value)
    {
        value = default;
        if (cell.DataType == XLDataType.DateTime)
        {
            value = cell.GetDateTime().Date;
            return true;
        }
        return cell.DataType == XLDataType.Text &&
            DateTime.TryParseExact(cell.GetString().Trim(), ["yyyy-MM-dd", "dd/MM/yyyy"],
                CultureInfo.InvariantCulture, DateTimeStyles.None, out value);
    }

    private static ExamResult ToEntity(ResultData item) => new()
    {
        Id = item.Id, StudentCode = item.StudentCode, FullName = item.FullName, EnrollmentYear = item.EnrollmentYear,
        TrainingSystem = item.TrainingSystem, MajorCode = item.MajorCode, FacultyId = item.FacultyId,
        SessionId = item.SessionId, TheoryScore = item.TheoryScore, PracticeScore = item.PracticeScore
    };

    private static bool HasDifference(ExamResult current, ResultData item) =>
        current.StudentCode != item.StudentCode || current.FullName != item.FullName ||
        current.EnrollmentYear != item.EnrollmentYear || current.TrainingSystem != item.TrainingSystem ||
        current.MajorCode != item.MajorCode || current.FacultyId != item.FacultyId ||
        current.SessionId != item.SessionId || current.TheoryScore != item.TheoryScore ||
        current.PracticeScore != item.PracticeScore;

    private static string CacheKey(string token) => $"ExcelImport:{token}";
    private sealed record ImportPlan(string UserId, string Mode, List<FacultyRow> Faculties, List<SessionRow> Sessions, List<ResultRow> Results)
    {
        public DateTimeOffset CreatedAt { get; } = DateTimeOffset.UtcNow;
    }
    private sealed record FacultyRow(string FacultyId, string FacultyName);
    private sealed record SessionRow(string SessionId, string SessionName, DateTime ExamDate, double PassScore);
    private sealed record ResultRow(int Row, ResultData Value);
    private sealed record ResultData(string Id, string StudentCode, string FullName, int EnrollmentYear, string TrainingSystem,
        string MajorCode, string? FacultyId, string SessionId, double TheoryScore, double PracticeScore);
}

public sealed record ExcelPreviewResult(string? Token, bool IsValid, IReadOnlyList<string> Errors, int RowCount, int DuplicateCount, double ExpiresInMinutes)
{
    public static ExcelPreviewResult Invalid(List<string> errors) => new(null, false, errors, 0, 0, 0);
}

public sealed record ExcelImportResult(int Added, int Updated, int Skipped);
