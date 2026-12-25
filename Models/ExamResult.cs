using System.ComponentModel.DataAnnotations;

namespace _2321050056_NgoGiaLoc_baithiPTPMQL.Models;

public sealed class ExamResult
{
    private string _fullName = string.Empty;

    public string Id { get; internal set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập mã sinh viên.")]
    public string StudentCode { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập họ và tên.")]
    [StringLength(120, MinimumLength = 1, ErrorMessage = "Họ và tên phải có từ 1 đến 120 ký tự.")]
    public string FullName
    {
        get => _fullName;
        set => _fullName = value?.Trim() ?? string.Empty;
    }

    [Range(2000, 2099, ErrorMessage = "Năm nhập học phải từ 2000 đến 2099.")]
    public int EnrollmentYear { get; set; }

    [Required]
    [RegularExpression("21|22|23", ErrorMessage = "Mã hệ đào tạo phải là 21, 22 hoặc 23.")]
    public string TrainingSystem { get; set; } = string.Empty;

    [Required]
    [RegularExpression("0[1-5]", ErrorMessage = "Mã ngành phải từ 01 đến 05.")]
    public string MajorCode { get; set; } = string.Empty;

    public string? FacultyId { get; set; }
    public Faculty? Faculty { get; private set; }

    [Required(ErrorMessage = "Vui lòng chọn đợt thi.")]
    public string SessionId { get; set; } = string.Empty;
    public ExamSession ExamSession { get; private set; } = null!;

    [Range(0d, 10d, ErrorMessage = "Điểm lý thuyết phải từ 0 đến 10.")]
    public double TheoryScore { get; set; }

    [Range(0d, 10d, ErrorMessage = "Điểm thực hành phải từ 0 đến 10.")]
    public double PracticeScore { get; set; }

    public double TotalScore { get; private set; }
    public bool IsPassed { get; private set; }
}
