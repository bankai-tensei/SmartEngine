using System.Numerics;
using SampleAnime.Core;
using SmartEngine.Core;
using SmartEngine.TestKit;

namespace SampleAnime.Tests;

public class MeadowTests
{
    private static readonly SampleAnimeModule Module = new();
    private static readonly string Data = Path.Combine(AppContext.BaseDirectory, "data");
    private static readonly IContentSource Content = new DirectoryContentSource(Data);

    private static Scenario Load(string name) => SimTest.LoadScenario(Module, Path.Combine(Data, "scenarios", name + ".json"));

    private static Simulation<MeadowState> Meadow() => Module.CreateSimulation(Load("default"), Content);

    public static TheoryData<string> Scenarios => new(Directory.GetFiles(Path.Combine(Data, "scenarios"), "*.json")
        .Select(f => Path.GetFileNameWithoutExtension(f)!).Order(StringComparer.Ordinal));

    [Theory]
    [MemberData(nameof(Scenarios))]
    public void EveryScenario_IsDeterministic_SavesAndReplays(string name)
    {
        var scenario = Load(name);
        SimTest.AssertDeterministic(Module, scenario, Content);
        SimTest.AssertSaveLoadTransparent(Module, scenario, Content, scenario.Ticks / 2);
        SimTest.AssertReplayMatches(Module, scenario, Content);
    }

    [Fact]
    public void Running_FollowsTheHills()
    {
        var sim = Meadow();
        var start = sim.State.Player.Position;
        sim.Submit(new MoveInput(new Vector2(0, 1)));
        sim.RunTicks(120);
        var p = sim.State.Player;
        Assert.True(p.OnGround);
        Assert.InRange(p.Position.Z - start.Z, 7, 10);
        Assert.Equal(Hills.Instance.Height(p.Position.X, p.Position.Z), p.Position.Y, 2);
    }

    [Fact]
    public void Jump_LeavesTheGroundAndLands()
    {
        var sim = Meadow();
        var events = SimTest.CollectEvents(sim, () =>
        {
            sim.Submit(new JumpInput(true));
            sim.RunTicks(120);
        });
        Assert.Single(events.OfType<Jumped>());
        Assert.Single(events.OfType<Landed>());
    }

    [Fact]
    public void Emotes_OnlyWhileStanding()
    {
        var sim = Meadow();
        Assert.Single(SimTest.CollectEvents(sim, () => { sim.Submit(new EmoteInput(Emote.Wave)); sim.RunTicks(2); }).OfType<Emoted>());
        sim.Submit(new MoveInput(new Vector2(0, 1)));
        sim.RunTicks(60);
        Assert.Empty(SimTest.CollectEvents(sim, () => { sim.Submit(new EmoteInput(Emote.Wave)); sim.RunTicks(2); }).OfType<Emoted>());
    }

    [Fact]
    public void OverTheCliff_BackToTheStart()
    {
        var sim = Meadow();
        var start = sim.State.Player.Position;
        var events = SimTest.CollectEvents(sim, () =>
        {
            sim.Submit(new MoveInput(new Vector2(0, -1)));
            for (int i = 0; i < 60 * 30 && Vector3.Distance(sim.State.Player.Position, start) < 0.01f; i++) sim.StepOnce();
            for (int i = 0; i < 60 * 30 && Vector3.Distance(sim.State.Player.Position, start) > 0.01f; i++) sim.StepOnce();
        });
        Assert.Single(events.OfType<Returned>());
    }
}
