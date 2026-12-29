# Contributing to SmartEngine

[日本語](CONTRIBUTING.ja.md)

Thank you for helping. Bug reports, small fixes and better documentation are all welcome. Before writing a new feature or changing the public API, please open an issue so that we can agree on the design first.

## Before you write code

Read [CLAUDE.md](CLAUDE.md) (in Japanese). It explains how the engine is laid out, the rules the tests enforce, and the pitfalls. The rules that matter most:

- **`Engine/Core`, `Engine/TestKit` and `Games/*/Core` never refer to Godot.** They use the math types of `System.Numerics`.
- **The engine never refers to `Games/`.**
- **No `.tscn`, `.tres` or `.gd` files.** Everything is built in code or from data.
- **Do not build again what Godot already has.**
- Comments and names in the code are in English.

## Set up

You need Windows, the .NET 10 SDK, PowerShell 7, Node.js 22.15 or later, and ffmpeg. Checking pictures needs a graphics card. Get Godot once:

```powershell
pwsh tools/smart.ps1 setup --templates
```

## Check your change

One command runs everything: the tests of the engine, every sample, and new games made from both templates. No window opens.

```powershell
pwsh tools/verify.ps1
```

CI only builds and runs the tests, because its machines have no graphics card. So please run this on your computer before you open a pull request, and look at the screenshots in `Games/*/out/verify/`.

Material you add (pictures, sounds, models) must be free to share under the MIT License or CC0. List where it came from in a `CREDITS.md` beside it, and in [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

By contributing, you agree that your work is released under the [MIT License](LICENSE).
