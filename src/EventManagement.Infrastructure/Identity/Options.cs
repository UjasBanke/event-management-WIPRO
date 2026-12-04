namespace EventManagement.Infrastructure.Identity;

public class JwtOptions
{
    public string Issuer { get; set; } = "XYZEvents";
    public string Audience { get; set; } = "XYZEventsClients";
    /// <summary>HMAC signing key (min. 32 characters). Never commit a real one - use an environment variable / Key Vault.</summary>
    public string Key { get; set; } = string.Empty;
    public int ExpiryMinutes { get; set; } = 60;
}

public class AuthOptions
{
    /// <summary>Development/demo convenience: return the password-reset token in the API response.</summary>
    public bool ExposeResetToken { get; set; }
    /// <summary>Public URL of the web app, used to build the link in the reset e-mail.</summary>
    public string AppBaseUrl { get; set; } = "http://localhost:5173";
}
