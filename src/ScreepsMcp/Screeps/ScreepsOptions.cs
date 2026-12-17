namespace ScreepsMcp.Screeps;

/// <summary>Configuration; bound from environment variables SCREEPS_TOKEN, SCREEPS_EMAIL, SCREEPS_PASSWORD, SCREEPS_SERVER, SCREEPS_BRANCH.</summary>
public sealed class ScreepsOptions
{
    public string Token { get; set; } = "";
    public string Email { get; set; } = "";
    public string Password { get; set; } = "";
    public string Server { get; set; } = "https://screeps.com";
    public string Branch { get; set; } = "default";
    public string DefaultShard { get; set; } = "shard0";
    public int MaxConsoleBuffer { get; set; } = 200;
}
