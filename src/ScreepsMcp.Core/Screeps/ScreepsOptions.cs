using System.ComponentModel.DataAnnotations;

namespace tvardero.ScreepsMcp.Screeps;

/// <summary>Bound from environment variables with the SCREEPS_ prefix (SCREEPS_TOKEN, SCREEPS_SERVER, ...).</summary>
public sealed class ScreepsOptions : IValidatableObject
{
    /// <summary>API token (SCREEPS_TOKEN); required for official servers.</summary>
    public string Token { get; set; } = "";

    /// <summary>Account email; private servers only.</summary>
    public string Email { get; set; } = "";

    /// <summary>Account password; private servers only.</summary>
    public string Password { get; set; } = "";

    /// <summary>Base URL of the Screeps server.</summary>
    [Required, Url]
    public string Server { get; set; } = "https://screeps.com";

    /// <summary>Default code branch.</summary>
    [Required]
    public string Branch { get; set; } = "default";

    /// <summary>Default shard, used when a call omits one.</summary>
    [Required]
    public string Shard { get; set; } = "shard0";

    /// <summary>Maximum number of console entries kept in memory.</summary>
    [Range(1, 10000)]
    public int MaxConsoleBuffer { get; set; } = 200;

    /// <summary>Checks that credentials are present and valid for the configured server.</summary>
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var hasToken = !string.IsNullOrWhiteSpace(Token);
        var hasEmail = !string.IsNullOrWhiteSpace(Email);
        var hasPassword = !string.IsNullOrWhiteSpace(Password);

        if (!hasToken && !(hasEmail && hasPassword))
        {
            yield return new ValidationResult(
                "Set SCREEPS_TOKEN, or SCREEPS_EMAIL and SCREEPS_PASSWORD for a private server.",
                [nameof(Token), nameof(Email), nameof(Password)]);
        }

        if (!hasToken && Uri.TryCreate(Server, UriKind.Absolute, out var uri)
            && uri.Host.EndsWith("screeps.com", StringComparison.OrdinalIgnoreCase))
        {
            yield return new ValidationResult(
                "Email and password sign-in works only on private servers; official servers need SCREEPS_TOKEN.",
                [nameof(Token)]);
        }
    }
}
