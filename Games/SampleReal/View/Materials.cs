using Godot;
using SmartEngine.Runtime;

namespace SampleReal.View;

/// <summary>What the materials named in models/*.mjs look like.</summary>
internal static class Materials
{
    public static Surfaces Create()
    {
        static StandardMaterial3D Smooth(float roughness, float metallic = 0) => new() { VertexColorUseAsAlbedo = true, Roughness = roughness, Metallic = metallic };
        var oldWood = new Color(0.8f, 0.74f, 0.68f);
        var oldWhite = new Color(1.55f, 1.62f, 1.68f);
        return new Surfaces()
            .Add("concrete", new SurfaceLook("photo_slab") { Tint = new Color(1.34f, 1.38f, 1.44f), Patches = 0.3f, Endless = true })
            .Add("plaster", new SurfaceLook("photo_plaster") { Tint = new Color(1.15f, 1.175f, 1.11f), Patches = 0.25f })
            .Add("paint", new SurfaceLook("coat") { Patches = 0.25f, Relief = 0.35f })
            .Add("bodywork", new SurfaceLook("coat") { Moving = true, Patches = 0.2f, Roughness = 0.75f, Relief = 0.5f })
            .Add("rust", new SurfaceLook("rust") { Metres = 0.7f, Moving = true, Tint = new Color(1.3f, 1.3f, 1.3f) })
            .Add("steel", Smooth(0.24f, 0.95f))
            .Add("floor", new SurfaceLook("photo_concrete") { Tint = new Color(1.79f, 1.785f, 1.63f), Roughness = 0.72f, Patches = 0.3f })
            .Add("board_x", new SurfaceLook("photo_oak") { Grain = Grain.X, Patches = 0.35f })
            .Add("board_y", new SurfaceLook("photo_oak") { Grain = Grain.Y, Patches = 0.35f })
            .Add("board_z", new SurfaceLook("photo_oak") { Grain = Grain.Z, Patches = 0.35f })
            .Add("seat_z", new SurfaceLook("photo_oak") { Grain = Grain.Z, Tint = new Color(0.98f, 0.86f, 0.74f), Roughness = 0.6f, Patches = 0.35f })
            .Add("roof", new SurfaceLook("concrete") { Metres = 1.1f, Roughness = 0.62f, Tint = new Color(1.1f, 1.12f, 1.16f), Relief = 0.6f })
            .Add("wood_x", new SurfaceLook("photo_oak") { Grain = Grain.X, Patches = 0.4f, Tint = oldWood, Relief = 1.3f })
            .Add("wood_y", new SurfaceLook("photo_oak") { Grain = Grain.Y, Patches = 0.4f, Tint = oldWood, Relief = 1.3f })
            .Add("wood_z", new SurfaceLook("photo_oak") { Grain = Grain.Z, Patches = 0.4f, Tint = oldWood, Relief = 1.3f })
            .Add("whitewood", new SurfaceLook("wood") { Grain = Grain.Y, Tint = oldWhite, Patches = 0.4f })
            .Add("whitewood_x", new SurfaceLook("wood") { Grain = Grain.X, Tint = oldWhite, Patches = 0.4f })
            .Add("bark", new SurfaceLook("bark") { Tint = new Color(0.86f, 0.82f, 0.78f), Patches = 0.3f })
            .Add("branch", Smooth(0.95f))
            .Add("stone", new SurfaceLook("photo_slab") { Metres = 1.2f, Relief = 1.5f, Tint = new Color(1.4f, 1.42f, 1.48f), Patches = 0.4f })
            .Add("pebble", Smooth(0.92f))
            .Add("plastic", Smooth(0.42f))
            .Add("cloth", Smooth(0.98f))
            .Add("can", Smooth(0.28f, 0.15f))
            .Add("lamp", new StandardMaterial3D { VertexColorUseAsAlbedo = true, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded })
            .Add("glass", new StandardMaterial3D
            {
                AlbedoColor = new Color(0.55f, 0.68f, 0.68f, 0.16f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                Roughness = 0.04f, MetallicSpecular = 0.7f, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            })
            .Add("leaf", new FoliageLook("leaves") { Tint = new Color(1.0f, 0.99f, 0.86f), Sway = 0.012f, Flutter = 0.02f, Glow = 0.3f, Variety = 0.3f })
            .Add("needle", new FoliageLook("needles") { Tint = new Color(0.84f, 0.88f, 0.84f), Glow = 0.18f, Sway = 0.01f, Flutter = 0.012f, Variety = 0.12f })
            .Add("grass", new FoliageLook(null) { Tint = new Color(0.86f, 0.92f, 0.78f), Sway = 0.16f, Flutter = 0.004f, Glow = 0.28f, Variety = 0.3f })
            .Add("petal", new FoliageLook(null) { Sway = 0.035f, Flutter = 0.004f, Glow = 0.2f, Variety = 0.08f });
    }
}
