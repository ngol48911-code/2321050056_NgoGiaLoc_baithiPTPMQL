using System.ComponentModel.DataAnnotations;

namespace _2321050056_NgoGiaLoc_baithiPTPMQL.Models.Crud;

public class FacultyInput
{
    [Required(ErrorMessage = "Vui lòng nhập tên khoa.")]
    public string FacultyName { get; init; } = string.Empty;
}

public sealed class CreateFacultyInput : FacultyInput
{
    [Required(ErrorMessage = "Vui lòng nhập mã khoa.")]
    public string FacultyId { get; init; } = string.Empty;
}
