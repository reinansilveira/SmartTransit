using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using SmartTransit.Application.Auth;
using Testcontainers.PostgreSql;
using Testcontainers.Redis;

namespace SmartTransit.IntegrationTests;

/// <summary>
/// Sobe a API de verdade contra PostGIS e Redis em containers (Testcontainers).
/// Um único ambiente é compartilhado por todos os testes; cada teste cria os próprios dados.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AdminEmail = "admin@teste.dev";
    public const string AdminPassword = "Admin@12345";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgis/postgis:17-3.5-alpine").Build();

    private readonly RedisContainer _redis = new RedisBuilder("redis:7-alpine").Build();

    public static string SampleFeed => Path.Combine(AppContext.BaseDirectory, "samples", "aracaju-exemplo");

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _redis.StartAsync());
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Postgres", _postgres.GetConnectionString());
        builder.UseSetting("ConnectionStrings:Redis", _redis.GetConnectionString());
        builder.UseSetting("Jwt:SigningKey", "chave-de-teste-com-pelo-menos-32-bytes!!");
        builder.UseSetting("Seed:ApplyMigrations", "true");
        builder.UseSetting("Seed:AdminEmail", AdminEmail);
        builder.UseSetting("Seed:AdminPassword", AdminPassword);
        builder.UseSetting("Seed:GtfsDirectory", SampleFeed);
        builder.UseSetting("Tracking:FlushInterval", "00:00:00.050");
        builder.UseSetting("RateLimiting:PermitsPerMinute", "100000");
        builder.UseSetting("Simulator:Enabled", "false");
    }

    public async Task<HttpClient> CreateClientAsync(string email, string password)
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password));
        response.EnsureSuccessStatusCode();
        var tokens = (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        return client;
    }

    public Task<HttpClient> CreateAdminClientAsync() => CreateClientAsync(AdminEmail, AdminPassword);

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await Task.WhenAll(_postgres.DisposeAsync().AsTask(), _redis.DisposeAsync().AsTask());
    }
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "api";
}
