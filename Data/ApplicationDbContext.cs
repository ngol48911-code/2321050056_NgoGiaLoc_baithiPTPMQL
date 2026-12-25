using _2321050056_NgoGiaLoc_baithiPTPMQL.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace _2321050056_NgoGiaLoc_baithiPTPMQL.Data;

public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : IdentityDbContext(options)
{
    public DbSet<Faculty> Faculties => Set<Faculty>();
    public DbSet<ExamSession> ExamSessions => Set<ExamSession>();
    public DbSet<ExamResult> ExamResults => Set<ExamResult>();
    public DbSet<NumberSequence> NumberSequences => Set<NumberSequence>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<Faculty>().HasData(
            new Faculty { FacultyId = "CNTT", FacultyName = "Công nghệ thông tin" },
            new Faculty { FacultyId = "KTQTKD", FacultyName = "Kinh tế và Quản trị kinh doanh" },
            new Faculty { FacultyId = "MO", FacultyName = "Mỏ" },
            new Faculty { FacultyId = "DIACHAT", FacultyName = "Khoa học và Kỹ thuật Địa chất" },
            new Faculty { FacultyId = "DAUKHI", FacultyName = "Dầu khí và Năng lượng" },
            new Faculty { FacultyId = "XAYDUNG", FacultyName = "Xây dựng" },
            new Faculty { FacultyId = "CODIEN", FacultyName = "Cơ - Điện" });

        var sessions = modelBuilder.Entity<ExamSession>();
        sessions.ToTable(table => table.HasCheckConstraint("CK_ExamSessions_PassScore", "PassScore BETWEEN 0 AND 10"));
        sessions.Property(session => session.PassScore)
            .HasDefaultValue(ExamSession.DefaultPassScore)
            .HasSentinel(ExamSession.DefaultPassScore);
        sessions.HasData(
            new ExamSession { SessionId = "2026-01", SessionName = "Đợt 1 năm 2026", ExamDate = new DateTime(2026, 11, 14) },
            new ExamSession { SessionId = "2026-02", SessionName = "Đợt 2 năm 2026", ExamDate = new DateTime(2026, 12, 12) });

        var results = modelBuilder.Entity<ExamResult>();
        results.ToTable(table =>
        {
            // SQLite's RETURNING clause does not see changes made by the AFTER triggers.
            table.UseSqlReturningClause(false);
            table.HasCheckConstraint("CK_ExamResults_Id", "length(Id) = 10 AND Id NOT GLOB '*[^0-9]*'");
            table.HasCheckConstraint("CK_ExamResults_StudentCode", "length(trim(StudentCode)) > 0");
            table.HasCheckConstraint("CK_ExamResults_FullName", "FullName = trim(FullName) AND length(FullName) BETWEEN 1 AND 120");
            table.HasCheckConstraint("CK_ExamResults_EnrollmentYear", "EnrollmentYear BETWEEN 2000 AND 2099");
            table.HasCheckConstraint("CK_ExamResults_TrainingSystem", "TrainingSystem IN ('21', '22', '23')");
            table.HasCheckConstraint("CK_ExamResults_MajorCode", "MajorCode IN ('01', '02', '03', '04', '05')");
            table.HasCheckConstraint("CK_ExamResults_TheoryScore", "TheoryScore BETWEEN 0 AND 10");
            table.HasCheckConstraint("CK_ExamResults_PracticeScore", "PracticeScore BETWEEN 0 AND 10");
        });
        results.Property(result => result.Id).HasMaxLength(10).ValueGeneratedNever();
        results.Property(result => result.TrainingSystem).HasMaxLength(2);
        results.Property(result => result.MajorCode).HasMaxLength(2);
        results.Property(result => result.TotalScore)
            .HasComputedColumnSql("round((TheoryScore + PracticeScore) / 2.0, 2)", stored: true);
        results.Property(result => result.IsPassed).HasDefaultValue(false).ValueGeneratedOnAddOrUpdate();
        results.HasOne(result => result.Faculty).WithMany()
            .HasForeignKey(result => result.FacultyId).OnDelete(DeleteBehavior.SetNull);
        results.HasOne(result => result.ExamSession).WithMany()
            .HasForeignKey(result => result.SessionId).OnDelete(DeleteBehavior.Restrict);

        var sequences = modelBuilder.Entity<NumberSequence>();
        sequences.Property(sequence => sequence.Prefix).HasMaxLength(6);
        sequences.ToTable(table =>
        {
            table.HasCheckConstraint("CK_NumberSequences_Prefix", "length(Prefix) = 6 AND Prefix NOT GLOB '*[^0-9]*'");
            table.HasCheckConstraint("CK_NumberSequences_LastNumber", "LastNumber BETWEEN 1 AND 9999");
        });
    }
}
