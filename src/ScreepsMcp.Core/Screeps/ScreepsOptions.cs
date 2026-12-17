using System.ComponentModel.DataAnnotations;

namespace tvardero.ScreepsMcp.Screeps;

/// <summary>Bound from environment variables with the SCREEPS_ prefix (SCREEPS_TOKEN, SCREEPS_SERVER, ...).</summary>
public sealed class ScreepsOptions
{
    public string Token { get; set; } = "";

    public string Email { get; set; } = "";

    public string Password { get; set; } = "";

    [Required, Url]
    public string Server { get; set; } = "https://screeps.com";

    [Required]
    public string Branch { get; set; } = "default";

    [Required]
    public string Shard { get; set; } = "shard0";

    [Range(1, 10000)]
    public int MaxConsoleBuffer { get; set; } = 200;
}
