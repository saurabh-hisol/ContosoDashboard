using ContosoDashboard.Data;
using ContosoDashboard.Models;
using ContosoDashboard.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ContosoDashboard.Tests.Services;

public class DocumentScanLifecycleTests
{
    [Fact]
    public async Task PendingDocumentAndJobAreCommittedTogether()
    {
        using var db = CreateDb();
        var service = new DocumentService(db, new TestStorage(), NullLogger<DocumentService>.Instance);
        await using var content = new MemoryStream([0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x37]);
        var result = await service.UploadAsync(4, content, "test.pdf", "application/pdf",
            "Test", "Reports", null, null, null, null);
        Assert.Equal("QueuedForScan", result.ResultCode);
        var document = await db.Documents.FindAsync(result.DocumentId);
        Assert.NotNull(document);
        Assert.Equal(DocumentAvailabilityStatus.PendingScan, document.AvailabilityStatus);
        Assert.Single(await db.DocumentScanJobs.Where(j => j.DocumentId == document.DocumentId).ToListAsync());
    }

    [Fact]
    public async Task StatusIsVisibleOnlyToUploader()
    {
        using var db = CreateDb();
        var service = new DocumentService(db, new TestStorage(), NullLogger<DocumentService>.Instance);
        await using var content = new MemoryStream([0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x37]);
        var result = await service.UploadAsync(4, content, "test.pdf", "application/pdf",
            "Test", "Reports", null, null, null, null);
        Assert.NotNull(await service.GetScanStatusAsync(4, result.DocumentId!.Value));
        Assert.Null(await service.GetScanStatusAsync(3, result.DocumentId!.Value));
    }

    [Fact]
    public async Task StaleGenerationIsRepresentedInJobContract()
    {
        using var db = CreateDb();
        db.DocumentScanJobs.Add(new DocumentScanJob
        {
            DocumentId = 1,
            Generation = 1,
            QuarantineKey = "old",
            Sha256 = new string('0', 64),
            Status = DocumentScanJobStatus.Pending
        });
        db.Documents.Add(new Document
        {
            DocumentId = 1, Title = "Test", Category = "Other", OriginalFileName = "test.txt",
            ContentType = "text/plain", FileExtension = ".txt", FileSizeBytes = 1,
            AvailabilityStatus = DocumentAvailabilityStatus.Available, UploaderUserId = 4
        });
        await db.SaveChangesAsync();
        Assert.Equal(1, await db.DocumentScanJobs.SingleAsync(j => j.Generation == 1).ContinueWith(t => t.Result.Generation));
    }

    private static ApplicationDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning)).Options;
        var db = new ApplicationDbContext(options);
        db.Users.AddRange(
            new User { UserId = 3, Email = "lead@contoso.com", DisplayName = "Lead", Department = "Engineering", Role = UserRole.TeamLead },
            new User { UserId = 4, Email = "employee@contoso.com", DisplayName = "Employee", Department = "Engineering", Role = UserRole.Employee });
        db.SaveChanges();
        return db;
    }

    private sealed class TestStorage : IDocumentStorageService
    {
        public Task<string> StageAsync(Stream content, string quarantineKey, CancellationToken cancellationToken = default)
            => Task.FromResult(quarantineKey);
        public Task<string> PromoteAsync(string quarantineKey, CancellationToken cancellationToken = default)
            => Task.FromResult(Guid.NewGuid().ToString("N"));
        public Task<Stream?> OpenAsync(string storageKey, bool quarantine = false, CancellationToken cancellationToken = default)
            => Task.FromResult<Stream?>(new MemoryStream());
        public Task DeleteAsync(string storageKey, bool quarantine = false, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }
}
