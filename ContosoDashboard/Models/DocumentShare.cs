using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ContosoDashboard.Models;

public class DocumentShare
{
    public int DocumentShareId { get; set; }
    [Required]
    public int DocumentId { get; set; }
    [Required]
    public int GrantedByUserId { get; set; }
    public int? RecipientUserId { get; set; }
    [MaxLength(100)]
    public string? RecipientDepartment { get; set; }
    public DateTime GrantedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? RevokedAtUtc { get; set; }
    public Document Document { get; set; } = null!;
    [ForeignKey(nameof(GrantedByUserId))]
    public User GrantedBy { get; set; } = null!;
    [ForeignKey(nameof(RecipientUserId))]
    public User? RecipientUser { get; set; }
}
