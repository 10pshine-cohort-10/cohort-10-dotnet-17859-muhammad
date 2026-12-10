using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.MsSql;

namespace Docket.Tests.Infrastructure;

/// <summary>
/// Starts one SQL Server container per test collection and hosts the API against it.
/// </summary>
public sealed class ApiFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _database = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest")
        .Build();

    public WebApplicationFactory<Program> Factory { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _database.StartAsync();

        Factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:Default", _database.GetConnectionString());
            builder.UseSetting("Jwt:Issuer", "Docket.Tests");
            builder.UseSetting("Jwt:Audience", "Docket.Tests");
            builder.UseSetting("Jwt:SigningKey", "integration-test-signing-key-0123456789abcdef");
            builder.UseSetting("Jwt:AccessTokenMinutes", "15");
            builder.UseSetting("Jwt:RefreshTokenDays", "7");
        });

        // Force the host to start so migrations and role seeding run before tests.
        // WebApplicationFactory bootstraps synchronously, so keep that work off the async continuation.
        await Task.Run(() =>
        {
            using var client = Factory.CreateClient();
        });
    }

    public async Task DisposeAsync()
    {
        try
        {
            if (Factory is not null)
            {
                await Factory.DisposeAsync();
            }
        }
        finally
        {
            await _database.DisposeAsync();
        }
    }
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFixture>
{
    public const string Name = "api";
}

/// <summary>
/// Bootstrap changes the global admin set, so it gets a database of its own instead of
/// competing with tests that create admins through the admin area.
/// </summary>
[CollectionDefinition(Name)]
public sealed class BootstrapCollection : ICollectionFixture<ApiFixture>
{
    public const string Name = "bootstrap";
}
