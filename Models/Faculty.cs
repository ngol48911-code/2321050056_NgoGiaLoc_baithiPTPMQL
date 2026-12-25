using System.ComponentModel.DataAnnotations;

namespace _2321050056_NgoGiaLoc_baithiPTPMQL.Models;

public sealed class Faculty
{
    public string FacultyId { get; set; } = string.Empty;

    [Required]
    public string FacultyName { get; set; } = string.Empty;
}
