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
        await context.Runs.ExecuteDeleteAsync();
        await context.Shoes.ExecuteDeleteAsync();
        await context.Users.ExecuteDeleteAsync();
    }

    internal StrideKitDbContext VerifiedContext(IServiceScope scope)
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

    private async Task<Guid> DatabaseIdentityAsync(SqlConnection admin, string phase)
    {
        // Keep AUTO_CLOSE from closing the catalog while master reads its recovery metadata.
        await using var database = new SqlConnection(ConnectionString);
        Validate(database);
        await database.OpenAsync();

        using var command = admin.CreateCommand();
        command.CommandText = "SELECT database_guid FROM sys.database_recovery_status WHERE database_id = DB_ID(@name)";
        command.Parameters.AddWithValue("@name", InitialCatalog);
        var result = await command.ExecuteScalarAsync();
        if (result is Guid id && id != Guid.Empty)
            return id;

        var reason = result switch
        {
            null => "null (no matching row)",
            DBNull => "DBNull (database_guid is SQL NULL)",
            Guid => "Guid.Empty",
            _ => $"unexpected type {result.GetType().FullName}"
        };
        var snapshot = await DatabaseDiagnosticsAsync(admin);
        throw new InvalidOperationException(
            $"Cannot verify ownership of {InitialCatalog}. Check for a leftover catalog. " +
            $"Phase={phase}, original scalar={reason}. Follow-up snapshot: {snapshot}");
    }

    private async Task<string> DatabaseDiagnosticsAsync(SqlConnection admin)
    {
        // Metadata may change after the failed lookup. Never use this snapshot to establish ownership.
        try
        {
            using var command = admin.CreateCommand();
            command.CommandText = """
                SELECT SERVERPROPERTY('ProductVersion') AS product_version,
                       SERVERPROPERTY('Edition') AS edition,
                       CASE WHEN ORIGINAL_LOGIN() = SUSER_SNAME() THEN 1 ELSE 0 END AS login_matches_original,
                       IS_SRVROLEMEMBER('sysadmin') AS is_sysadmin,
                       CASE WHEN d.owner_sid IS NULL THEN NULL
                            WHEN d.owner_sid = SUSER_SID() THEN 1 ELSE 0 END AS is_owner,
                       target.database_id AS db_id, d.state_desc, d.is_auto_close_on,
                       CASE WHEN r.database_id IS NULL THEN 0 ELSE 1 END AS recovery_row_present,
                       CASE WHEN r.database_guid IS NULL THEN 0 ELSE 1 END AS database_guid_available
                FROM (SELECT DB_ID(@name) AS database_id) AS target
                LEFT JOIN sys.databases AS d ON d.database_id = target.database_id
                LEFT JOIN sys.database_recovery_status AS r ON r.database_id = target.database_id
                """;
            command.Parameters.AddWithValue("@name", InitialCatalog);
            await using var reader = await command.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
                return "no diagnostic row";

            return string.Join(", ", Enumerable.Range(0, reader.FieldCount).Select(i =>
                $"{reader.GetName(i)}={(reader.IsDBNull(i) ? "NULL" : reader.GetValue(i))}"));
        }
        catch (Exception ex)
        {
            // Preserve the original failure without exposing connection or login details.
            return $"unavailable ({ex.GetType().Name})";
        }
    }

    internal async Task VerifyUpgradeAsync(Func<StrideKitDbContext, Task> seedBeforeRuns)
    {
        if (_setup is not null)
            throw new InvalidOperationException("Upgrade tests require a fresh test catalog.");

        _setup = CreateDatabaseAsync(seedBeforeRuns);
        await _setup;
    }

    private async Task CreateDatabaseAsync(Func<StrideKitDbContext, Task>? seedBeforeRuns = null)
    {
        using var scope = Services.CreateScope();
        var context = VerifiedContext(scope);
        await using (var admin = AdminConnection())
        {
            await admin.OpenAsync();
            using var command = admin.CreateCommand();
            command.CommandText = $"CREATE DATABASE [{InitialCatalog}]";
            await command.ExecuteNonQueryAsync();
            _ownedDatabase = await DatabaseIdentityAsync(admin, "initialization");
        }

        if (seedBeforeRuns is not null)
        {
            await context.Database.MigrateAsync("20261226200606_AddUserIdentityAndShoeOwnership");
            await seedBeforeRuns(context);
            context.ChangeTracker.Clear();
        }

        await context.Database.MigrateAsync();
        var applied = await context.Database.GetAppliedMigrationsAsync();
        if (!applied.Contains("20261218031438_InitialCreate"))
            throw new InvalidOperationException("InitialCreate was not applied.");
        if (!applied.Contains("20261227220320_AddRuns"))
            throw new InvalidOperationException("AddRuns was not applied.");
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
                    await DatabaseIdentityAsync(admin, "disposal") != owned)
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



