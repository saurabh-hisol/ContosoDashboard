using ContosoDashboard.Data;
using ContosoDashboard.Models;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ContosoDashboard.Tests.Services;

public class DocumentSqlMappingTests
{
    [Fact]
    public void ScanJobEnumsUseTextValuesFromSqlSchema()
    {
        using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer("Server=(localdb)\\mssqllocaldb;Database=ContosoDashboard;Trusted_Connection=True")
            .Options);
        var entity = db.Model.FindEntityType(typeof(DocumentScanJob))!;

        var operation = entity.FindProperty(nameof(DocumentScanJob.Operation))!.GetTypeMapping().Converter!;
        var status = entity.FindProperty(nameof(DocumentScanJob.Status))!.GetTypeMapping().Converter!;

        Assert.Equal("Upload", operation.ConvertToProvider(DocumentScanOperation.Upload));
        Assert.Equal(DocumentScanOperation.Replace, operation.ConvertFromProvider("Replace"));
        Assert.Equal("Pending", status.ConvertToProvider(DocumentScanJobStatus.Pending));
        Assert.Equal(DocumentScanJobStatus.Processing, status.ConvertFromProvider("Processing"));
    }
}
