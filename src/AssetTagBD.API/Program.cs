using System.Text;
using System.Text.Json.Serialization;
using AssetTagBD.API.Health;
using AssetTagBD.API.Middleware;
using AssetTagBD.API.Services;
using AssetTagBD.Application;
using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Infrastructure;
using AssetTagBD.Infrastructure.Configuration;
using AssetTagBD.Infrastructure.Identity;
using AssetTagBD.Infrastructure.Persistence;
using AssetTagBD.Infrastructure.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Prometheus;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;

var builder = WebApplication.CreateBuilder(args);

// Attachments go to MinIO via streams. No application-level request-body limit;
// the scanner and object storage are the only gates.
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = null);
builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = long.MaxValue;
    options.MemoryBufferThreshold = 64 * 1024;
});

// Structured JSON logs on stdout — suitable for Docker / log aggregation.
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
    .Enrich.FromLogContext()
    .WriteTo.Console(new CompactJsonFormatter())
    .CreateLogger();

builder.Host.UseSerilog();

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();

const string DevelopmentJwtSecret = "asset-tag-bd-development-secret-change-in-production-1234567890";

var jwtSecret = SecretReader.Read(builder.Configuration, "Jwt:Secret");
if (string.IsNullOrWhiteSpace(jwtSecret) || jwtSecret.Length < 32)
{
    throw new InvalidOperationException("Jwt:Secret (or JWT_SECRET_FILE) must provide at least 32 characters.");
}

// Rotation inputs. PreviousSecret is optional; tokens carrying the previous
// key id keep validating until every old token has expired.
var previousJwtSecret = SecretReader.Read(builder.Configuration, "Jwt:PreviousSecret");
if (!string.IsNullOrWhiteSpace(previousJwtSecret) && previousJwtSecret.Length < 32)
{
    throw new InvalidOperationException(
        "Jwt:PreviousSecret (or JWT_PREVIOUSSECRET_FILE) must provide at least 32 characters.");
}

var signingKeyId = builder.Configuration["Jwt:KeyId"] ?? "v1";
var previousSigningKeyId = builder.Configuration["Jwt:PreviousKeyId"] ?? "v0";

var ssoSettings = new SsoSettings();
builder.Configuration.GetSection(SsoSettings.SectionName).Bind(ssoSettings);
ssoSettings.ClientSecret = SecretReader.Read(builder.Configuration, "Sso:ClientSecret")
    ?? ssoSettings.ClientSecret;

if (builder.Environment.IsProduction())
{
    // Fail fast rather than shipping with known credentials from appsettings.
    if (jwtSecret == DevelopmentJwtSecret)
    {
        throw new InvalidOperationException(
            "Production must not use the development JWT secret. Set JWT_SECRET_FILE.");
    }

    var adminPassword = SecretReader.Read(builder.Configuration, "Seed:AdminPassword");
    if (string.IsNullOrWhiteSpace(adminPassword))
    {
        throw new InvalidOperationException(
            "Production must configure the initial admin password. Set Seed__AdminPassword_FILE.");
    }

    // Weak defaults must never reach a real deployment. The explicit opt-out is
    // only for local smoke tests that deliberately use the compose defaults.
    var allowWeakDefaults = string.Equals(
        Environment.GetEnvironmentVariable("SECURITY_ALLOW_WEAK_DEFAULTS"), "true",
        StringComparison.OrdinalIgnoreCase);
    if (!allowWeakDefaults &&
        (adminPassword is "Admin@123" or "change-me-admin-password"))
    {
        throw new InvalidOperationException("Production is using a default admin password.");
    }

    var minioSecret = SecretReader.Read(builder.Configuration, "Minio:SecretKey");
    if (!allowWeakDefaults && (string.IsNullOrWhiteSpace(minioSecret) || minioSecret is "minioadmin" or "change-me-minio-secret"))
    {
        throw new InvalidOperationException("Production must configure a strong MinIO secret key.");
    }

    if (builder.Configuration.GetValue("Auth:ExposeResetTokenInResponse", false))
    {
        throw new InvalidOperationException("Production must not expose password-reset tokens in responses.");
    }

    if (string.IsNullOrWhiteSpace(
            SecretReader.Read(builder.Configuration, "ConnectionStrings:DefaultConnection")))
    {
        throw new InvalidOperationException(
            "Production must configure the database connection string.");
    }
}

var currentSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret));
var previousSigningKey = string.IsNullOrWhiteSpace(previousJwtSecret)
    ? null
    : new SymmetricSecurityKey(Encoding.UTF8.GetBytes(previousJwtSecret));

var authentication = builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = currentSigningKey,

            // kid-aware rotation: the current key validates v1 (and legacy
            // tokens without a kid); the retired key validates only v0 tokens.
            IssuerSigningKeyResolver = (_, _, kid, _) =>
            {
                if (!string.IsNullOrWhiteSpace(kid))
                {
                    if (string.Equals(kid, signingKeyId, StringComparison.OrdinalIgnoreCase))
                        return new[] { currentSigningKey };
                    if (previousSigningKey is not null &&
                        string.Equals(kid, previousSigningKeyId, StringComparison.OrdinalIgnoreCase))
                        return new[] { previousSigningKey };
                    return Array.Empty<SecurityKey>();
                }

                return previousSigningKey is null
                    ? new[] { currentSigningKey }
                    : new SecurityKey[] { currentSigningKey, previousSigningKey };
            },
            RoleClaimType = System.Security.Claims.ClaimTypes.Role,
            ClockSkew = TimeSpan.Zero
        };

        // Access tokens are stateless, so validate a version stamp against the
        // database on every request. Password resets increment the stamp.
        options.Events = new JwtBearerEvents
        {
            // Browsers use the HttpOnly access cookie; machine clients keep
            // sending Authorization: Bearer. The bearer header always wins.
            OnMessageReceived = context =>
            {
                var cookieToken = context.Request.Cookies[AuthCookies.Access];
                if (!string.IsNullOrEmpty(cookieToken) &&
                    !context.Request.Headers.ContainsKey("Authorization"))
                {
                    context.Token = cookieToken;
                }
                return Task.CompletedTask;
            },
            OnTokenValidated = async context =>
            {
                var userIdValue = context.Principal?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                var versionValue = context.Principal?.FindFirst("token_version")?.Value;

                if (!Guid.TryParse(userIdValue, out var userId) || !int.TryParse(versionValue, out var version))
                {
                    context.Fail("Token is missing identity claims.");
                    return;
                }

                using var scope = context.HttpContext.RequestServices.CreateScope();
                var users = scope.ServiceProvider.GetRequiredService<IUserRepository>();
                var user = await users.GetByIdForAuthAsync(userId, context.HttpContext.RequestAborted);

                if (user is null || user.Tenant is null || !user.Tenant.IsActive ||
                    user.TokenVersion != version)
                {
                    context.Fail("Session has been revoked.");
                    return;
                }

                // Deactivation revokes every live session immediately, including
                // tokens that still carry a matching token_version claim.
                if (!user.IsActive)
                {
                    context.Fail("Account is deactivated");
                    return;
                }

                // A token is only as fresh as the claims it carries. Reject a
                // valid signature if the user's tenant or role changed since issuance;
                // otherwise demotion/tenant moves take up to 8 hours to take effect.
                var tenantClaim = context.Principal?.FindFirst("tenant_id")?.Value;
                var roleClaim = context.Principal?.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
                if (!Guid.TryParse(tenantClaim, out var claimTenantId) ||
                    claimTenantId != user.TenantId ||
                    !string.Equals(roleClaim, user.Role.ToString(), StringComparison.Ordinal))
                {
                    context.Fail("Session claims are stale. Please sign in again.");
                }
            }
        };
    });

// The OIDC scheme is registered only when fully configured. Registering it
// with an empty Authority would make every request fail while resolving
// OpenIdConnectOptions, so unconfigured deployments keep the 501 behaviour.
if (ssoSettings.IsConfigured)
{
    const string ssoSignInScheme = "SsoExternal";
    authentication
        .AddCookie(ssoSignInScheme, options =>
        {
            options.Cookie.Name = "assettagbd.sso-external";
            options.Cookie.HttpOnly = true;
        })
        .AddOpenIdConnect(SsoTicketProcessor.Scheme, options =>
        {
            options.Authority = ssoSettings.Authority;
            options.ClientId = ssoSettings.ClientId;
            options.ClientSecret = ssoSettings.ClientSecret;
            options.ResponseType = "code";
            options.ResponseMode = "query";
            options.SaveTokens = false;
            options.UsePkce = true;
            // ID-token claims are sufficient for sub/email/email_verified;
            // requiring a userinfo endpoint would break minimal providers.
            options.GetClaimsFromUserInfoEndpoint = false;
            options.RequireHttpsMetadata =
                !ssoSettings.Authority.StartsWith("http://", StringComparison.OrdinalIgnoreCase);
            options.CallbackPath = SsoTicketProcessor.CallbackPath;
            options.SignInScheme = ssoSignInScheme;

            foreach (var scope in ssoSettings.AllScopes())
            {
                options.Scope.Add(scope);
            }

            options.Events = new OpenIdConnectEvents
            {
                OnTicketReceived = SsoTicketProcessor.ProcessAsync
            };
        });
}

builder.Services.AddAuthorization();

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
        options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
    });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "AssetTag BD API",
        Version = "v1",
        Description = "B2B corporate IT asset tracking with QR codes."
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "Enter: Bearer {your JWT token}",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT"
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });
});

builder.Services.AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("database", tags: ["ready"]);

const string corsPolicy = "AllowFrontend";
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
if (allowedOrigins.Length == 0 && builder.Environment.IsDevelopment())
{
    allowedOrigins = ["http://localhost:5173", "http://localhost:3000"];
}
if (builder.Environment.IsProduction() && allowedOrigins.Length == 0)
{
    throw new InvalidOperationException("Production requires Cors:AllowedOrigins__0 to be configured.");
}

builder.Services.AddCors(options =>
{
    options.AddPolicy(corsPolicy, policy => policy
        .WithOrigins(allowedOrigins)
        .AllowAnyHeader()
        .AllowAnyMethod()
        .AllowCredentials());
});

var app = builder.Build();

// Apply pending migrations and seed on startup so a fresh container is ready to use.
// A PostgreSQL session advisory lock serialises this across API replicas during
// a rolling deploy (two replicas migrating concurrently is otherwise a crashloop).
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var connection = db.Database.GetDbConnection();
    await connection.OpenAsync();
    try
    {
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT pg_advisory_lock(4242424242)";
            await command.ExecuteNonQueryAsync();
        }

        await db.Database.MigrateAsync();
        await DbSeeder.SeedAsync(app.Services);
    }
    finally
    {
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT pg_advisory_unlock(4242424242)";
            await command.ExecuteNonQueryAsync();
        }
        await connection.CloseAsync();
    }
}

// Object storage is optional at boot (tests and local dev run without MinIO);
// a failure is logged and uploads fail gracefully rather than blocking startup.
try
{
    using var storageScope = app.Services.CreateScope();
    await storageScope.ServiceProvider.GetRequiredService<IObjectStorage>().EnsureBucketAsync();
    await LegacyFileUploader.MigrateAsync(app.Services);
}
catch (Exception exception)
{
    app.Logger.LogWarning(exception, "Object storage is unavailable; file operations will fail until it is ready.");
}

app.UseForwardedHeaders(new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
    RequireHeaderSymmetry = false,
    KnownNetworks =
    {
        new IPNetwork(System.Net.IPAddress.Parse("10.0.0.0"), 8),
        new IPNetwork(System.Net.IPAddress.Parse("172.16.0.0"), 12),
        new IPNetwork(System.Net.IPAddress.Parse("192.168.0.0"), 16),
        new IPNetwork(System.Net.IPAddress.Parse("127.0.0.1"), 32)
    }
});

app.UseSerilogRequestLogging();
app.UseHttpMetrics();
app.UseMiddleware<ExceptionHandlingMiddleware>();
app.UseMiddleware<RateLimitingMiddleware>();
app.UseMiddleware<CsrfMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors(corsPolicy);
app.UseMiddleware<ApiKeyAuthMiddleware>();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") });
app.MapMetrics("/metrics");

app.Run();

// Exposed for WebApplicationFactory-based integration tests.
public partial class Program;
