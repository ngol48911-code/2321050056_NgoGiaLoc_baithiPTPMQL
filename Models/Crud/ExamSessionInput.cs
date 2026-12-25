using System.ComponentModel.DataAnnotations;

namespace _2321050056_NgoGiaLoc_baithiPTPMQL.Models.Crud;

public class ExamSessionInput
{
    [Required(ErrorMessage = "Vui lòng nhập tên đợt thi.")]
    public string SessionName { get; init; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng chọn ngày thi.")]
    public DateOnly? ExamDate { get; init; }

    [Required(ErrorMessage = "Vui lòng nhập điểm đạt.")]
    [Range(0d, 10d, ErrorMessage = "Điểm đạt phải từ 0 đến 10.")]
    public double? PassScore { get; init; }
}

public sealed class CreateExamSessionInput : ExamSessionInput
{
    [Required(ErrorMessage = "Vui lòng nhập mã đợt thi.")]
    public string SessionId { get; init; } = string.Empty;
}
