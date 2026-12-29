<p align="center">
  <img src="Engine/Logo/smart-engine.svg" alt="SmartEngine" width="420">
</p>

<h3 align="center">Make games with an AI agent, in code and data alone.</h3>

<p align="center">
  <a href="https://github.com/bankai-tensei/SmartEngine/actions/workflows/ci.yml"><img src="https://github.com/bankai-tensei/SmartEngine/actions/workflows/ci.yml/badge.svg" alt="CI"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-blue.svg" alt="MIT License"></a>
  <img src="https://img.shields.io/badge/platform-Windows-555" alt="Windows">
</p>

<p align="center"><a href="README.ja.md">日本語</a></p>

SmartEngine is a base for making games with coding agents. Drawing, input, sound, UI and export are left to the official build of [Godot 4 .NET](https://godotengine.org). On top of it sits a layer that lets an agent write, check and fix a game quickly, without ever opening an editor.

It is one command, `smart`. Each game is a folder of its own, and pins the version of the engine it uses.

| | |
|---|---|
| ![A girl with lavender hair in a meadow, drawn like anime](docs/images/anime.jpg) | ![A wooden station by the sea in summer](docs/images/realistic.jpg) |
| **SampleAnime**: an anime look, with faces, gestures and hair that moves | **SampleReal**: a realistic place, with sky, sea and plants |
| ![The title screen of a 3D platformer with a robot](docs/images/platformer.jpg) | ![The words SMART ENGINE built of blocks over a landscape](docs/images/opening.jpg) |
| **Sample3D**: a 3D platformer whose models are written in code | The engine's opening, shown only if a game asks for it |

## How it works

- **Rules and pictures are apart.** The rules of a game are plain C# that cannot refer to Godot. They run in fixed steps with seeded random numbers, so the same commands always give the same result, and tests run them without Godot.
- **One command checks everything.** `smart verify` builds the game, runs its tests, plays every scenario in Godot, compares the result with the rules run on their own, and takes screenshots. No window opens.
- **An agent can see what it made.** `smart film` lays out a movement as a sheet of pictures, `smart photo` takes pictures from fixed cameras and measures what they cost to draw, and `smart pace` finds the moments where the game stalls.
- **No editor files.** Scenes are built in code. The Godot project files are generated, and are not committed.
- **3D models and textures as code.** Models are written with Three.js, and textures are computed. `smart` converts them and renders previews.
- **The usual parts are there**: title, pause, settings and save screens, sound in 3D, character movement, cameras, daylight, water, an anime look, and people who walk, run and make faces.

## Requirements

- Windows. Other systems are not supported yet.
- [.NET 10 SDK](https://dotnet.microsoft.com/download) and [PowerShell 7](https://learn.microsoft.com/powershell/scripting/install/installing-powershell-on-windows)
- [Node.js](https://nodejs.org) 22.15 or later, for models and textures written in code (the 3D template uses them)
- [ffmpeg](https://ffmpeg.org), only for textures written in code and for sounds that Godot cannot read, such as m4a

Players of an exported game need none of these.

## Get started

The package is not on nuget.org. Build it from this repository; it goes to a folder on your computer (`%LOCALAPPDATA%\SmartEngine\feed`).

```powershell
git clone https://github.com/bankai-tensei/SmartEngine.git
```

```powershell
cd SmartEngine
```

```powershell
pwsh tools/pack.ps1
```

```powershell
dotnet tool install -g SmartEngine.Tool --add-source "$env:LOCALAPPDATA\SmartEngine\feed"
```

Download Godot and its export templates, once per computer:

```powershell
smart setup --templates
```

Then make a game anywhere you like (leave out `--3d` for a 2D one):

```powershell
smart new MyGame --3d
```

```powershell
cd MyGame
```

```powershell
dotnet tool restore
```

```powershell
dotnet smart verify
```

```powershell
dotnet smart run
```

Now open the folder with your coding agent and say what you want to make. The `CLAUDE.md` in it tells the agent to read `dotnet smart guide` first, which holds everything about writing a game.

## Commands

| Command | What it does |
|---|---|
| `smart new <Name> [--3d]` | Makes a game |
| `smart verify` | Builds, tests and plays every scenario, with screenshots |
| `smart film [scenario]` | Pictures of a movement, as a sheet and a page to step through |
| `smart photo [view...]` | Pictures from fixed cameras, and what they cost to draw |
| `smart pace [scenario]` | Plays at real speed and lists the frames that took too long |
| `smart models` / `textures` / `shaders` | Builds them and renders previews |
| `smart run` | Opens the game in a window, for a person to play |
| `smart export` | Exports the game for Windows and checks the result |
| `smart guide [topic]` | How to write a game with this version |

Inside a game, write `dotnet smart` to use the version the game pins.

## Documentation

The documentation is in Japanese for now. Comments in the code are in English.

- [Engine/Cli/guide.md](Engine/Cli/guide.md): how to make a game
- [Engine/Modeling](Engine/Modeling): guides to models, textures, shaders, the anime look and characters
- [CLAUDE.md](CLAUDE.md): how the engine itself is built, and how to work on it
- [CONTRIBUTING.md](CONTRIBUTING.md): how to take part
- [CHANGELOG.md](CHANGELOG.md)

SmartEngine is before 1.0, so a new version may change its API. A game stays on the version it pins until you raise it.

## License

[MIT](LICENSE), including the samples and Sena, the girl in SampleAnime. Material from others, and what was made with generative AI, is listed in [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

An exported game contains Godot and .NET, so [ship their license texts with it](https://docs.godotengine.org/en/stable/about/complying_with_licenses.html).
