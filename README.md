<p align="center">
  <img src="Engine/Logo/smart-engine.svg" alt="SmartEngine" width="400">
</p>

<h3 align="center">Tell your coding agent what game you want.<br>It writes the game, plays it, looks at it, and fixes what is wrong.</h3>

<p align="center">
  <a href="https://github.com/bankai-tensei/SmartEngine/actions/workflows/ci.yml"><img src="https://github.com/bankai-tensei/SmartEngine/actions/workflows/ci.yml/badge.svg" alt="CI"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-blue.svg" alt="MIT License"></a>
  <img src="https://img.shields.io/badge/platform-Windows-555" alt="Windows">
  <img src="https://img.shields.io/badge/Godot-4.7%20.NET-478cbf" alt="Godot 4.7 .NET">
</p>

<p align="center">
  <a href="#get-started"><b>Get started</b></a> ·
  <a href="#the-samples">Samples</a> ·
  <a href="Engine/Cli/guide.md">Guide</a> ·
  <a href="README.ja.md">日本語</a>
</p>

<table>
  <tr>
    <td width="50%"><img src="docs/images/garden.webp" alt="Flowers in a sunny garden shoot magic at a line of dark shades, after Sena cuts in to announce the last wave"></td>
    <td width="50%"><img src="docs/images/platformer.webp" alt="A small robot runs across floating islands, collects coins and rides a lift"></td>
  </tr>
</table>

<p align="center"><sub>Two of the samples, recorded with the engine's own <code>smart film</code>. No editor and no scene files: the scenes are built in code.</sub></p>

Coding agents write code well. Games are where they get stuck: the work happens in an editor they cannot click, and the result is something they cannot see. So they hand you a game that compiles, and you find out that it does not work.

SmartEngine gives the agent hands and eyes. [Godot 4](https://godotengine.org) draws, plays the sound and exports the game. On top of it, one command, `smart`, builds the game, plays it, takes pictures of it, and says what is wrong in words an agent can act on.

## It finds out before you do

Here is what happened when we made the jump in the platformer above (Sample3D) a little weaker, from 11 to 9. The game still compiled. But among its tests is a bot that plays the level to the end, and `smart verify` answered (shortened):

```text
PASS  build                                   2.7s
FAIL  test                                    3.3s  tests failed

  Failed JumpHeightDependsOnHowLongTheButtonIsHeld
    Range:  (1.89999998 - 2.29999995)
    Actual: 1.37222183

  Failed Garden_CanBeCleared
    stuck at <10.8, 3.6, -20.4> (tick 1081, health 0)
```

One small number, and the level could no longer be finished. The agent learns that in seconds, and even where the player got stuck, instead of you learning it an hour later.

## It looks at its own work

Tests cannot tell whether a jump looks right, so the agent looks. `smart film` plays a scenario and lays it out on one sheet, with the time and what happened under each picture:

![Twenty pictures of the platformer from start to "STAGE CLEAR!", each with its time and events such as Jumped, CoinCollected and Landed](docs/images/film.jpg)

`smart photo` takes pictures from cameras you choose, and measures what they cost to draw. `smart pace` plays at real speed and lists the moments where the game stalls. All of it runs without opening a window, so you can keep working.

## The samples

<table>
  <tr>
    <td width="50%"><img src="docs/images/garden-title.jpg" alt="Title screen of the 2D sample: Sena before a magic circle, with petals in the wind"></td>
    <td width="50%"><img src="docs/images/platformer-title.jpg" alt="Title screen of the 3D platformer: a robot, coins and floating islands"></td>
  </tr>
  <tr>
    <td valign="top"><b><a href="Games/Sample2D">Sample2D</a></b><br>A tower defense in 2D. Plant magic flowers, and the shades look for another way around them. Four waves, a boss, and cut-ins like in an anime.</td>
    <td valign="top"><b><a href="Games/Sample3D">Sample3D</a></b><br>A 3D platformer with enemies, lifts and checkpoints. Even its 3D models are written in code.</td>
  </tr>
  <tr>
    <td width="50%"><img src="docs/images/sena.webp" alt="Sena, a girl with long lavender hair, waves, talks and cheers in a meadow"></td>
    <td width="50%"><img src="docs/images/realistic.jpg" alt="A wooden station beside a summer sea"></td>
  </tr>
  <tr>
    <td valign="top"><b><a href="Games/SampleAnime">SampleAnime</a></b><br>Two-tone shading, outlines, gestures, faces, and hair that sways. Sena is the engine's own character, and you may use her in your games.</td>
    <td valign="top"><b><a href="Games/SampleReal">SampleReal</a></b><br>A station by the sea in summer, to walk through in first person. Sky, water, plants, and materials from photos.</td>
  </tr>
</table>

**[Sample](Games/Sample)** is the smallest one, made to be read first.

## What you get

- **The parts every game needs.** Title, pause, settings and save screens, sound placed in 3D, character movement, cameras, gamepads. The way each screen looks is yours to replace.
- **A world to put it in.** Daylight, clouds, water, terrain and plants, realistic or anime. People who walk, run, gesture and change their faces.
- **3D models and textures from code.** Models are written with Three.js, textures are computed, and previews are rendered for the agent to check. Models made in other tools work too.
- **The same result every time.** Rules are plain C# with fixed steps and seeded random numbers. That is what makes saves, replays and tests reliable.
- **Nothing hidden.** The rules cannot touch Godot, the project files are generated, and what you commit is code, data and assets.
- **Upgrades on your terms.** Each game is a folder of its own and pins its engine version. It changes only when you say so.

## Get started

You need Windows, the [.NET 10 SDK](https://dotnet.microsoft.com/download), [PowerShell 7](https://learn.microsoft.com/powershell/scripting/install/installing-powershell-on-windows) and [Node.js](https://nodejs.org) 22.15 or later. Those who play your game need none of these.

**1. Install the engine**, once per computer. The last line downloads Godot.

```powershell
git clone https://github.com/bankai-tensei/SmartEngine.git
cd SmartEngine
pwsh tools/pack.ps1
dotnet tool install -g SmartEngine.Tool --add-source "$env:LOCALAPPDATA\SmartEngine\feed"
smart setup --templates
```

**2. Make a game**, in any folder you like. It starts as a small 3D game that already runs; leave out `--3d` for 2D.

```powershell
smart new MyGame --3d
cd MyGame
dotnet tool restore
dotnet smart run
```

**3. Open `MyGame` with your coding agent and say what you want.** For example:

> Make the player a fox. Add a double jump, and a snowy level that needs it.

The `CLAUDE.md` in the folder sends the agent to `dotnet smart guide`, which holds all it needs to know. If your agent does not read `CLAUDE.md`, tell it to start there.

## Commands

| Command | What it does |
|---|---|
| `smart new <Name> [--3d]` | Makes a game |
| `smart verify` | Builds, tests and plays every scenario, with screenshots |
| `smart film [scenario]` | Lays out a movement as a sheet, and a page to step through |
| `smart photo [view...]` | Takes pictures from set cameras and measures what they cost to draw |
| `smart pace [scenario]` | Plays at real speed and lists the frames that took too long |
| `smart models` / `textures` / `shaders` | Builds them and renders previews |
| `smart run` | Opens the game in a window, for you to play |
| `smart export` | Exports the game for Windows and checks the result |
| `smart guide [topic]` | Explains how to write a game with this version |

Inside a game, write `dotnet smart` to use the version that the game pins.

## Good to know

- **Windows only** for now, both to develop and to export.
- **Before 1.0.** A new version may change the API. Your game stays on the version it pins.
- **The guides are in Japanese** for now. Coding agents can read them, and comments in the code are in English.
- [ffmpeg](https://ffmpeg.org) is needed only for textures written in code, and for sounds that Godot cannot read, such as m4a.

## More

- [Engine/Cli/guide.md](Engine/Cli/guide.md): how to make a game
- [Engine/Modeling](Engine/Modeling): models, textures, shaders, the anime look and characters
- [CLAUDE.md](CLAUDE.md): how the engine itself is built
- [CONTRIBUTING.md](CONTRIBUTING.md), [CHANGELOG.md](CHANGELOG.md), [SECURITY.md](SECURITY.md)

## License

[MIT](LICENSE), including the samples and Sena. Material from others, and what was made with generative AI, is listed in [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

A game you export contains Godot and .NET, so [ship their license texts with it](https://docs.godotengine.org/en/stable/about/complying_with_licenses.html).
