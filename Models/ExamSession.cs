using System.ComponentModel.DataAnnotations;

namespace _2321050056_NgoGiaLoc_baithiPTPMQL.Models;

public sealed class ExamSession
{
    public const double DefaultPassScore = 5.0;

    [Key]
    public string SessionId { get; set; } = string.Empty;

    [Required]
    public string SessionName { get; set; } = string.Empty;

    public DateTime ExamDate { get; set; }

    [Range(0d, 10d)]
    public double PassScore { get; set; } = DefaultPassScore;
}
