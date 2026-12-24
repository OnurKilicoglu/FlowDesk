using System.Net.Http.Json;
using FlowDesk.API.Auth;
using FlowDesk.Domain.Workspaces;
using FlowDesk.Infrastructure.Persistence;
using FlowDesk.IntegrationTests;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Testcontainers.Redis;

[assembly: AssemblyFixture(typeof(ApiFixture))]

namespace FlowDesk.IntegrationTests;

/// <summary>Runs the real API against real PostgreSQL and Redis containers, shared by all tests.</summary>
public sealed class ApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string Password = "integration-test-pw";

    // Shared by every host a test starts, so that their tokens are interchangeable.
    private static readonly string SigningKey = Convert.ToBase64String(Guid.NewGuid().ToByteArray()) + "-test-only-key";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly RedisContainer _redis = new RedisBuilder("redis:7-alpine").Build();

    public async ValueTask InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _redis.StartAsync());
        _ = Server; // Start (and migrate) once, before parallel test classes can race to do it.
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
        await _redis.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Database", _postgres.GetConnectionString());
        builder.UseSetting("ConnectionStrings:Redis", _redis.GetConnectionString());
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("Jwt:SigningKey", SigningKey);
        builder.UseSetting("RateLimiting:CredentialsPerMinute", "100000");
        builder.UseSetting("RateLimiting:GlobalPerMinute", "100000");
        builder.UseSetting("Notifications:DueSoonScan", "false"); // Tests run the scan themselves.
        builder.UseSetting("Serilog:MinimumLevel:Default", "Error");
    }

    /// <summary>HTTPS base address, because the refresh cookie is Secure.</summary>
    public HttpClient NewClient(bool handleCookies = true) => CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        HandleCookies = handleCookies
    });

    public static string NewEmail() => $"user-{Guid.NewGuid():N}@example.test";

    public static async Task<AuthResponse> RegisterAsync(HttpClient client, string? email = null)
    {
        var response = await client.PostAsJsonAsync("/api/auth/register",
            new { email = email ?? NewEmail(), fullName = "Test User", password = Password });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
    }

    /// <summary>A context scoped to a workspace, exactly as a request would get it.</summary>
    public AppDbContext NewDbContext(Guid? workspaceId = null)
    {
        var tenant = new TenantContext();
        if (workspaceId is { } id)
            tenant.Enter(id, WorkspaceRole.Owner);
        return NewDbContext(tenant);
    }

    public AppDbContext NewDbContext(TenantContext tenant) =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(_postgres.GetConnectionString())
            .UseSnakeCaseNamingConvention()
            .Options, tenant);
}
