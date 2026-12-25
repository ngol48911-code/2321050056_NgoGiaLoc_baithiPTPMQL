namespace _2321050056_NgoGiaLoc_baithiPTPMQL.Models;

public sealed record DashboardViewModel(
    int CandidateCount,
    int PassedCount,
    int ExamSessionCount,
    int FacultyCount,
    IReadOnlyList<ExamResultSummary> RecentResults);

public sealed record ExamResultSummary(
    string StudentId,
    string StudentName,
    string Faculty,
    string ExamSession,
    decimal Score,
    bool Passed);
