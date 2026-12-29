# Third-party notices

SmartEngine is licensed under the [MIT License](LICENSE). It includes the following material, under its own license.

## Included in the engine

| What | Where | Source | License |
|---|---|---|---|
| Three.js, the parts useful for making models | `Engine/Modeling/three/` | [three.js](https://github.com/mrdoob/three.js) 0.188.0, Copyright © 2010-2026 three.js authors | MIT, [LICENSE](Engine/Modeling/three/LICENSE) |
| meshoptimizer's simplifier, as Three.js carries it | `Engine/Modeling/three/examples/jsm/libs/meshopt_simplifier.module.js` | [meshoptimizer](https://github.com/zeux/meshoptimizer), Copyright (C) 2016-2026 Arseny Kapoulkine | MIT, stated in the file |
| potpack, as Three.js carries it | `Engine/Modeling/three/examples/jsm/libs/potpack.module.js` | [potpack](https://github.com/mapbox/potpack), Copyright (c) 2018 Mapbox | ISC, in the file |

## Used only by the samples

| What | Where | Source | License |
|---|---|---|---|
| Photo materials and the sky, files that start with `photo_` | `Games/SampleReal/assets/textures/` | [Poly Haven](https://polyhaven.com); each asset is listed in [CREDITS.md](Games/SampleReal/assets/textures/CREDITS.md) | CC0 |

## Made with generative AI

These are part of SmartEngine and under its license; this is how they were made.

- Sena (星名), the character in `Games/SampleAnime` and, as pictures taken of that model, in `Games/Sample2D`: her pictures with OpenAI's image generation, her parts in 3D with [Tripo](https://www.tripo3d.ai), put together and rigged with scripts of our own.
- The run in `Engine/Runtime/HumanRun.cs`: curves taken from a movement generated with Tripo.

## Downloaded, not included

- [Godot Engine](https://godotengine.org) (MIT) is downloaded by `smart setup` from its official releases. **A game you export contains Godot and .NET**, so ship their license texts with it: see [Complying with licenses](https://docs.godotengine.org/en/stable/about/complying_with_licenses.html).
- NuGet packages (Godot's C# libraries, xUnit and others) are restored when a game or the engine is built, each under its own license.
