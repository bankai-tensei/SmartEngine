using System.Numerics;
using SmartEngine.Core;
using SmartEngine.Core.Spatial2D;

namespace Sample2D.Core;

public sealed class GardenRules : IGameRules<GardenState>
{
    public const int TicksPerSecond = 30;
    private const float ShotSpeed = 9, Dt = 1f / TicksPerSecond;

    private readonly GridPathfinder _paths;
    private readonly SpatialHash _near = new(2); // where the shades are; filled anew every tick, so it is not part of the state
    private readonly List<int> _found = [];
    private readonly List<Vector2> _path = [];

    public GardenRules(GardenState state) => _paths = new GridPathfinder(state.Map);

    /// <summary>Completes a state that was just made.</summary>
    public static void Prepare(GardenState state)
    {
        if (!new GridPathfinder(state.Map).TryFindPath(state.Map.CellCenter(state.Rift), state.Map.CellCenter(state.Lily), state.Route))
            throw new InvalidDataException("There is no way from the rift to the light.");
        state.WaitTicks = Ticks(state.Garden.Waves[0].Wait);
    }

    public static int Refund(FlowerDef def) => def.Cost * 7 / 10;

    private static int Ticks(float seconds) => (int)MathF.Round(seconds * TicksPerSecond);

    private static FlowerDef Def(GardenState state, string flower) => state.FlowerDefs.Find(d => d.Id == flower)!;

    private static ShadeDef ShadeDef(GardenState state, string shade) => state.ShadeDefs.Find(d => d.Id == shade)!;

    // ---------------------------------------------------------------- commands

    public void Apply(GardenState state, ICommand command, SimContext ctx)
    {
        if (state.Phase != Phase.Playing) return;
        switch (command)
        {
            case Plant plant when state.FlowerDefs.Find(d => d.Id == plant.Type) is { } def:
                if (WhyNot(state, def, plant.Cell) is { } why) ctx.Emit(new PlantRefused(plant.Type, plant.Cell, why));
                else
                {
                    state.Map.SetWalkable(plant.Cell, false);
                    FindWays(state);
                    state.Stardust -= def.Cost;
                    var flower = new Flower { Id = state.NextId++, Type = def.Id, Cell = plant.Cell, Cooldown = Ticks(0.4f) };
                    state.Flowers.Add(flower);
                    ctx.Emit(new Planted(flower.Id, flower.Type, flower.Cell));
                }
                break;
            case DigUp dig when state.FlowerAt(dig.Cell) is { } flower:
                state.Flowers.Remove(flower);
                state.Map.SetWalkable(dig.Cell, true);
                FindWays(state);
                int refund = Refund(Def(state, flower.Type));
                state.Stardust += refund;
                ctx.Emit(new DugUp(flower.Id, flower.Cell, refund));
                break;
            case CallWave when state.Peace:
                state.WaitTicks = 0;
                break;
        }
    }

    /// <summary>Why this flower cannot be planted here now, or null if it can.</summary>
    public Refusal? WhyNot(GardenState state, FlowerDef def, Cell cell)
    {
        if (!state.Map.IsWalkable(cell) || cell == state.Rift || cell == state.Lily) return Refusal.NotGrass;
        if (state.Stardust < def.Cost) return Refusal.TooDear;
        var center = state.Map.CellCenter(cell);
        if (state.Shades.Exists(b => Vector2.Distance(b.Position, center) < 0.8f)) return Refusal.ShadeInTheWay;

        // Try it: whoever is in the garden, or still comes, must be able to reach the light.
        state.Map.SetWalkable(cell, false);
        var lily = state.Map.CellCenter(state.Lily);
        bool open = _paths.TryFindPath(state.Map.CellCenter(state.Rift), lily, _path) && state.Shades.TrueForAll(b => _paths.TryFindPath(b.Position, lily, _path));
        state.Map.SetWalkable(cell, true);
        return open ? null : Refusal.WouldCloseTheWay;
    }

    private void FindWays(GardenState state)
    {
        var lily = state.Map.CellCenter(state.Lily);
        _paths.TryFindPath(state.Map.CellCenter(state.Rift), lily, state.Route);
        foreach (var shade in state.Shades) _paths.TryFindPath(shade.Position, lily, shade.Path);
    }

    // ---------------------------------------------------------------- time

    public void Step(GardenState state, SimContext ctx)
    {
        if (state.Phase != Phase.Playing) return;
        ComeOut(state, ctx);
        Walk(state, ctx);
        if (state.Phase != Phase.Playing) return;
        _near.Clear();
        foreach (var shade in state.Shades) _near.Set(shade.Id, shade.Position);
        Shoot(state, ctx);
        FlyShots(state, ctx);
        if (state.Shades.Count > 0 || state.Arrivals.Count > 0 || state.WaitTicks > 0) return;

        // The last shade of a wave is gone.
        if (state.Wave < state.Garden.Waves.Count) state.WaitTicks = Ticks(state.Garden.Waves[state.Wave].Wait);
        else
        {
            state.Phase = Phase.Saved;
            state.Shots.Clear();
            ctx.Emit(new GardenSaved(state.Light));
        }
    }

    private static void ComeOut(GardenState state, SimContext ctx)
    {
        if (state.Peace && --state.WaitTicks <= 0)
        {
            state.WaitTicks = 0;
            float at = 0;
            foreach (var group in state.Garden.Waves[state.Wave].Shades)
                for (int i = 0; i < group.Count; i++, at += group.Every) state.Arrivals.Add(new Arrival { Ticks = Ticks(at), Type = group.Type });
            state.Wave++;
            ctx.Emit(new WaveStarted(state.Wave));
        }
        foreach (var arrival in state.Arrivals)
            if (arrival.Ticks-- <= 0)
                state.Shades.Add(new Shade
                {
                    Id = state.NextId++, Type = arrival.Type, Health = ShadeDef(state, arrival.Type).Health,
                    Position = state.Map.CellCenter(state.Rift), Path = [.. state.Route],
                });
        state.Arrivals.RemoveAll(a => a.Ticks < 0);
    }

    private static void Walk(GardenState state, SimContext ctx)
    {
        foreach (var shade in state.Shades)
        {
            float left = ShadeDef(state, shade.Type).Speed * shade.Slow * Dt;
            while (shade.Path.Count > 0)
            {
                float distance = Vector2.Distance(shade.Position, shade.Path[0]);
                if (distance > left)
                {
                    shade.Position += (shade.Path[0] - shade.Position) * (left / distance);
                    break;
                }
                left -= distance;
                shade.Position = shade.Path[0];
                shade.Path.RemoveAt(0);
            }
            if (shade.SlowTicks > 0 && --shade.SlowTicks == 0) shade.Slow = 1;
            if (shade.Path.Count > 0) continue;
            state.Light = Math.Max(0, state.Light - ShadeDef(state, shade.Type).Light);
            ctx.Emit(new LightTaken(shade.Id, state.Light));
        }
        state.Shades.RemoveAll(b => b.Path.Count == 0);
        if (state.Light > 0) return;
        state.Phase = Phase.Lost;
        ctx.Emit(new GardenLost());
    }

    private void Shoot(GardenState state, SimContext ctx)
    {
        foreach (var flower in state.Flowers)
        {
            if (flower.Cooldown > 0 && --flower.Cooldown > 0) continue;
            var def = Def(state, flower.Type);
            var from = state.Map.CellCenter(flower.Cell);
            _near.QueryCircle(from, def.Range, _found);
            // The shade closest to the light; of equal ones the oldest.
            Shade? target = null;
            float best = float.MaxValue;
            foreach (int id in _found)
            {
                var shade = state.Shades.Find(b => b.Id == id)!;
                float way = WayLeft(shade);
                if (way < best) (target, best) = (shade, way);
            }
            if (target == null) continue;
            flower.Cooldown = Ticks(def.Seconds);
            state.Shots.Add(new Shot { Id = state.NextId++, Type = flower.Type, Position = from, Target = target.Id, Aim = target.Position });
            ctx.Emit(new ShotFired(flower.Id, target.Id));
        }
    }

    public static float WayLeft(Shade shade)
    {
        float way = 0;
        var at = shade.Position;
        foreach (var next in shade.Path)
        {
            way += Vector2.Distance(at, next);
            at = next;
        }
        return way;
    }

    private void FlyShots(GardenState state, SimContext ctx)
    {
        foreach (var shot in state.Shots)
        {
            var target = state.Shades.Find(b => b.Id == shot.Target);
            if (target != null) shot.Aim = target.Position;
            else shot.Target = 0;
            float distance = Vector2.Distance(shot.Position, shot.Aim), step = ShotSpeed * Dt;
            if (distance > step)
            {
                shot.Position += (shot.Aim - shot.Position) * (step / distance);
                continue;
            }
            shot.Position = shot.Aim;
            Land(state, shot, target, ctx);
            shot.Target = -1;
        }
        state.Shots.RemoveAll(s => s.Target == -1);
    }

    private void Land(GardenState state, Shot shot, Shade? target, SimContext ctx)
    {
        var def = Def(state, shot.Type);
        ctx.Emit(new ShotLanded(shot.Type, shot.Position));
        if (def.Splash > 0)
        {
            _near.QueryCircle(shot.Position, def.Splash, _found);
            foreach (int id in _found)
                if (state.Shades.Find(b => b.Id == id) is { } shade) Hit(shade);
        }
        else if (target != null) Hit(target);

        void Hit(Shade shade)
        {
            shade.Health -= def.Damage;
            if (def.Slow > 0) (shade.Slow, shade.SlowTicks) = (def.Slow, Ticks(def.SlowSeconds));
            if (shade.Health > 0) return;
            int stardust = ShadeDef(state, shade.Type).Stardust;
            state.Shades.Remove(shade);
            state.Stardust += stardust;
            state.Defeated++;
            ctx.Emit(new ShadeDefeated(shade.Id, shade.Type, shade.Position, stardust));
        }
    }
}
