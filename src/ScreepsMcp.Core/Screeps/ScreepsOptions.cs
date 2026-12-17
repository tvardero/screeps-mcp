using System.ComponentModel.DataAnnotations;

namespace tvardero.ScreepsMcp.Screeps;

/// <summary>Bound from environment variables with the SCREEPS_ prefix (SCREEPS_TOKEN, SCREEPS_SERVER, ...).</summary>
public sealed class ScreepsOptions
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
}
