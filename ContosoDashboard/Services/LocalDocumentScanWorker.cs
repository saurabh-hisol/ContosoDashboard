using ContosoDashboard.Data;
using ContosoDashboard.Models;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;

namespace ContosoDashboard.Services;

public class LocalDocumentScanWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<LocalDocumentScanWorker> _logger;

    public LocalDocumentScanWorker(IServiceScopeFactory scopeFactory, ILogger<LocalDocumentScanWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessNextAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Local document scan worker iteration failed.");
            }
            await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
        }
    }

    private async Task ProcessNextAsync(CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var storage = scope.ServiceProvider.GetRequiredService<IDocumentStorageService>();
        var scanner = scope.ServiceProvider.GetRequiredService<ILocalMalwareScanner>();

        var job = await db.DocumentScanJobs
            .Include(j => j.Document)
            .Where(j => j.Status == DocumentScanJobStatus.Pending ||
                        j.Status == DocumentScanJobStatus.Processing)
            .OrderBy(j => j.RequestedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);
        if (job == null) return;
        var latestGeneration = await db.DocumentScanJobs
            .Where(j => j.DocumentId == job.DocumentId)
            .MaxAsync(j => j.Generation, cancellationToken);
        if (latestGeneration != job.Generation)
        {
            job.Status = DocumentScanJobStatus.Failed;
            job.FailureCode = "StaleGeneration";
            job.CompletedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
            return;
        }

        job.Status = DocumentScanJobStatus.Processing;
        job.AttemptCount++;
        await db.SaveChangesAsync(cancellationToken);

        await using var stream = await storage.OpenAsync(job.QuarantineKey, quarantine: true, cancellationToken);
        if (stream == null)
        {
            await FailAsync(db, storage, job, "StorageUnavailable", cancellationToken);
            return;
        }

        var tempPath = Path.Combine(Path.GetTempPath(), $"contoso-scan-{job.DocumentScanJobId:N}");
        try
        {
            await using (var file = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                await stream.CopyToAsync(file, cancellationToken);
            await using (var hashStream = File.OpenRead(tempPath))
            {
                var hash = await SHA256.HashDataAsync(hashStream, cancellationToken);
                var actual = Convert.ToHexString(hash).ToLowerInvariant();
                if (!string.Equals(actual, job.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    await FailAsync(db, storage, job, "ContentMismatch", cancellationToken);
                    return;
                }
            }

            var outcome = await scanner.ScanAsync(tempPath, cancellationToken);
            if (outcome == MalwareScanOutcome.Clean)
            {
                var finalKey = await storage.PromoteAsync(job.QuarantineKey, cancellationToken);
                var oldKey = job.Document.StorageKey;
                job.Status = DocumentScanJobStatus.Clean;
                job.CompletedAtUtc = DateTime.UtcNow;
                job.Document.StorageKey = finalKey;
                job.Document.AvailabilityStatus = DocumentAvailabilityStatus.Available;
                job.Document.UpdatedAtUtc = DateTime.UtcNow;
                await db.SaveChangesAsync(cancellationToken);
                if (job.Operation == DocumentScanOperation.Replace &&
                    !string.IsNullOrEmpty(oldKey) &&
                    oldKey != finalKey)
                    await storage.DeleteAsync(oldKey, quarantine: false, cancellationToken);
            }
            else if (outcome == MalwareScanOutcome.Infected)
            {
                job.Status = DocumentScanJobStatus.Rejected;
                job.FailureCode = "MalwareDetected";
                job.CompletedAtUtc = DateTime.UtcNow;
                if (job.Operation == DocumentScanOperation.Upload)
                    job.Document.AvailabilityStatus = DocumentAvailabilityStatus.Rejected;
                await storage.DeleteAsync(job.QuarantineKey, quarantine: true, cancellationToken);
                await db.SaveChangesAsync(cancellationToken);
            }
            else
            {
                await FailAsync(db, storage, job, "ScanUnavailable", cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            await FailAsync(db, storage, job, "ScanUnavailable", cancellationToken);
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }
    }

    private static async Task FailAsync(ApplicationDbContext db, IDocumentStorageService storage,
        DocumentScanJob job, string failureCode, CancellationToken cancellationToken)
    {
        job.Status = DocumentScanJobStatus.Failed;
        job.FailureCode = failureCode;
        job.CompletedAtUtc = DateTime.UtcNow;
        if (job.Operation == DocumentScanOperation.Upload)
            job.Document.AvailabilityStatus = DocumentAvailabilityStatus.Failed;
        await storage.DeleteAsync(job.QuarantineKey, quarantine: true, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }
}
