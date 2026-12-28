namespace ContosoDashboard.Services;

public interface IDocumentStorageService
{
    Task<string> StageAsync(Stream content, string quarantineKey, CancellationToken cancellationToken = default);
    Task<string> PromoteAsync(string quarantineKey, CancellationToken cancellationToken = default);
    Task<Stream?> OpenAsync(string storageKey, bool quarantine = false, CancellationToken cancellationToken = default);
    Task DeleteAsync(string storageKey, bool quarantine = false, CancellationToken cancellationToken = default);
}
