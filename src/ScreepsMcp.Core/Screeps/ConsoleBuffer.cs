using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;

namespace tvardero.ScreepsMcp.Screeps;

/// <summary>Ring buffers for console log lines, command results and runtime errors, plus the latest CPU sample.</summary>
public sealed class ConsoleBuffer
{
    private readonly IOptions<ScreepsOptions> options;
    private readonly object _gate = new();
    private readonly List<JsonNode?> _logs = [];
    private readonly List<JsonNode?> _results = [];
    private readonly List<string> _errors = [];
    private long _totalResults;
    private CpuSample? _lastCpu;

    /// <summary>Creates a buffer sized by <see cref="ScreepsOptions.MaxConsoleBuffer"/>.</summary>
    public ConsoleBuffer(IOptions<ScreepsOptions> options)
    {
        this.options = options;
    }

    /// <summary>A CPU and memory sample received over the console socket.</summary>
    /// <param name="Cpu">CPU used in the last tick.</param>
    /// <param name="Memory">Memory size in bytes.</param>
    /// <param name="ReceivedAtUtc">When the sample was received.</param>
    public sealed record CpuSample(double Cpu, double Memory, DateTime ReceivedAtUtc);

    /// <summary>Connection state of the console socket (for example connected or disconnected).</summary>
    public string Status { get; set; } = "disconnected";

    /// <summary>Whether the console socket is connected.</summary>
    public bool Connected => Status == "connected";

    /// <summary>Total number of results ever received; use with <see cref="WaitForResultsAsync"/>.</summary>
    public long ResultsVersion
    {
        get { lock (_gate) return _totalResults; }
    }

    /// <summary>The most recent CPU sample, or null if none has arrived.</summary>
    public CpuSample? LastCpu
    {
        get { lock (_gate) return _lastCpu; }
    }

    /// <summary>Appends log lines and command results, dropping the oldest entries beyond the buffer size.</summary>
    public void Add(IEnumerable<JsonNode?> logs, IEnumerable<JsonNode?> results)
    {
        lock (_gate)
        {
            Append(_logs, logs.Select(l => l?.DeepClone()));
            var added = results.Select(r => r?.DeepClone()).ToList();
            Append(_results, added);
            _totalResults += added.Count;
        }
    }

    /// <summary>Records a runtime error message.</summary>
    public void AddError(string error)
    {
        lock (_gate)
        {
            _errors.Add(error);
            var excess = _errors.Count - options.Value.MaxConsoleBuffer;
            if (excess > 0) _errors.RemoveRange(0, excess);
        }
    }

    /// <summary>Stores the latest CPU sample.</summary>
    public void SetCpu(double cpu, double memory)
    {
        lock (_gate) _lastCpu = new CpuSample(cpu, memory, DateTime.UtcNow);
    }

    private void Append<T>(List<T> list, IEnumerable<T> items)
    {
        list.AddRange(items);
        var excess = list.Count - options.Value.MaxConsoleBuffer;
        if (excess > 0) list.RemoveRange(0, excess);
    }

    /// <summary>Returns copies of the buffered logs and results.</summary>
    public (JsonNode?[] Logs, JsonNode?[] Results) Snapshot()
    {
        lock (_gate)
        {
            var logs = _logs.Select(l => l?.DeepClone()).ToArray();
            var results = _results.Select(r => r?.DeepClone()).ToArray();
            return (logs, results);
        }
    }

    /// <summary>Returns the recorded runtime errors.</summary>
    public string[] Errors()
    {
        lock (_gate) return _errors.ToArray();
    }

    /// <summary>Clears logs, results and errors and returns the number of log lines removed.</summary>
    public int Clear()
    {
        lock (_gate)
        {
            var n = _logs.Count;
            _logs.Clear();
            _results.Clear();
            _errors.Clear();
            return n;
        }
    }

    /// <summary>Waits until results newer than <paramref name="afterVersion"/> arrive (or the timeout passes) and returns them.</summary>
    public async Task<JsonNode?[]> WaitForResultsAsync(long afterVersion, TimeSpan timeout, CancellationToken ct)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (true)
        {
            lock (_gate)
            {
                var newCount = (int)Math.Min(_totalResults - afterVersion, _results.Count);
                if (newCount > 0 || DateTime.UtcNow >= deadline)
                    return _results.Skip(_results.Count - newCount).Select(r => r?.DeepClone()).ToArray();
            }
            await Task.Delay(100, ct);
        }
    }
}
