using System.Text;
using ContosoDashboard.Data;
using ContosoDashboard.Models;
using ContosoDashboard.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ContosoDashboard.Tests.Services;

public class DocumentUploadTests
{
    [Fact]
    public async Task UploadAcceptsNonSeekableBrowserStream()
    {
        using var db = CreateDb();
        var service = CreateService(db);
        await using var content = new NonSeekableStream(Encoding.ASCII.GetBytes("%PDF-1.7"));

        var result = await service.UploadAsync(4, content, "browser.pdf", "application/pdf",
            "Browser", "Reports", null, null, null, null);

        Assert.Equal("QueuedForScan", result.ResultCode);
    }

    [Fact]
    public async Task UploadRejectsOversizedNonSeekableStream()
    {
        using var db = CreateDb();
        var service = CreateService(db);
        await using var content = new NonSeekableStream(new byte[25_000_002]);

        var result = await service.UploadAsync(4, content, "large.pdf", "application/pdf",
            "Large", "Reports", null, null, null, null);

        Assert.Equal("FileTooLarge", result.ResultCode);
        Assert.Equal(25_000_001, content.BytesRead);
        Assert.Empty(db.Documents);
    }

    [Fact]
    public async Task UploadRejectsOversizedFile()
    {
        using var db = CreateDb();
        var service = CreateService(db);
        await using var content = new MemoryStream(new byte[25_000_001]);
        var result = await service.UploadAsync(4, content, "large.pdf", "application/pdf",
            "Large", "Reports", null, null, null, null);
        Assert.Equal("FileTooLarge", result.ResultCode);
    }

    [Fact]
    public async Task UploadAcceptsExactDecimalSizeBoundary()
    {
        using var db = CreateDb();
        var service = CreateService(db);
        var contentBytes = new byte[25_000_000];
        Encoding.ASCII.GetBytes("%PDF-1.7").CopyTo(contentBytes, 0);
        await using var content = new MemoryStream(contentBytes);
        var result = await service.UploadAsync(4, content, "boundary.pdf", "application/pdf",
            "Boundary", "Reports", null, null, null, null);
        Assert.Equal("QueuedForScan", result.ResultCode);
        Assert.True(result.DocumentId.HasValue);
    }

    [Fact]
    public async Task UploadRejectsUnsupportedType()
    {
        using var db = CreateDb();
        var service = CreateService(db);
        await using var content = new MemoryStream(Encoding.ASCII.GetBytes("MZ"));
        var result = await service.UploadAsync(4, content, "program.exe", "application/octet-stream",
            "Bad", "Other", null, null, null, null);
        Assert.Equal("UnsupportedType", result.ResultCode);
    }

    private static ApplicationDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)).Options;
        var db = new ApplicationDbContext(options);
        db.Users.Add(new User { UserId = 4, Email = "ni.kang@contoso.com", DisplayName = "Ni Kang",
            Department = "Engineering", Role = UserRole.Employee });
        db.SaveChanges();
        return db;
    }

    private static DocumentService CreateService(ApplicationDbContext db)
        => new(db, new TestStorage(), NullLogger<DocumentService>.Instance);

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

    private sealed class NonSeekableStream(byte[] bytes) : MemoryStream(bytes)
    {
        public override bool CanSeek => false;
        public override long Length => throw new NotSupportedException();
        public long BytesRead { get; private set; }
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer,
            CancellationToken cancellationToken = default)
        {
            var count = await base.ReadAsync(buffer, cancellationToken);
            BytesRead += count;
            return count;
        }
    }
}
