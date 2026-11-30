using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Infrastructure.Configuration;
using AssetTagBD.Infrastructure.Identity;
using AssetTagBD.Infrastructure.Persistence;
using AssetTagBD.Infrastructure.Persistence.Repositories;
using AssetTagBD.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AssetTagBD.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = SecretReader.Read(configuration, "ConnectionStrings:DefaultConnection")
            ?? "Host=localhost;Port=5432;Database=assettagbd;Username=postgres;Password=postgres";

        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));

        // Repositories and the Unit of Work resolve the same scoped DbContext.
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<AppDbContext>());
        services.AddScoped<ITenantRepository, TenantRepository>();
        services.AddScoped<IAssetRepository, AssetRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IAssignmentRepository, AssignmentRepository>();
        services.AddScoped<IMaintenanceLogRepository, MaintenanceLogRepository>();

        services.AddScoped<IPasswordHasher, PasswordHasher>();
        services.AddScoped<IJwtTokenGenerator, JwtTokenGenerator>();
        services.AddScoped<IQrCodeService, QrCodeService>();
        services.AddScoped<IExcelAssetReader, ExcelAssetReader>();
        services.AddScoped<IAssetTagGenerator, AssetTagGenerator>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<IPasswordResetRepository, PasswordResetRepository>();
        services.AddScoped<IRefreshTokenService, RefreshTokenService>();
        services.AddScoped<ISsoUserLookup, SsoUserLookup>();
        services.AddScoped<IAuditWriter, AuditWriter>();
        services.AddScoped<IAuditRepository, AuditRepository>();

        // Expansion: master data, workflows, integrations and background work.
        services.AddSingleton<ITenantOverride, TenantOverride>();
        services.AddScoped<ILocationRepository, LocationRepository>();
        services.AddScoped<IDepartmentRepository, DepartmentRepository>();
        services.AddScoped<IVendorRepository, VendorRepository>();
        services.AddScoped<ICustomFieldRepository, CustomFieldRepository>();
        services.AddScoped<IAssetFileRepository, AssetFileRepository>();
        services.AddScoped<IAuditCampaignRepository, AuditCampaignRepository>();
        services.AddScoped<IAuditCampaignItemRepository, AuditCampaignItemRepository>();
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<IAssetRequestRepository, AssetRequestRepository>();
        services.AddScoped<IMaintenanceScheduleRepository, MaintenanceScheduleRepository>();
        services.AddScoped<IApiKeyRepository, ApiKeyRepository>();
        services.AddScoped<IWebhookRepository, WebhookRepository>();
        services.AddScoped<IWebhookDeliveryRepository, WebhookDeliveryRepository>();
        services.AddScoped<ISavedViewRepository, SavedViewRepository>();
        services.AddScoped<IOutboxRepository, OutboxRepository>();
        services.AddScoped<IAssetExpansionRepository, AssetExpansionRepository>();
        services.AddScoped<IScheduledReportRepository, ScheduledReportRepository>();
        services.AddScoped<IEscalationPolicyRepository, EscalationPolicyRepository>();
        services.AddScoped<IDelegationRepository, DelegationRepository>();
        services.AddScoped<IEscalationRecordRepository, EscalationRecordRepository>();
        services.AddScoped<IHrisSyncRunRepository, HrisSyncRunRepository>();
        services.AddScoped<IWarrantyClaimRepository, WarrantyClaimRepository>();
        services.AddScoped<IRepairRecordRepository, RepairRecordRepository>();
        services.AddScoped<IKioskTransactionRepository, KioskTransactionRepository>();
        services.AddScoped<IDuplicateAssetRepository, DuplicateAssetRepository>();
        services.AddScoped<IRetentionPolicyRepository, RetentionPolicyRepository>();
        services.AddScoped<ITenantPlanRepository, TenantPlanRepository>();
        services.AddScoped<ITenantBrandingRepository, TenantBrandingRepository>();
        services.AddScoped<IPrivacyDataRepository, PrivacyDataRepository>();
        services.AddScoped<IReportWriter, ReportWriter>();
        services.AddScoped<ITotpService, TotpService>();
        services.AddSingleton<IWebhookSigner, WebhookSigner>();
        services.AddScoped<IOutboxWriter, OutboxWriter>();
        services.AddHostedService<ExpansionWorker>();

        var minioSettings = new MinioSettings();
        configuration.GetSection(MinioSettings.SectionName).Bind(minioSettings);
        minioSettings.SecretKey = SecretReader.Read(configuration, "Minio:SecretKey") ?? minioSettings.SecretKey;
        services.AddSingleton<Microsoft.Extensions.Options.IOptions<MinioSettings>>(
            Microsoft.Extensions.Options.Options.Create(minioSettings));
        services.AddSingleton<IObjectStorage, MinioObjectStorage>();
        services.AddSingleton<IFileScanner, ClamAvFileScanner>();

        var authSettings = new AuthSettings(
            configuration.GetValue<bool>("Auth:ExposeResetTokenInResponse"),
            configuration.GetValue<bool>("Auth:EmailVerificationEnabled"));
        services.AddSingleton<IAuthSettings>(authSettings);

        services.Configure<SsoSettings>(settings =>
        {
            configuration.GetSection(SsoSettings.SectionName).Bind(settings);
            settings.ClientSecret = SecretReader.Read(configuration, "Sso:ClientSecret")
                ?? settings.ClientSecret;
        });

        var smtpHost = configuration["Email:Smtp:Host"];
        if (!string.IsNullOrWhiteSpace(smtpHost))
        {
            services.AddScoped<IEmailSender, SmtpEmailSender>();
        }
        else
        {
            // Development fallback: logs the token only when dev exposure is enabled.
            services.AddScoped<IEmailSender, LoggingEmailSender>();
        }

        services.Configure<JwtSettings>(settings =>
        {
            configuration.GetSection(JwtSettings.SectionName).Bind(settings);

            // The API validates tokens with the same SecretReader-resolved value,
            // so secret files work for both signing and validation in production.
            settings.Secret = SecretReader.Read(configuration, "Jwt:Secret") ?? settings.Secret;
            settings.PreviousSecret = SecretReader.Read(configuration, "Jwt:PreviousSecret")
                ?? settings.PreviousSecret;
        });

        return services;
    }
}
