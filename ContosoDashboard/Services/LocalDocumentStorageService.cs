using System.Security.Cryptography;

namespace ContosoDashboard.Services;

public class LocalDocumentStorageService : IDocumentStorageService
{
    private readonly string _quarantineRoot;
    private readonly string _finalRoot;

    public LocalDocumentStorageService(IConfiguration configuration)
    {
        var root = configuration["Documents:StorageRoot"];
        if (string.IsNullOrWhiteSpace(root))
            root = Path.Combine(AppContext.BaseDirectory, "DocumentStorage");
        _quarantineRoot = Path.Combine(root, "quarantine");
        _finalRoot = Path.Combine(root, "final");
        Directory.CreateDirectory(_quarantineRoot);
        Directory.CreateDirectory(_finalRoot);
    }

    private static void ValidateKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key) || key.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new InvalidOperationException("Invalid storage key.");
        if (key.Contains('/') || key.Contains('\\') || key.Length > 255)
            throw new InvalidOperationException("Invalid storage key.");
    }

    public async Task<string> StageAsync(Stream content, string quarantineKey, CancellationToken cancellationToken = default)
    {
        ValidateKey(quarantineKey);
        var path = Path.Combine(_quarantineRoot, quarantineKey);
        await using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await content.CopyToAsync(output, cancellationToken);
        return quarantineKey;
    }

    public async Task<string> PromoteAsync(string quarantineKey, CancellationToken cancellationToken = default)
    {
        ValidateKey(quarantineKey);
        var source = Path.Combine(_quarantineRoot, quarantineKey);
        var finalKey = Guid.NewGuid().ToString("N");
        var destination = Path.Combine(_finalRoot, finalKey);
        if (!File.Exists(source)) throw new FileNotFoundException("Quarantined content not found.");
        await Task.Run(() => File.Move(source, destination, overwrite: false), cancellationToken);
        return finalKey;
    }

    public Task<Stream?> OpenAsync(string storageKey, bool quarantine = false, CancellationToken cancellationToken = default)
    {
        ValidateKey(storageKey);
        var path = Path.Combine(quarantine ? _quarantineRoot : _finalRoot, storageKey);
        return Task.FromResult<Stream?>(File.Exists(path)
            ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read)
            : null);
    }

    public Task DeleteAsync(string storageKey, bool quarantine = false, CancellationToken cancellationToken = default)
    {
        ValidateKey(storageKey);
        var path = Path.Combine(quarantine ? _quarantineRoot : _finalRoot, storageKey);
        if (File.Exists(path)) File.Delete(path);
        return Task.CompletedTask;
    }
}
