using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ContosoDashboard.Models;

public class DocumentActivity
{
    public int DocumentActivityId { get; set; }
    public int? DocumentId { get; set; }
    [Required, MaxLength(255)]
    public string DocumentIdentifier { get; set; } = string.Empty;
    [Required]
    public int ActorUserId { get; set; }
    public DocumentActivityAction Action { get; set; }
    public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;
    [MaxLength(1000)]
    public string? Details { get; set; }
    [ForeignKey(nameof(DocumentId))]
    public Document? Document { get; set; }
    [ForeignKey(nameof(ActorUserId))]
    public User Actor { get; set; } = null!;
}
