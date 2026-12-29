using System.Numerics;
using System.Text.Json;
using SmartEngine.Core;

namespace SmartEngine.Tests.Core;

public class JsonTests
{
    private static JsonSerializerOptions Json => Toy.Module.Json;

    [Fact]
    public void Command_RoundTripsThroughTypeDiscriminator()
    {
        ICommand cmd = new MoveCommand(new Vector2(1.5f, -2));
        var json = JsonSerializer.Serialize(cmd, Json);
        Assert.Equal("""{"$type":"move","target":[1.5,-2]}""", json);
        Assert.Equal(cmd, JsonSerializer.Deserialize<ICommand>(json, Json));
    }

    [Fact]
    public void TypeDiscriminator_MayComeAfterOtherProperties()
    {
        var cmd = JsonSerializer.Deserialize<ICommand>("""{ "amount": 4, "$type": "add" }""", Json);
        Assert.Equal(new AddCommand(4), cmd);
    }

    [Fact]
    public void UnknownType_ThrowsNamingIt()
    {
        var ex = Assert.ThrowsAny<JsonException>(() =>
            JsonSerializer.Deserialize<ICommand>("""{ "$type": "teleport", "x": 1 }""", Json));
        Assert.Contains("teleport", ex.Message);
    }

    [Fact]
    public void UnregisteredType_CannotBeSerialized() =>
        Assert.ThrowsAny<Exception>(() => JsonSerializer.Serialize<ICommand>(new UnregisteredCommand(1), Json));

    [Fact]
    public void Events_ArePolymorphicToo()
    {
        IGameEvent e = new AddedEvent(3, 7);
        var json = JsonSerializer.Serialize(e, Json);
        Assert.Equal("""{"$type":"added","total":3,"tick":7}""", json);
        Assert.Equal(e, JsonSerializer.Deserialize<IGameEvent>(json, Json));
    }

    [Fact]
    public void Vectors_AreArrays()
    {
        Assert.Equal("[1,2.5]", JsonSerializer.Serialize(new Vector2(1, 2.5f), Json));
        Assert.Equal("[1,2,3]", JsonSerializer.Serialize(new Vector3(1, 2, 3), Json));
        Assert.Equal(new Vector3(1, 2, 3), JsonSerializer.Deserialize<Vector3>("[1, 2, 3]", Json));
        Assert.ThrowsAny<JsonException>(() => JsonSerializer.Deserialize<Vector2>("[1]", Json));
        Assert.ThrowsAny<JsonException>(() => JsonSerializer.Deserialize<Vector2>("""{"x":1,"y":2}""", Json));
    }

    [Fact]
    public void Enums_AreCamelCaseStrings() =>
        Assert.Equal("\"realTime\"", JsonSerializer.Serialize(ScenarioMode.RealTime, Json));

    [Fact]
    public void Registry_RejectsDuplicates()
    {
        var reg = new TypeRegistry().Command<AddCommand>("add");
        Assert.Throws<ArgumentException>(() => reg.Command<AddCommand>("add2"));
        Assert.Throws<ArgumentException>(() => reg.Command<MoveCommand>("add"));
    }
}

public class SaveLoadTests
{
    private static Simulation<ToyState> StartedWithAi(ulong seed)
    {
        var sim = Toy.NewSim(seed);
        sim.Sources.Add(new ToyAi());
        sim.Submit(new MoveCommand(new Vector2(4, -3)), 1);
        sim.Submit(new AddCommand(2), 3);
        sim.Submit(new AddCommand(5), 25); // still pending at save time
        sim.Submit(new MoveCommand(new Vector2(0, 0)), 30);
        return sim;
    }

    [Fact]
    public void SaveLoadContinue_EqualsStraightRun()
    {
        var straight = StartedWithAi(11);
        straight.RunTicks(40);

        var first = StartedWithAi(11);
        first.RunTicks(12);
        var save = Toy.Module.Save(first);
        var loaded = Toy.Module.Load(save);
        loaded.Sources.Add(new ToyAi()); // sources are not saved; re-attach

        Assert.Equal(12, loaded.Tick);
        Assert.Equal(first.Queue.Pending, loaded.Queue.Pending);
        Assert.Equal(first.Queue.NextSeq, loaded.Queue.NextSeq);
        Assert.Equal(first.Rng.State, loaded.Rng.State);
        Assert.Equal(first.SourceRng.State, loaded.SourceRng.State);
        Assert.Equal(save, Toy.Module.Save(loaded));

        loaded.RunTicks(28);
        Assert.Equal(Toy.Digest(straight), Toy.Digest(loaded));
        Assert.Equal(straight.Log.Entries, loaded.Log.Entries);
    }

    [Fact]
    public void Load_RejectsOtherFormatVersion()
    {
        var save = Toy.Module.Save(Toy.NewSim()).Replace("\"formatVersion\":1", "\"formatVersion\":99");
        var ex = Assert.Throws<InvalidDataException>(() => Toy.Module.Load(save));
        Assert.Contains("99", ex.Message);
    }

    [Fact]
    public void Digest_IsLowercaseSha256Hex()
    {
        var digest = Toy.Digest(Toy.NewSim());
        Assert.Matches("^[0-9a-f]{64}$", digest);
    }

    [Fact]
    public void Determinism_SameSeedAndCommandsGiveSameDigest()
    {
        var a = StartedWithAi(21);
        var b = StartedWithAi(21);
        var c = StartedWithAi(22);
        a.RunTicks(50);
        b.RunTicks(50);
        c.RunTicks(50);
        Assert.Equal(Toy.Digest(a), Toy.Digest(b));
        Assert.NotEqual(Toy.Digest(a), Toy.Digest(c));
    }
}

public class ReplayTests
{
    [Fact]
    public void ReplayOfLog_WithoutSources_ReproducesDigest()
    {
        var original = Toy.NewSim(77);
        original.Sources.Add(new ToyAi());
        original.Submit(new MoveCommand(new Vector2(-3, 3)), 4);
        original.Submit(new AddCommand(1), 4);
        original.RunTicks(60);
        Assert.True(original.Log.Entries.Count > 10); // the AI contributed commands

        var replay = Replay.Run(new ToyState(), new ToyRules(), 77, original.Log.Entries, original.Tick);

        Assert.Equal(60, replay.Tick);
        Assert.Equal(Toy.Digest(original), Toy.Digest(replay));
        Assert.Equal(original.Rng.State, replay.Rng.State);
    }

    [Fact]
    public void ReplayOfLog_SurvivesJsonRoundTrip()
    {
        var original = Toy.NewSim(5);
        original.Sources.Add(new ToyAi());
        original.RunTicks(30);
        var json = JsonSerializer.Serialize(original.Log.Entries, Toy.Module.Json);
        var log = JsonSerializer.Deserialize<List<ScheduledCommand>>(json, Toy.Module.Json)!;

        var replay = Replay.Run(new ToyState(), new ToyRules(), 5, log, 30);
        Assert.Equal(Toy.Digest(original), Toy.Digest(replay));
    }
}
