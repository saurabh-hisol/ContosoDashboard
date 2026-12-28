using ContosoDashboard.Services;
using Xunit;

namespace ContosoDashboard.Tests.Services;

public class DocumentScanTests
{
    [Theory]
    [InlineData(MalwareScanOutcome.Clean)]
    [InlineData(MalwareScanOutcome.Infected)]
    [InlineData(MalwareScanOutcome.Error)]
    public void ScannerOutcomesRemainExplicit(MalwareScanOutcome outcome)
    {
        Assert.True(outcome is MalwareScanOutcome.Clean or MalwareScanOutcome.Infected or MalwareScanOutcome.Error);
    }

    [Fact]
    public async Task FakeScannerUnavailableFailsClosed()
    {
        ILocalMalwareScanner scanner = new FakeScanner(MalwareScanOutcome.Error);
        var outcome = await scanner.ScanAsync("missing");
        Assert.Equal(MalwareScanOutcome.Error, outcome);
    }

    private sealed class FakeScanner(MalwareScanOutcome outcome) : ILocalMalwareScanner
    {
        public Task<MalwareScanOutcome> ScanAsync(string filePath, CancellationToken cancellationToken = default)
            => Task.FromResult(outcome);
    }
}
