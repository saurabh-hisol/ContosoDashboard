using System.ComponentModel.DataAnnotations;

namespace ContosoDashboard.Models;

public class DocumentTag
{
    public int DocumentTagId { get; set; }
    [Required]
    public int DocumentId { get; set; }
    [Required, MaxLength(50)]
    public string Value { get; set; } = string.Empty;
    [Required, MaxLength(50)]
    public string NormalizedValue { get; set; } = string.Empty;
    public Document Document { get; set; } = null!;
}
