using System.ComponentModel.DataAnnotations;
using System.Data;
using _2321050056_NgoGiaLoc_baithiPTPMQL.Data;
using _2321050056_NgoGiaLoc_baithiPTPMQL.Models;
using Microsoft.EntityFrameworkCore;

namespace _2321050056_NgoGiaLoc_baithiPTPMQL.Services;

public sealed class ExamResultService(IDbContextFactory<ApplicationDbContext> contextFactory)
{
    public async Task<ExamResult> CreateAsync(ExamResult result, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.Id.Length != 0)
        {
            throw new ArgumentException("Kết quả thi mới chưa được có mã.", nameof(result));
        }

        Validator.ValidateObject(result, new ValidationContext(result), validateAllProperties: true);
        var prefix = FormattableString.Invariant($"{result.EnrollmentYear % 100:D2}{result.TrainingSystem}{result.MajorCode}");

        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        // The serializable SQLite transaction locks out other writers before reading the sequence.
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var sequence = await db.NumberSequences.FindAsync([prefix], cancellationToken);
        if (sequence is null)
        {
            sequence = new NumberSequence { Prefix = prefix };
            db.NumberSequences.Add(sequence);
        }

        if (sequence.LastNumber >= 9999)
        {
            throw new ExamResultSequenceExhaustedException(prefix);
        }

        sequence.LastNumber++;
        result.Id = FormattableString.Invariant($"{prefix}{sequence.LastNumber:D4}");

        try
        {
            db.ExamResults.Add(result);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            result.Id = string.Empty;
            throw;
        }

        return result;
    }
}

public sealed class ExamResultSequenceExhaustedException(string prefix)
    : InvalidOperationException($"Đã cấp hết mã kết quả thi cho tiền tố {prefix}.");
