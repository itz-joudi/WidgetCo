using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace WidgetCo.Infrastructure.Sql;

/// <summary>
/// Used only by the `dotnet ef` tool (migrations add / script). Creating a migration needs no database
/// connection, so no password is required here. To apply migrations to a real database, set WIDGETCO_SQL.
/// </summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<WidgetCoDbContext>
{
    public WidgetCoDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("WIDGETCO_SQL")
            ?? "Server=localhost,1433;Database=WidgetCo;TrustServerCertificate=True";

        return new WidgetCoDbContext(new DbContextOptionsBuilder<WidgetCoDbContext>()
            .UseSqlServer(connectionString)
            .Options);
    }
}
