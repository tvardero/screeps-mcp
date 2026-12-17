using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;

namespace ScreepsMcp.Screeps;

/// <summary>Ring buffers for console log lines and command results (original keeps the last 200).</summary>
public sealed class ConsoleBuffer
{
    private readonly IOptions<ScreepsOptions> options;

    public ConsoleBuffer(IOptions<ScreepsOptions> options)
    {
        this.options = options;
    }

    private readonly object _gate = new();
    private readonly List<JsonNode?> _logs = [];
    private readonly List<JsonNode?> _results = [];

    public string Status { get; set; } = "disconnected";
    public bool Connected => Status == "connected";

    public void Add(IEnumerable<JsonNode?> logs, IEnumerable<JsonNode?> results)
    {
        lock (_gate)
        {
            Append(_logs, logs);
            Append(_results, results);
        }
    }

    private void Append(List<JsonNode?> list, IEnumerable<JsonNode?> items)
    {
        list.AddRange(items.Select(i => i?.DeepClone()));
        var excess = list.Count - options.Value.MaxConsoleBuffer;
        if (excess > 0) list.RemoveRange(0, excess);
    }

    public (JsonNode?[] Logs, JsonNode?[] Results) Snapshot()
    {
        lock (_gate)
        {
            var logs = _logs.Select(l => l?.DeepClone()).ToArray();
            var results = _results.Select(r => r?.DeepClone()).ToArray();
            return (logs, results);
        }
    }

    public int Clear()
    {
        lock (_gate)
        {
            var n = _logs.Count;
            _logs.Clear();
            _results.Clear();
            return n;
        }
    }
}
