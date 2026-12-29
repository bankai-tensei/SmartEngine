using Godot;
using Sample3D.Core;
using SmartEngine.Core;
using SmartEngine.Runtime;

namespace Sample3D.View;

/// <summary>Placeholder sounds, here only to judge sound in 3D by ear. To remove them: delete this file, its line in
/// Sample3DView.Build and assets/sounds/trial.</summary>
public sealed class TrialSounds
{
    private const string Folder = "sounds/trial/";

    private readonly Audio _audio;
    private readonly Sample3DState _state;
    private readonly IReadOnlyList<Node3D> _enemies;
    private readonly Sound?[] _slimes;

    public TrialSounds(GameRunner<Sample3DState> runner, Simulation<Sample3DState> sim, IReadOnlyList<Node3D> solids, IReadOnlyList<Node3D> enemies, Node3D goal)
    {
        (_audio, _state, _enemies) = (runner.Audio, sim.State, enemies);
        _slimes = new Sound?[enemies.Count];

        // Loops that stay with a thing: quieter further away, heard from its side.
        for (int i = 0; i < solids.Count; i++)
            if (_state.Solids[i].To != null) _audio.LoopOn(Folder + "lift.wav", solids[i], 0.7f, range: 26);
        _audio.LoopOn(Folder + "goal.wav", goal, 0.8f, range: 32);
        StartSlimes();

        var events = sim.Events;
        // The hero's own sounds have no place: they are always as loud.
        events.Subscribe<Jumped>(_ => _audio.Play(Folder + Take("jump"), 0.7f));
        events.Subscribe<CheckpointReached>(_ => _audio.Play(Folder + "checkpoint.wav", 0.9f));
        events.Subscribe<LevelCleared>(_ => _audio.Play(Folder + "checkpoint.wav", pitch: 0.75f));
        events.Subscribe<CoinCollected>(e => _audio.PlayAt(Folder + Take("coin"), _state.Coins[e.Coin].Position.ToGodot(), 0.7f));
        events.Subscribe<Bounced>(e => _audio.PlayOn(Folder + "boing.wav", solids[e.Solid]));
        events.Subscribe<EnemyDefeated>(e =>
        {
            _slimes[e.Enemy]?.Stop();
            _audio.PlayAt(Folder + "squash.wav", _state.Enemies[e.Enemy].Position.ToGodot());
        });
        events.Subscribe<Restarted>(_ => StartSlimes());
    }

    private void StartSlimes()
    {
        for (int i = 0; i < _slimes.Length; i++)
        {
            if (_state.Enemies[i].Defeated || _slimes[i] is { Playing: true }) continue;
            _slimes[i] = _audio.LoopOn(Folder + "slime.wav", _enemies[i], pitch: 1 + i * 0.12f, range: 24);
        }
    }

    private static string Take(string name) => $"{name}_{GD.RandRange(1, 3)}.wav";
}
