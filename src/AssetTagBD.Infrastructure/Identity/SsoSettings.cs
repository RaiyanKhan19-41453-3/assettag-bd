namespace AssetTagBD.Infrastructure.Identity;

/// <summary>
/// Configuration for the generic OIDC provider. Bound from the "Sso" section;
/// the client secret is resolved through SecretReader so *_FILE works too.
/// </summary>
public sealed class SsoSettings
{
    public const string SectionName = "Sso";

    public bool Enabled { get; set; }

    public string Authority { get; set; } = string.Empty;

    public string ClientId { get; set; } = string.Empty;

    public string ClientSecret { get; set; } = string.Empty;

    /// <summary>Extra scopes beyond openid/profile/email.</summary>
    public string[] Scopes { get; set; } = [];

    public bool AutoProvision { get; set; }

    public bool IsConfigured =>
        Enabled &&
        !string.IsNullOrWhiteSpace(Authority) &&
        !string.IsNullOrWhiteSpace(ClientId) &&
        !string.IsNullOrWhiteSpace(ClientSecret);

    /// <summary>Accepts either a YAML/JSON array or a space-separated string.</summary>
    public IEnumerable<string> AllScopes()
    {
        var standard = new[] { "openid", "profile", "email" };
        var extra = Scopes
            .SelectMany(scope => scope.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Where(scope => !standard.Contains(scope, StringComparer.Ordinal));
        return standard.Concat(extra).Distinct(StringComparer.Ordinal);
    }
}
