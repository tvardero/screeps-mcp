using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;
using tvardero.ScreepsMcp.Screeps;

namespace tvardero.ScreepsMcp.Tests.Behavior;

public sealed class ConsoleBufferTests
{
    private static ConsoleBuffer CreateBuffer(int maxSize = 3) =>
        new(Options.Create(new ScreepsOptions { MaxConsoleBuffer = maxSize }));

    private static JsonNode?[] Lines(params string[] lines) => lines.Select(l => (JsonNode?)JsonValue.Create(l)).ToArray();

    [Fact]
    public void Add_KeepsOnlyTheNewestEntries()
    {
        var buffer = CreateBuffer(maxSize: 3);

        buffer.Add(Lines("1", "2", "3", "4", "5"), []);

        var (logs, _) = buffer.Snapshot();
        Assert.Equal(["3", "4", "5"], logs.Select(l => l!.ToString()));
    }

    [Fact]
    public void Snapshot_ReturnsCopiesThatDoNotAliasTheBuffer()
    {
        var buffer = CreateBuffer();
        buffer.Add([new JsonObject { ["a"] = 1 }], []);

        var (logs, _) = buffer.Snapshot();
        logs[0]!["a"] = 99;

        Assert.Equal(1, buffer.Snapshot().Logs[0]!["a"]!.GetValue<int>());
    }

    [Fact]
    public void Clear_EmptiesLogsResultsAndErrors()
    {
        var buffer = CreateBuffer();
        buffer.Add(Lines("log"), Lines("result"));
        buffer.AddError("boom");

        var cleared = buffer.Clear();

        Assert.Equal(1, cleared);
        Assert.Empty(buffer.Snapshot().Logs);
        Assert.Empty(buffer.Snapshot().Results);
        Assert.Empty(buffer.Errors());
    }

    [Fact]
    public async Task WaitForResults_ReturnsOnlyResultsNewerThanTheVersion()
    {
        var buffer = CreateBuffer(maxSize: 10);
        buffer.Add([], Lines("old"));
        var version = buffer.ResultsVersion;

        var waiting = buffer.WaitForResultsAsync(version, TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        buffer.Add([], Lines("new-1", "new-2"));

        var results = await waiting;
        Assert.Equal(["new-1", "new-2"], results.Select(r => r!.ToString()));
    }

    [Fact]
    public async Task WaitForResults_ReturnsEmptyWhenNothingArrivesInTime()
    {
        var buffer = CreateBuffer();

        var results = await buffer.WaitForResultsAsync(buffer.ResultsVersion, TimeSpan.FromMilliseconds(150), TestContext.Current.CancellationToken);

        Assert.Empty(results);
    }

    [Fact]
    public void SetCpu_StoresTheLatestSample()
    {
        var buffer = CreateBuffer();

        buffer.SetCpu(10, 100);
        buffer.SetCpu(12, 200);

        Assert.Equal(12, buffer.LastCpu!.Cpu);
        Assert.Equal(200, buffer.LastCpu.Memory);
    }
}
