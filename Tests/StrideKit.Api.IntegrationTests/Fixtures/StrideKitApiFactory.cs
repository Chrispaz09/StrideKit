using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using StrideKit.Api.Controllers;
using StrideKit.Infrastructure.Persistence;
using System.Data.Common;

namespace StrideKit.Api.IntegrationTests.Fixtures;

public sealed class StrideKitApiFactory : WebApplicationFactory<ShoeController>
{
    internal const string TestServerName = @"(localdb)\StrideKitTests";
    internal string InitialCatalog { get; } = $"StrideKit_Tests_{Guid.NewGuid():N}";

    internal string ConnectionString => new SqlConnectionStringBuilder
    {
        DataSource = TestServerName,
        InitialCatalog = InitialCatalog,
        IntegratedSecurity = true,
        TrustServerCertificate = true,
        ApplicationName = "StrideKit.Api.IntegrationTests",
        Pooling = false
    }.ConnectionString;

    public StrideKitApiFactory()
    {
        ClientOptions.BaseAddress = new Uri("https://localhost");
        ClientOptions.AllowAutoRedirect = false;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Test failures should not require Windows Event Log write access.
        builder.ConfigureLogging(logging => logging.Services.Configure<LoggerFilterOptions>(options =>
            options.Rules.Add(new LoggerFilterRule("EventLog", null, LogLevel.None, null))));
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:StrideKitDb", ConnectionString);
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<StrideKitDbContext>();
            services.RemoveAll<DbContextOptions>();
            services.RemoveAll<DbContextOptions<StrideKitDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<StrideKitDbContext>>();
            services.AddDbContext<StrideKitDbContext>(options => options
                .UseSqlServer(ConnectionString)
                .AddInterceptors(new ConnectionGuard(this)));
        });
    }

    private Guid? _ownedDatabase;
    private Task? _setup;

    // xUnit runs the cases in this class sequentially. Only database tests trigger setup.
    internal async Task ResetAsync()
    {
        await (_setup ??= CreateDatabaseAsync());
        using var scope = Services.CreateScope();
        var context = VerifiedContext(scope);
        await context.Shoes.ExecuteDeleteAsync();
    }

    private StrideKitDbContext VerifiedContext(IServiceScope scope)
    {
        var context = scope.ServiceProvider.GetRequiredService<StrideKitDbContext>();
        if (!context.Database.IsSqlServer())
            throw new InvalidOperationException("Expected SQL Server.");
        Validate(context.Database.GetDbConnection());
        return context;
    }

    private SqlConnection AdminConnection() => new(new SqlConnectionStringBuilder(ConnectionString)
    {
        InitialCatalog = "master"
    }.ConnectionString);

    private async Task<Guid> DatabaseIdentityAsync(SqlConnection admin)
    {
        using var command = admin.CreateCommand();
        command.CommandText = "SELECT database_guid FROM sys.database_recovery_status WHERE database_id = DB_ID(@name)";
        command.Parameters.AddWithValue("@name", InitialCatalog);
        return await command.ExecuteScalarAsync() is Guid id && id != Guid.Empty
            ? id : throw new InvalidOperationException($"Cannot verify ownership of {InitialCatalog}. Check for a leftover catalog.");
    }

    private async Task CreateDatabaseAsync()
    {
        using var scope = Services.CreateScope();
        var context = VerifiedContext(scope);
        await using (var admin = AdminConnection())
        {
            await admin.OpenAsync();
            using var command = admin.CreateCommand();
            command.CommandText = $"CREATE DATABASE [{InitialCatalog}]";
            await command.ExecuteNonQueryAsync();
            _ownedDatabase = await DatabaseIdentityAsync(admin);
        }

        await context.Database.MigrateAsync();
        if (!(await context.Database.GetAppliedMigrationsAsync()).Contains("20261218031438_InitialCreate"))
            throw new InvalidOperationException("InitialCreate was not applied.");
    }

    public override async ValueTask DisposeAsync()
    {
        try
        {
            await base.DisposeAsync();
        }
        finally
        {
            if (_ownedDatabase is Guid owned)
            {
                await using var admin = AdminConnection();
                await admin.OpenAsync();
                if (admin.DataSource != TestServerName || admin.Database != "master" ||
                    await DatabaseIdentityAsync(admin) != owned)
                    throw new InvalidOperationException($"Ownership uncertain. Leaving {InitialCatalog} intact.");

                using var command = admin.CreateCommand();
                command.CommandText = $"DROP DATABASE [{InitialCatalog}]";
                await command.ExecuteNonQueryAsync();
                _ownedDatabase = null;
            }
        }
    }

    internal void Validate(DbConnection connection)
    {
        // Only accept the complete fixture-generated configuration, including all options.
        if (connection is not SqlConnection ||
            new SqlConnectionStringBuilder(connection.ConnectionString).ConnectionString != ConnectionString)
        {
            throw new InvalidOperationException("Refusing a connection outside the isolated test catalog.");
        }
    }

    private sealed class ConnectionGuard(StrideKitApiFactory factory) : DbConnectionInterceptor
    {
        public override InterceptionResult ConnectionOpening(
            DbConnection connection, ConnectionEventData eventData, InterceptionResult result)
        {
            factory.Validate(connection);
            return result;
        }

        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(
            DbConnection connection, ConnectionEventData eventData, InterceptionResult result,
            CancellationToken cancellationToken = default)
        {
            factory.Validate(connection);
            return ValueTask.FromResult(result);
        }
    }
}



