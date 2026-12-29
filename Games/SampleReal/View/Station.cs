using Godot;
using SampleReal.Core;
using SmartEngine.Core;
using SmartEngine.Runtime;

namespace SampleReal.View;

/// <summary>Platform, waiting room, track and road, with everything that was built around them.</summary>
internal static class Station
{
    public const float TrackZ = -1.7f;

    public static void Add(Node root, Surfaces surfaces, StationDef def)
    {
        Node3D Put(string model, float x, float y, float z, float turn = 0)
        {
            var node = surfaces.Apply(root.AddModel($"res://models/{model}.glb", new Vector3(x, y, z)));
            node.RotationDegrees = new Vector3(0, turn, 0);
            return node;
        }
        Solid Find(string kind) => def.Solids.First(s => s.Kind == kind);

        for (int i = 0; i < 8; i++) Put("platform", -28 + i * 8, 1, 0);
        for (int i = -14; i <= 14; i++) Put("track", i * 12, -0.1f, TrackZ);
        var floor = Find("floor");
        Put("station", (floor.Min.X + floor.Max.X) / 2, 1, 6.6f);
        // What polished wood, glass and the floor of the waiting room mirror.
        root.Add(new ReflectionProbe
        {
            Position = new Vector3((floor.Min.X + floor.Max.X) / 2, 2.35f, 6.6f), Size = new Vector3(6.3f, 2.8f, 4.3f), BoxProjection = true,
            AmbientMode = ReflectionProbe.AmbientModeEnum.Environment, EnableShadows = true, BlendDistance = 0.15f, UpdateMode = ReflectionProbe.UpdateModeEnum.Once,
        });
        foreach (var step in def.Solids.Where(s => s.Kind == "step"))
            root.Add(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = (step.Max - step.Min).ToGodot() },
                Position = ((step.Max + step.Min) / 2).ToGodot(),
                MaterialOverride = surfaces["concrete"],
            });
        var machine = Find("vending");
        Put("vending", (machine.Min.X + machine.Max.X) / 2, 1, 3.7f);
        Put("bench", 2.2f, 1, 3.62f);
        var sign = Put("name_sign", 9.8f, 1, 3.47f);
        AddNames(sign);
        Put("lamp_post", 17, 1, 3.7f);
        Put("lamp_post", -20, 1, 3.7f);
        for (float x = -30; x < -11.5f; x += 4) Put("fence", x, 1, 4.2f);
        for (float x = -2.4f; x < 31; x += 4) Put("fence", x, 1, 4.2f);
        for (int i = -11; i < 17; i++)
            if (i is not 4) Put("seawall", i * 10 + 5, 0, -9.3f);
        Put("seawall", 35.4f, 0, -9.3f);
        Put("crossing", 42, -0.1f, TrackZ);
        Put("crossing_sign", 44.6f, 0.1f, 1.4f);
        Put("crossing_sign", 39.6f, 0.1f, -4.6f, 180);
        for (int i = -6; i < 7; i++)
        {
            Put("pole", i * 30 + 12, Ground.Yard - 0.1f, 15.2f);
            Put("wires", i * 30 + 27, Ground.Yard - 0.1f, 15.2f);
        }
        Put("mailbox", -3.6f, Ground.Yard, 9.2f, 180);
        AddRoad(root, surfaces);

        var random = new Rng(5);
        var blocks = new List<Transform3D>();
        for (int i = 0; i < 90; i++)
        {
            float x = -96 + i * 1.25f + (float)random.NextDouble() * 0.6f;
            if (x > 17) break;
            for (int k = 0; k < 2; k++)
            {
                float z = -17.6f - k * 1.5f - (float)random.NextDouble() * 0.8f;
                blocks.Add(new Transform3D(Basis.FromEuler(new Vector3((float)random.NextDouble() * 6, (float)random.NextDouble() * 6, (float)random.NextDouble() * 6)), new Vector3(x, Ground.Instance.Height(x, z) + 0.55f, z)));
            }
        }
        root.AddMany("res://models/tetrapod.glb", surfaces, blocks.Where(b => b.Origin.X < -14).ToList(), new ScatterOptions { Chunk = 25 });
    }

    private static void AddRoad(Node root, Surfaces surfaces)
    {
        var asphalt = Surfaces.Create(new SurfaceLook("photo_asphalt") { Tint = new Color(1.28f, 1.3f, 1.32f), Patches = 0.45f, Endless = true });
        root.Add(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(700, 0.12f, 4.4f) }, Position = new Vector3(0, Ground.Yard + 0.01f, 12), MaterialOverride = asphalt });
        var line = Surfaces.Create(new SurfaceLook("concrete") { Tint = new Color(1.5f, 1.5f, 1.5f), Patches = 0.8f });
        foreach (float z in new[] { 10.05f, 13.95f })
            root.Add(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(700, 0.006f, 0.14f) }, Position = new Vector3(0, Ground.Yard + 0.071f, z), MaterialOverride = line, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }

    private static readonly Font Letters = new SystemFont { FontNames = ["Yu Gothic UI", "Meiryo", "Noto Sans CJK JP"], FontWeight = 700 };

    /// <summary>Letters painted on something, seen from -Z.</summary>
    private static void Write(Node3D on, string text, Vector3 at, float height, Color color, float turn = 180) => on.Add(new Label3D
    {
        Text = text, Font = Letters, FontSize = 160, PixelSize = height / 160, Modulate = color, OutlineSize = 0, Shaded = true, DoubleSided = false,
        Position = at, RotationDegrees = new Vector3(0, turn, 0), TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic, AlphaCut = Label3D.AlphaCutMode.Disabled,
    });

    private static void AddNames(Node3D sign)
    {
        var ink = new Color(0.09f, 0.1f, 0.12f);
        foreach (int side in new[] { -1, 1 })
        {
            float z = side * 0.031f, turn = side < 0 ? 180 : 0;
            Write(sign, "夏 波", new Vector3(0, 1.3f, z), 0.25f, ink, turn);
            Write(sign, "なつなみ", new Vector3(0, 1.075f, z), 0.075f, ink, turn);
            Write(sign, "Natsunami", new Vector3(0, 0.965f, z), 0.06f, ink, turn);
            Write(sign, "しおさき", new Vector3(side * -0.78f, 0.86f, z), 0.06f, Colors.White, turn);
            Write(sign, "ひかりはま", new Vector3(side * 0.76f, 0.86f, z), 0.06f, Colors.White, turn);
        }
    }

    public static void AddLettering(Node root)
    {
        var ink = new Color(0.13f, 0.09f, 0.06f);
        var wall = root.Add(new Node3D { Position = new Vector3(-7.8f, 1, 6.6f) });
        Write(wall, "夏 波 駅", new Vector3(0, 2.42f, -2.246f), 0.27f, ink);
        Write(wall, "列車時刻表", new Vector3(-2.1f, 1.95f, -2.281f), 0.09f, ink);
        Write(wall, "しおさき 方面\n\n 7　　12　48\n 8　　35\n10　　21\n12　　05\n15　　40\n17　　18　52\n19　　30", new Vector3(-2.1f, 1.36f, -2.281f), 0.058f, new Color(0.12f, 0.13f, 0.16f));
    }
}
