using System.ComponentModel.DataAnnotations;

namespace _2321050056_NgoGiaLoc_baithiPTPMQL.Models;

public sealed class NumberSequence
{
    [Key]
    public string Prefix { get; set; } = string.Empty;

    public int LastNumber { get; set; }
}
