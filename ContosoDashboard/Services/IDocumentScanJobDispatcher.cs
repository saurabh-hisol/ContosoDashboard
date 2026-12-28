namespace ContosoDashboard.Services;

public interface IDocumentScanJobDispatcher
{
    Task DispatchAsync(Guid scanJobId, CancellationToken cancellationToken = default);
}
