using System.Security.Claims;
using Bunit;
using ContosoDashboard.Models;
using ContosoDashboard.Pages;
using ContosoDashboard.Services;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace ContosoDashboard.Tests.Pages;

public class DocumentsTests : TestContext
{
    [Fact]
    public void UploadFailureDoesNotBreakRefresh()
    {
        var service = new TestDocumentService { Fail = false };
        var logger = new TestLogger();
        Services.AddSingleton<IDocumentService>(service);
        Services.AddSingleton<AuthenticationStateProvider>(new TestAuthenticationStateProvider());
        Services.AddSingleton<ILogger<Documents>>(logger);
        var component = RenderComponent<Documents>();
        component.Find("input.form-control").Change("Test upload");

        component.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromText("test", "test.txt"));

        component.WaitForAssertion(() => Assert.Contains("Upload could not be completed safely.", component.Markup));
        Assert.Single(logger.Errors);
        Assert.False(component.Find("button").HasAttribute("disabled"));
        component.Find("button").Click();
        Assert.Equal(3, service.LoadCount);
    }

    [Fact]
    public void LoadFailureShowsSafeErrorAndRefreshRecovers()
    {
        var service = new TestDocumentService();
        var logger = new TestLogger();
        Services.AddSingleton<IDocumentService>(service);
        Services.AddSingleton<AuthenticationStateProvider>(new TestAuthenticationStateProvider());
        Services.AddSingleton<ILogger<Documents>>(logger);

        var component = RenderComponent<Documents>();

        component.WaitForAssertion(() =>
            Assert.Contains("Documents could not be loaded", component.Find("[role=alert]").TextContent));
        Assert.DoesNotContain("private database details", component.Markup);
        Assert.DoesNotContain("Loading...", component.Markup);
        Assert.Single(logger.Errors);

        service.Fail = false;
        component.Find("button").Click();

        component.WaitForAssertion(() => Assert.Contains("Recovered document", component.Markup));
        Assert.Empty(component.FindAll("[role=alert]"));
        Assert.Equal(2, service.LoadCount);
    }

    private sealed class TestAuthenticationStateProvider : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync()
            => Task.FromResult(new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, "4")], "Test"))));
    }

    private sealed class TestLogger : ILogger<Documents>
    {
        public List<Exception> Errors { get; } = new();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state,
            Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (exception != null) Errors.Add(exception);
        }
    }

    private sealed class TestDocumentService : IDocumentService
    {
        public bool Fail { get; set; } = true;
        public int LoadCount { get; private set; }
        public Task<List<Document>> ListAccessibleAsync(int userId, CancellationToken cancellationToken = default)
        {
            LoadCount++;
            if (Fail) throw new InvalidOperationException("private database details");
            return Task.FromResult(new List<Document> { new() { Title = "Recovered document" } });
        }
        public Task<UploadResult> UploadAsync(int userId, Stream content, string originalFileName,
            string suppliedContentType, string title, string category, string? description,
            IEnumerable<string>? tags, int? projectId, int? taskId, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
        public Task<ScanStatusResult?> GetScanStatusAsync(int userId, int documentId,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<UploadResult> ReplaceContentAsync(int userId, int documentId, Stream content,
            string originalFileName, string suppliedContentType, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }
}
