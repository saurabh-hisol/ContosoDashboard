using ContosoDashboard.Models;

namespace ContosoDashboard.Services;

public record UploadResult(string ResultCode, string? DocumentStatus = null, int? DocumentId = null);

public record ScanStatusResult(string Status, string? FailureCode);

public interface IDocumentService
{
    const long MaximumFileSizeBytes = 25_000_000;
    Task<UploadResult> UploadAsync(int userId, Stream content, string originalFileName,
        string suppliedContentType, string title, string category, string? description,
        IEnumerable<string>? tags, int? projectId, int? taskId,
        CancellationToken cancellationToken = default);
    Task<ScanStatusResult?> GetScanStatusAsync(int userId, int documentId, CancellationToken cancellationToken = default);
    Task<List<Document>> ListAccessibleAsync(int userId, CancellationToken cancellationToken = default);
    Task<UploadResult> ReplaceContentAsync(int userId, int documentId, Stream content,
        string originalFileName, string suppliedContentType, CancellationToken cancellationToken = default);
}
