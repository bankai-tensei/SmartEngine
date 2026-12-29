using System.Numerics;
using System.Text.Json;
using SmartEngine.Core;

namespace Sample3D.Core;

/// <summary>Entry point of the 3D sample: a small platformer (run, jump, collect coins, reach the goal).</summary>
public sealed class Sample3DModule : GameModule<Sample3DState>
{
    public const string PiecesFile = "pieces.json";

    public override string Name => "sample3d";

    public override SimConfig Config => new() { TicksPerSecond = Tuning.TicksPerSecond };

    public override IGameRules<Sample3DState> CreateRules(Sample3DState state) => new Sample3DRules();

    protected override void RegisterTypes(TypeRegistry types) => types
        .Command<MoveInput>("move")
        .Command<JumpInput>("jump")
        .Command<Restart>("restart")
        .Event<Jumped>("jumped")
        .Event<Bounced>("bounced")
        .Event<Landed>("landed")
        .Event<CoinCollected>("coinCollected")
        .Event<EnemyDefeated>("enemyDefeated")
        .Event<PlayerHurt>("playerHurt")
        .Event<PlayerFell>("playerFell")
        .Event<CheckpointReached>("checkpointReached")
        .Event<LevelCleared>("levelCleared")
        .Event<GameOver>("gameOver")
        .Event<Restarted>("restarted");

    public LevelDef LoadLevel(string name, IContentSource content)
    {
        var file = $"levels/{name}.json";
        try
        {
            return JsonSerializer.Deserialize<LevelDef>(content.ReadText(file), Json) ?? throw new InvalidDataException($"{file} is null.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"{file}: {ex.Message}", ex);
        }
    }

    public override Sample3DState CreateState(JsonElement setup, IContentSource content)
    {
        var options = setup.Deserialize<Sample3DSetup>(Json) ?? new Sample3DSetup();
        var level = LoadLevel(options.Level, content);
        var pieces = Definitions.Load<PieceDef>(content, PiecesFile, Json);
        var state = new Sample3DState
        {
            Level = options.Level,
            Start = options.Start ?? level.Start,
            Goal = level.Goal,
            KillY = level.KillY,
            Checkpoints = level.Checkpoints,
            Coins = level.Coins.Select(c => new Coin { Position = c }).ToList(),
            Enemies = level.Enemies.Select(e => new Enemy { From = e.From, To = e.To, Speed = e.Speed }).ToList(),
        };
        foreach (var s in level.Solids)
        {
            if (!pieces.TryGetValue(s.Piece, out var piece))
                throw new InvalidDataException($"Level {options.Level}: unknown piece '{s.Piece}' (known: {string.Join(", ", pieces.Keys)}).");
            if (s.To != null && s.Seconds <= 0)
                throw new InvalidDataException($"Level {options.Level}: moving piece '{s.Piece}' at {s.At} needs seconds > 0.");
            var size = s.Turn % 2 == 0 ? piece.Size : new Vector3(piece.Size.Z, piece.Size.Y, piece.Size.X);
            float bottom = piece.Standing ? 0 : -size.Y;
            state.Solids.Add(new Solid
            {
                Piece = s.Piece,
                From = s.At,
                To = s.To,
                Turn = s.Turn,
                PeriodTicks = (int)MathF.Round(s.Seconds * Tuning.TicksPerSecond),
                Bounce = piece.Bounce,
                BoxMin = new Vector3(-size.X / 2, bottom, -size.Z / 2),
                BoxMax = new Vector3(size.X / 2, bottom + size.Y, size.Z / 2),
            });
        }
        Sample3DRules.Reset(state);
        return state;
    }
}
