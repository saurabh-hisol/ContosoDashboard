using System.ComponentModel.DataAnnotations;

namespace ContosoDashboard.Models;

public class DocumentScanJob
{
    [Key]
    public Guid DocumentScanJobId { get; set; } = Guid.NewGuid();
    [Required]
    public int DocumentId { get; set; }
    public DocumentScanOperation Operation { get; set; }
    public int Generation { get; set; } = 1;
    [Required, MaxLength(255)]
    public string QuarantineKey { get; set; } = string.Empty;
    [Required, StringLength(64, MinimumLength = 64)]
    public string Sha256 { get; set; } = string.Empty;
    public DocumentScanJobStatus Status { get; set; } = DocumentScanJobStatus.Pending;
    public DateTime RequestedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? EnqueuedAtUtc { get; set; }
    public int AttemptCount { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    [MaxLength(64)]
    public string? FailureCode { get; set; }
    public Document Document { get; set; } = null!;
}
