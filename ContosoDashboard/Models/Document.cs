using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ContosoDashboard.Models;

public class Document
{
    [Key]
    public int DocumentId { get; set; }
    [Required, MaxLength(255)]
    public string Title { get; set; } = string.Empty;
    [MaxLength(2000)]
    public string? Description { get; set; }
    [Required, MaxLength(50)]
    public string Category { get; set; } = string.Empty;
    [Required, MaxLength(255)]
    public string OriginalFileName { get; set; } = string.Empty;
    [MaxLength(255)]
    public string? StorageKey { get; set; }
    [Required, MaxLength(255)]
    public string ContentType { get; set; } = string.Empty;
    [Required, MaxLength(16)]
    public string FileExtension { get; set; } = string.Empty;
    [Range(1, 25_000_000)]
    public long FileSizeBytes { get; set; }
    public DocumentAvailabilityStatus AvailabilityStatus { get; set; }
    [Required]
    public int UploaderUserId { get; set; }
    public DateTime UploadedAtUtc { get; set; } = DateTime.UtcNow;
    public int? ProjectId { get; set; }
    public int? TaskId { get; set; }
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    [ForeignKey(nameof(UploaderUserId))]
    public virtual User Uploader { get; set; } = null!;
    [ForeignKey(nameof(ProjectId))]
    public virtual Project? Project { get; set; }
    [ForeignKey(nameof(TaskId))]
    public virtual TaskItem? Task { get; set; }
    public virtual ICollection<DocumentTag> Tags { get; set; } = new List<DocumentTag>();
    public virtual ICollection<DocumentShare> Shares { get; set; } = new List<DocumentShare>();
    public virtual ICollection<DocumentActivity> Activities { get; set; } = new List<DocumentActivity>();
    public virtual ICollection<DocumentScanJob> ScanJobs { get; set; } = new List<DocumentScanJob>();
}
