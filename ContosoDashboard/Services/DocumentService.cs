using System.Security.Cryptography;
using ContosoDashboard.Data;
using ContosoDashboard.Models;
using Microsoft.EntityFrameworkCore;

namespace ContosoDashboard.Services;

public class DocumentService : IDocumentService
{
    public const long MaximumFileSizeBytes = 25_000_000;
    public const int MaximumTagCount = 20;
    public const int MaximumTagLength = 50;

    private static readonly HashSet<string> Categories = new(StringComparer.Ordinal)
    {
        "Project Documents", "Team Resources", "Personal Files", "Reports", "Presentations", "Other"
    };

    private static readonly Dictionary<string, (string[] Types, string[] Signatures)> AllowedTypes =
        new(StringComparer.OrdinalIgnoreCase)
        {
            [".pdf"] = (["application/pdf"], ["255044462D"]),
            [".doc"] = (["application/msword"], []),
            [".docx"] = (["application/vnd.openxmlformats-officedocument.wordprocessingml.document"], ["504B0304"]),
            [".xls"] = (["application/vnd.ms-excel"], []),
            [".xlsx"] = (["application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"], ["504B0304"]),
            [".ppt"] = (["application/vnd.ms-powerpoint"], []),
            [".pptx"] = (["application/vnd.openxmlformats-officedocument.presentationml.presentation"], ["504B0304"]),
            [".txt"] = (["text/plain"], []),
            [".jpg"] = (["image/jpeg"], ["FFD8FF"]),
            [".jpeg"] = (["image/jpeg"], ["FFD8FF"]),
            [".png"] = (["image/png"], ["89504E470D0A1A0A"])
        };

    private readonly ApplicationDbContext _db;
    private readonly IDocumentStorageService _storage;
    private readonly ILogger<DocumentService> _logger;

    public DocumentService(ApplicationDbContext db, IDocumentStorageService storage, ILogger<DocumentService> logger)
    {
        _db = db;
        _storage = storage;
        _logger = logger;
    }

    public async Task<UploadResult> UploadAsync(int userId, Stream content, string originalFileName,
        string suppliedContentType, string title, string category, string? description,
        IEnumerable<string>? tags, int? projectId, int? taskId,
        CancellationToken cancellationToken = default)
    {
        if (await _db.Users.FindAsync(new object[] { userId }, cancellationToken) == null)
            return new UploadResult("OperationFailed");
        if (string.IsNullOrWhiteSpace(title)) return new UploadResult("OperationFailed");
        if (!Categories.Contains(category)) return new UploadResult("OperationFailed");

        if (projectId.HasValue && await _db.Projects.FindAsync(new object[] { projectId.Value }, cancellationToken) == null)
            return new UploadResult("AssociationNotAllowed");
        if (taskId.HasValue)
        {
            var task = await _db.Tasks.FindAsync(new object[] { taskId.Value }, cancellationToken);
            if (task == null || (projectId.HasValue && task.ProjectId != projectId))
                return new UploadResult("AssociationNotAllowed");
            if (!projectId.HasValue) projectId = task.ProjectId;
        }
        if (projectId.HasValue && !await CanContributeToProjectAsync(userId, projectId.Value))
            return new UploadResult("AssociationNotAllowed");

        var extension = Path.GetExtension(originalFileName).ToLowerInvariant();
        if (!AllowedTypes.TryGetValue(extension, out var typeRules))
            return new UploadResult("UnsupportedType");

        if (content.CanSeek && content.Length > MaximumFileSizeBytes)
            return new UploadResult("FileTooLarge");

        using var buffer = new MemoryStream();
        var copyBlock = new byte[81920];
        int copied;
        while ((copied = await content.ReadAsync(copyBlock.AsMemory(
            0, (int)Math.Min(copyBlock.Length, MaximumFileSizeBytes + 1 - buffer.Length)), cancellationToken)) > 0)
        {
            await buffer.WriteAsync(copyBlock.AsMemory(0, copied), cancellationToken);
            if (buffer.Length > MaximumFileSizeBytes) return new UploadResult("FileTooLarge");
        }
        if (buffer.Length == 0) return new UploadResult("OperationFailed");
        buffer.Position = 0;

        var derivedType = typeRules.Types[0];
        if (!string.IsNullOrWhiteSpace(suppliedContentType) &&
            !string.Equals(suppliedContentType.Split(';')[0].Trim(), derivedType, StringComparison.OrdinalIgnoreCase))
        {
            return new UploadResult("UnsupportedType");
        }
        var signature = await ReadSignatureAsync(buffer);
        if (typeRules.Signatures.Length > 0 &&
            !typeRules.Signatures.Any(expected => signature.StartsWith(expected, StringComparison.OrdinalIgnoreCase)))
            return new UploadResult("UnsupportedType");

        var normalizedTags = NormalizeTags(tags);
        if (normalizedTags.Count > MaximumTagCount) return new UploadResult("OperationFailed");

        buffer.Position = 0;
        var quarantineKey = Guid.NewGuid().ToString("N");
        using (var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
        {
            var block = new byte[81920];
            int read;
            while ((read = await buffer.ReadAsync(block, cancellationToken)) > 0)
                sha.AppendData(block, 0, read);
            var sha256 = Convert.ToHexString(sha.GetHashAndReset()).ToLowerInvariant();
            buffer.Position = 0;

            await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
            try
            {
                await _storage.StageAsync(buffer, quarantineKey, cancellationToken);
                var document = new Document
                {
                    Title = title.Trim(),
                    Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
                    Category = category,
                    OriginalFileName = SafeFileName(originalFileName),
                    ContentType = derivedType,
                    FileExtension = extension,
                    FileSizeBytes = buffer.Length,
                    AvailabilityStatus = DocumentAvailabilityStatus.PendingScan,
                    UploaderUserId = userId,
                    UploadedAtUtc = DateTime.UtcNow,
                    ProjectId = projectId,
                    TaskId = taskId,
                    UpdatedAtUtc = DateTime.UtcNow
                };
                _db.Documents.Add(document);
                await _db.SaveChangesAsync(cancellationToken);

                foreach (var tag in normalizedTags)
                {
                    _db.DocumentTags.Add(new DocumentTag
                    {
                        DocumentId = document.DocumentId,
                        Value = tag,
                        NormalizedValue = tag.ToUpperInvariant()
                    });
                }

                var job = new DocumentScanJob
                {
                    DocumentId = document.DocumentId,
                    Operation = DocumentScanOperation.Upload,
                    Generation = 1,
                    QuarantineKey = quarantineKey,
                    Sha256 = sha256,
                    Status = DocumentScanJobStatus.Pending,
                    RequestedAtUtc = DateTime.UtcNow,
                    AttemptCount = 0
                };
                _db.DocumentScanJobs.Add(job);
                await _db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                _logger.LogInformation("Document {DocumentId} staged for scan.", document.DocumentId);
                return new UploadResult("QueuedForScan", "Pending", document.DocumentId);
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);
                await _storage.DeleteAsync(quarantineKey, quarantine: true, cancellationToken);
                return new UploadResult("OperationFailed");
            }
        }
    }

    public async Task<ScanStatusResult?> GetScanStatusAsync(int userId, int documentId,
        CancellationToken cancellationToken = default)
    {
        var document = await _db.Documents
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.DocumentId == documentId, cancellationToken);
        if (document == null || document.UploaderUserId != userId)
            return null;
        var job = await _db.DocumentScanJobs
            .AsNoTracking()
            .Where(j => j.DocumentId == documentId)
            .OrderByDescending(j => j.Generation)
            .FirstOrDefaultAsync(cancellationToken);
        var status = document.AvailabilityStatus switch
        {
            DocumentAvailabilityStatus.Available => "Available",
            DocumentAvailabilityStatus.PendingScan => job?.Status == DocumentScanJobStatus.Processing ? "Processing" : "Pending",
            DocumentAvailabilityStatus.Rejected => "Rejected",
            _ => "Failed"
        };
        return new ScanStatusResult(status, document.AvailabilityStatus == DocumentAvailabilityStatus.PendingScan ? null : job?.FailureCode);
    }

    public async Task<UploadResult> ReplaceContentAsync(int userId, int documentId, Stream content,
        string originalFileName, string suppliedContentType, CancellationToken cancellationToken = default)
    {
        var document = await _db.Documents.FirstOrDefaultAsync(d => d.DocumentId == documentId, cancellationToken);
        if (document == null || document.UploaderUserId != userId)
            return new UploadResult("OperationFailed");
        if (document.AvailabilityStatus != DocumentAvailabilityStatus.Available)
            return new UploadResult("OperationFailed");

        var upload = await UploadReplacementAsync(userId, document, content, originalFileName,
            suppliedContentType, cancellationToken);
        return upload;
    }

    private async Task<UploadResult> UploadReplacementAsync(int userId, Document document, Stream content,
        string originalFileName, string suppliedContentType, CancellationToken cancellationToken)
    {
        var extension = Path.GetExtension(originalFileName).ToLowerInvariant();
        if (!AllowedTypes.TryGetValue(extension, out var typeRules))
            return new UploadResult("UnsupportedType");
        if (content.CanSeek && content.Length > MaximumFileSizeBytes)
            return new UploadResult("FileTooLarge");

        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken);
        if (buffer.Length > MaximumFileSizeBytes) return new UploadResult("FileTooLarge");
        var derivedType = typeRules.Types[0];
        if (!string.IsNullOrWhiteSpace(suppliedContentType) &&
            !string.Equals(suppliedContentType.Split(';')[0].Trim(), derivedType, StringComparison.OrdinalIgnoreCase))
            return new UploadResult("UnsupportedType");
        buffer.Position = 0;
        var signature = await ReadSignatureAsync(buffer);
        if (typeRules.Signatures.Length > 0 &&
            !typeRules.Signatures.Any(expected => signature.StartsWith(expected, StringComparison.OrdinalIgnoreCase)))
            return new UploadResult("UnsupportedType");

        buffer.Position = 0;
        var hash = await SHA256.HashDataAsync(buffer, cancellationToken);
        buffer.Position = 0;
        var quarantineKey = Guid.NewGuid().ToString("N");
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await _storage.StageAsync(buffer, quarantineKey, cancellationToken);
            var generation = await _db.DocumentScanJobs
                .Where(j => j.DocumentId == document.DocumentId)
                .MaxAsync(j => (int?)j.Generation, cancellationToken) ?? 0;
            var job = new DocumentScanJob
            {
                DocumentId = document.DocumentId,
                Operation = DocumentScanOperation.Replace,
                Generation = generation + 1,
                QuarantineKey = quarantineKey,
                Sha256 = Convert.ToHexString(hash).ToLowerInvariant(),
                Status = DocumentScanJobStatus.Pending,
                RequestedAtUtc = DateTime.UtcNow
            };
            _db.DocumentScanJobs.Add(job);
            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new UploadResult("QueuedForScan", "Pending", document.DocumentId);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            await _storage.DeleteAsync(quarantineKey, quarantine: true, cancellationToken);
            return new UploadResult("OperationFailed");
        }
    }

    public async Task<List<Document>> ListAccessibleAsync(int userId, CancellationToken cancellationToken = default)
    {
        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == userId, cancellationToken);
        if (user == null) return new List<Document>();

        var projectIds = await _db.ProjectMembers.AsNoTracking()
            .Where(pm => pm.UserId == userId)
            .Select(pm => pm.ProjectId)
            .ToListAsync(cancellationToken);
        var managedProjectIds = await _db.Projects.AsNoTracking()
            .Where(p => p.ProjectManagerId == userId)
            .Select(p => p.ProjectId)
            .ToListAsync(cancellationToken);
        var shares = await _db.DocumentShares.AsNoTracking()
            .Where(s => s.RevokedAtUtc == null &&
                (s.RecipientUserId == userId ||
                 (s.RecipientDepartment != null && s.RecipientDepartment == user.Department)))
            .Select(s => s.DocumentId)
            .ToListAsync(cancellationToken);

        var query = _db.Documents.AsNoTracking()
            .Where(d => d.AvailabilityStatus == DocumentAvailabilityStatus.Available &&
                (d.UploaderUserId == userId ||
                 projectIds.Contains(d.ProjectId ?? -1) ||
                 managedProjectIds.Contains(d.ProjectId ?? -1) ||
                 shares.Contains(d.DocumentId) ||
                 user.Role == UserRole.Administrator ||
                 (user.Role == UserRole.TeamLead && d.Uploader.Department == user.Department)))
            .Include(d => d.Uploader)
            .Include(d => d.Project)
            .Include(d => d.Tags)
            .OrderByDescending(d => d.UploadedAtUtc);

        return await query.Take(500).ToListAsync(cancellationToken);
    }

    private async Task<bool> CanContributeToProjectAsync(int userId, int projectId)
    {
        var user = await _db.Users.FindAsync(userId);
        if (user == null) return false;
        if (user.Role == UserRole.Administrator) return true;
        var project = await _db.Projects.FindAsync(projectId);
        if (project?.ProjectManagerId == userId) return true;
        return await _db.ProjectMembers.AnyAsync(pm => pm.ProjectId == projectId && pm.UserId == userId);
    }

    private static List<string> NormalizeTags(IEnumerable<string>? tags)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in tags ?? Array.Empty<string>())
        {
            var value = raw.Trim();
            if (value.Length == 0) continue;
            if (value.Length > MaximumTagLength) continue;
            var normalized = value.ToUpperInvariant();
            result.TryAdd(normalized, value);
        }
        return result.Values.Take(MaximumTagCount).ToList();
    }

    private static string SafeFileName(string fileName)
    {
        var name = Path.GetFileName(fileName);
        return string.IsNullOrWhiteSpace(name) ? "document" : name[..Math.Min(name.Length, 255)];
    }

    private static async Task<string> ReadSignatureAsync(MemoryStream buffer)
    {
        var length = (int)Math.Min(buffer.Length, 16);
        var bytes = new byte[length];
        buffer.Position = 0;
        await buffer.ReadAsync(bytes.AsMemory(0, length));
        buffer.Position = 0;
        return Convert.ToHexString(bytes);
    }
}
