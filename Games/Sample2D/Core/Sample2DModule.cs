using System.Text.Json;
using SmartEngine.Core;
using SmartEngine.Core.Spatial2D;

namespace Sample2D.Core;

/// <summary>Keep the shades from the lily of light: flowers shoot at them, and stand in their way.</summary>
public sealed class Sample2DModule : GameModule<GardenState>
{
    public override string Name => "sample2d";

    public override SimConfig Config => new() { TicksPerSecond = GardenRules.TicksPerSecond };

    public override IGameRules<GardenState> CreateRules(GardenState state) => new GardenRules(state);

    protected override void RegisterTypes(TypeRegistry types) => types
        .Command<Plant>("plant").Command<DigUp>("digUp").Command<CallWave>("callWave")
        .Event<Planted>("planted").Event<PlantRefused>("plantRefused").Event<DugUp>("dugUp").Event<WaveStarted>("waveStarted")
        .Event<ShotFired>("shotFired").Event<ShotLanded>("shotLanded").Event<ShadeDefeated>("shadeDefeated")
        .Event<LightTaken>("lightTaken").Event<GardenSaved>("gardenSaved").Event<GardenLost>("gardenLost");

    /// <summary>The setup of a scenario is empty: there is one garden.</summary>
    public override GardenState CreateState(JsonElement setup, IContentSource content)
    {
        var garden = JsonSerializer.Deserialize<GardenDef>(content.ReadText("garden.json"), Json) ?? throw new InvalidDataException("garden.json is empty");
        var state = new GardenState
        {
            Garden = garden, Stardust = garden.Stardust, Light = garden.Light,
            FlowerDefs = [.. Definitions.Load<FlowerDef>(content, "flowers.json", Json).Values],
            ShadeDefs = [.. Definitions.Load<ShadeDef>(content, "shades.json", Json).Values],
            Map = GridMap.FromRows([.. garden.Rows.Select(r => r.Replace('o', '#').Replace('~', '#'))]),
            Rift = Find(garden, 'S'), Lily = Find(garden, 'G'),
        };
        foreach (var type in garden.Waves.SelectMany(w => w.Shades).Select(b => b.Type))
            if (!state.ShadeDefs.Exists(d => d.Id == type)) throw new InvalidDataException($"garden.json: unknown shade '{type}'");
        GardenRules.Prepare(state);
        return state;
    }

    private static Cell Find(GardenDef garden, char what)
    {
        int y = garden.Rows.FindIndex(r => r.Contains(what));
        return y >= 0 ? new Cell(garden.Rows[y].IndexOf(what), y) : throw new InvalidDataException($"garden.json has no '{what}'");
    }
}
