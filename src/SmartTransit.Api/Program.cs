using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Scalar.AspNetCore;
using SmartTransit.Api.Endpoints;
using SmartTransit.Api.Infrastructure;
using SmartTransit.Api.Realtime;
using SmartTransit.Api.Simulation;
using SmartTransit.Application;
using SmartTransit.Application.Abstractions;
using SmartTransit.Domain.Users;
using SmartTransit.Infrastructure;
using SmartTransit.Infrastructure.Security;

var builder = WebApplication.CreateBuilder(args);
var configuration = builder.Configuration;

builder.Services.AddApplication();
builder.Services.AddInfrastructure(configuration);

// Autenticação JWT. MapInboundClaims=false mantém "sub" e "role" com os nomes do token.
var jwt = configuration.GetSection(JwtOptions.Section).Get<JwtOptions>() ?? new JwtOptions();
if (jwt.SigningKey.Length < 32)
    throw new InvalidOperationException("Jwt:SigningKey precisa ter pelo menos 32 caracteres. Defina pela variável de ambiente Jwt__SigningKey.");
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = jwt.CreateSigningKey(),
            NameClaimType = "sub",
            RoleClaimType = "role",
            ClockSkew = TimeSpan.FromSeconds(30),
        };
    });
builder.Services.AddSmartTransitPolicies();

builder.Services.AddValidation();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ExceptionHandler>();
builder.Services.AddRequestTimeouts();
builder.Services.Configure<FormOptions>(o => o.MultipartBodyLengthLimit = GtfsEndpoints.MaxFeedBytes);
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = GtfsEndpoints.MaxFeedBytes);

// Limite por usuário (ou por IP, se anônimo) nas rotas públicas. Operação e equipamentos não entram no limite.
var permitsPerMinute = configuration.GetValue("RateLimiting:PermitsPerMinute", 300);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("public", context =>
    {
        var user = context.User;
        if (user.IsInRole(nameof(UserRole.Admin)) || user.IsInRole(nameof(UserRole.Tracker)))
            return RateLimitPartition.GetNoLimiter("operation");

        var key = user.FindFirst("sub")?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = permitsPerMinute,
            Window = TimeSpan.FromMinutes(1),
        });
    });
});

var signalR = builder.Services.AddSignalR();
var redis = configuration.GetConnectionString("Redis");
if (!string.IsNullOrWhiteSpace(redis))
    signalR.AddStackExchangeRedis(redis, o => o.Configuration.ChannelPrefix = StackExchange.Redis.RedisChannel.Literal("st"));
builder.Services.AddSingleton<IPositionBroadcaster, SignalRPositionBroadcaster>();

builder.Services.AddOptions<SimulatorOptions>().Bind(configuration.GetSection(SimulatorOptions.Section));
if (configuration.GetValue<bool>($"{SimulatorOptions.Section}:Enabled"))
    builder.Services.AddHostedService<FleetSimulator>();

var health = builder.Services.AddHealthChecks()
    .AddNpgSql(configuration.GetConnectionString("Postgres")!, name: "postgres", tags: ["ready"]);
if (!string.IsNullOrWhiteSpace(redis))
    health.AddRedis(redis, name: "redis", tags: ["ready"]);

builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer((document, _, _) =>
    {
        document.Info = new OpenApiInfo
        {
            Title = "SmartTransit API",
            Version = "v1",
            Description = "Rastreamento de ônibus em tempo real, paradas próximas e previsão de chegada.",
        };
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
        };
        return Task.CompletedTask;
    });
});

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.UseRequestTimeouts();

app.MapOpenApi();
app.MapScalarApiReference("/docs", o => o.WithTitle("SmartTransit API").AddPreferredSecuritySchemes("Bearer"));

app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready"),
    ResultStatusCodes = { [HealthStatus.Degraded] = StatusCodes.Status503ServiceUnavailable },
});

app.MapAuthEndpoints();
app.MapStopEndpoints();
app.MapLineEndpoints();
app.MapVehicleEndpoints();
app.MapPositionEndpoints();
app.MapGtfsEndpoints();
app.MapHub<TrackingHub>(TrackingHub.Path);

await DatabaseInitializer.InitializeAsync(app);
await app.RunAsync();

/// <summary>Exposto para os testes de integração (WebApplicationFactory).</summary>
public partial class Program;
