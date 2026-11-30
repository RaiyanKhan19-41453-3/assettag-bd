using AssetTagBD.Application.Common.Interfaces;

namespace AssetTagBD.Infrastructure.Identity;

/// <summary>
/// The second parameter is optional so existing callers (and the test fixture)
/// that only supply ExposeResetTokenInResponse keep compiling.
/// </summary>
public sealed record AuthSettings(
    bool ExposeResetTokenInResponse,
    bool EmailVerificationEnabled = false) : IAuthSettings;
