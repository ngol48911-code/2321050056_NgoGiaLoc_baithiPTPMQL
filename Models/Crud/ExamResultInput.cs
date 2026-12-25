using System.ComponentModel.DataAnnotations;

namespace _2321050056_NgoGiaLoc_baithiPTPMQL.Models.Crud;

public sealed class ExamResultInput
{
    private readonly string _fullName = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập mã sinh viên.")]
    public string StudentCode { get; init; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập họ và tên.")]
    [StringLength(120, ErrorMessage = "Họ và tên tối đa 120 ký tự.")]
    public string FullName
    {
        get => _fullName;
        init => _fullName = value?.Trim() ?? string.Empty;
    }

    [Required(ErrorMessage = "Vui lòng nhập năm nhập học.")]
    [Range(2000, 2099, ErrorMessage = "Năm nhập học phải từ 2000 đến 2099.")]
    public int? EnrollmentYear { get; init; }

    [Required(ErrorMessage = "Vui lòng chọn hệ đào tạo.")]
    [RegularExpression("21|22|23", ErrorMessage = "Hệ đào tạo phải là 21, 22 hoặc 23.")]
    public string TrainingSystem { get; init; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng chọn mã ngành.")]
    [RegularExpression("0[1-5]", ErrorMessage = "Mã ngành phải từ 01 đến 05.")]
    public string MajorCode { get; init; } = string.Empty;

    public string? FacultyId { get; init; }

    [Required(ErrorMessage = "Vui lòng chọn đợt thi.")]
    public string SessionId { get; init; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập điểm lý thuyết.")]
    [Range(0d, 10d, ErrorMessage = "Điểm lý thuyết phải từ 0 đến 10.")]
    public double? TheoryScore { get; init; }

    [Required(ErrorMessage = "Vui lòng nhập điểm thực hành.")]
    [Range(0d, 10d, ErrorMessage = "Điểm thực hành phải từ 0 đến 10.")]
    public double? PracticeScore { get; init; }

    public void ApplyTo(ExamResult result)
    {
        result.StudentCode = StudentCode.Trim();
        result.FullName = FullName;
        result.EnrollmentYear = EnrollmentYear!.Value;
        result.TrainingSystem = TrainingSystem;
        result.MajorCode = MajorCode;
        result.FacultyId = string.IsNullOrWhiteSpace(FacultyId) ? null : FacultyId.Trim();
        result.SessionId = SessionId.Trim();
        result.TheoryScore = TheoryScore!.Value;
        result.PracticeScore = PracticeScore!.Value;
    }
}
