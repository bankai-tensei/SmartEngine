using System.Collections;
using Godot;
using RuntimeCheck.Core;
using SmartEngine.Core;
using SmartEngine.Runtime;
using SmartEngine.Runtime.Internal;

namespace RuntimeCheck.View;

/// <summary>Water, the anime look and effects over the whole picture.</summary>
public partial class Checker
{
    /// <summary>The shader of the water is put together with that of the sky. SampleReal does it with a photographed sky,
    /// this with a computed one. A mistake shows as an error in the log, or as uniforms that are missing.</summary>
    private IEnumerator Sea()
    {
        var world = RuntimeCheckView.Root.Add(new Node3D());
        world.Add(new Camera3D { Position = new Vector3(0, 2, 0) }).MakeCurrent();
        var screen = GetViewport();
        var (mode, scale) = (screen.Scaling3DMode, screen.Scaling3DScale);
        var daylight = new Daylight(world);
        foreach (var sky in new[] { daylight, null })
        {
            var water = world.AddWater(Vector2.Zero, new WaterOptions { Sky = sky });
            var material = (ShaderMaterial)(water.MaterialOverride ?? water.GetActiveMaterial(0));
            var names = material.Shader.GetShaderUniformList().Select(u => u.AsGodotDictionary()["name"].AsString()).ToList();
            Check(names.Contains("waves"), "The water shader compiles.");
            Check(names.Contains("panorama") == (sky != null), $"The water mirrors the sky it was given: {string.Join(", ", names)}.");
            Check(sky == null || material.GetShaderParameter("panorama").AsGodotObject() is Texture2D, "The water has the picture of the sky.");
            yield return null;
        }
        world.QueueFree();
        (screen.Scaling3DMode, screen.Scaling3DScale) = (mode, scale); // Daylight set them for the game
        yield return null;
    }

    private IEnumerator Anime()
    {
        var world = GetTree().Root.Add(new Node3D());
        var picture = ImageTexture.CreateFromImage(Image.CreateEmpty(4, 4, false, Image.Format.Rgba8));
        foreach (var look in new[] { ToonLook.Cloth, ToonLook.Face, ToonLook.Metal, ToonLook.Hair with { Cutout = true } })
        {
            var part = world.Add(new MeshInstance3D { Mesh = new BoxMesh() });
            var material = Toon.Create(look, new StandardMaterial3D { AlbedoTexture = picture });
            part.MaterialOverride = material;
            int passes = 0;
            for (Material? m = material; m is ShaderMaterial pass; m = pass.NextPass, passes++)
                Check(pass.Shader.GetShaderUniformList().Count > 0, $"Pass {passes} of the anime look compiles.");
            Check(passes == 3, $"Body, line and light along the edge: {passes}.");
        }

        // Arms to the sides, looks towards +Z, the names of Mixamo; with a toe, which has no name of its own here.
        var model = world.Add(new Node3D());
        var skeleton = model.Add(new Skeleton3D());
        foreach (var (name, parent, at) in new (string, string?, Vector3)[]
        {
            ("Hips", null, new(0, 1, 0)), ("Spine", "Hips", new(0, 0.2f, 0)), ("Neck", "Spine", new(0, 0.3f, 0)), ("Head", "Neck", new(0, 0.1f, 0)),
            ("LeftArmHalf", "Spine", new(0.15f, 0.25f, 0)), ("LeftArm", "Spine", new(0.15f, 0.25f, 0)), ("LeftForeArm", "LeftArm", new(0.25f, 0, 0)), ("LeftHand", "LeftForeArm", new(0.25f, 0, 0)),
            ("RightArm", "Spine", new(-0.15f, 0.25f, 0)), ("RightForeArm", "RightArm", new(-0.25f, 0, 0)), ("RightHand", "RightForeArm", new(-0.25f, 0, 0)),
            ("LeftUpLeg", "Hips", new(0.1f, 0, 0)), ("LeftLeg", "LeftUpLeg", new(0, -0.45f, 0)), ("LeftFoot", "LeftLeg", new(0, -0.45f, 0)), ("LeftToe", "LeftFoot", new(0, -0.05f, 0.1f)),
            ("RightUpLeg", "Hips", new(-0.1f, 0, 0)), ("RightLeg", "RightUpLeg", new(0, -0.45f, 0)), ("RightFoot", "RightLeg", new(0, -0.45f, 0)), ("RightToe", "RightFoot", new(0, -0.05f, 0.1f)),
        })
        {
            int bone = skeleton.AddBone("mixamorig_" + name);
            if (parent != null) skeleton.SetBoneParent(bone, skeleton.FindBone("mixamorig_" + parent));
            skeleton.SetBoneRest(bone, new Transform3D(Basis.Identity, at));
        }
        skeleton.ResetBonePoses();
        var rig = new HumanRig(model, skeleton);
        Vector3 At(string bone) => model.Transform * skeleton.GetBoneGlobalPose(skeleton.FindBone("mixamorig_" + bone)).Origin; // -Z is the front
        Check(At("LeftToe").Z < At("LeftFoot").Z && At("LeftFoot").X < 0, "Turned to look towards -Z.");
        Check(rig.OtherLeg(skeleton.FindBone("mixamorig_LeftToe")) is { Side: -1 } toe && toe.Other == skeleton.FindBone("mixamorig_RightToe"), "Knows the same bone of the other leg.");

        var motion = new HumanMotion(rig);
        motion.Update(0, 0, true, 0, 0);
        Check(At("LeftHand").Y < 1.15f && At("RightHand").X > 0, $"The arms hang down: {At("LeftHand")}.");
        float ahead = 0, highest = 0, lowest = 9;
        var toes = new List<Vector3>();
        for (int i = 0; i < 120; i++)
        {
            motion.Update(1 / 60f, 4.5f, true, 0, 0);
            if (i < 60) continue; // up to speed
            ahead = MathF.Max(ahead, At("RightFoot").Z - At("LeftFoot").Z);
            float low = MathF.Min(At("LeftFoot").Y, At("RightFoot").Y);
            (lowest, highest) = (MathF.Min(lowest, low), MathF.Max(highest, low));
            toes.Add(At("LeftToe"));
        }
        Check(ahead > 0.6f, $"Runs with long steps: {ahead}.");
        Check(lowest > 0.085f && highest > 0.15f && highest < 0.36f, $"Comes down to the ground and flies in between: {lowest}..{highest}.");
        float ground = toes.Min(p => p.Y) + 0.012f;
        var slides = toes.Zip(toes.Skip(1)).Where(p => p.First.Y < ground && p.Second.Y < ground).Select(p => MathF.Abs((p.Second.Z - p.First.Z) * 60 - 4.5f)).Order().ToList();
        Check(slides.Count > 4 && slides[slides.Count / 2] < 0.5f, $"A foot on the ground does not slide: {string.Join(", ", slides)}.");
        motion.Update(1, 4.5f, false, -5, 0);
        Check(At("LeftHand").X < -0.4f, $"Falls with the arms spread: {At("LeftHand")}.");

        rig.Pose(new Dictionary<Joint, Vector3> { [Joint.LeftArm] = new(2, 0, 0) });
        float Turned(string bone) => skeleton.GetBonePoseRotation(skeleton.FindBone("mixamorig_" + bone)).AngleTo(Quaternion.Identity);
        Check(Turned("LeftArm") > 1 && MathF.Abs(Turned("LeftArmHalf") * 2 - Turned("LeftArm")) < 0.01f, $"The root of the arm turns half as far: {Turned("LeftArmHalf")} of {Turned("LeftArm")}.");
        rig.Pose(new Dictionary<Joint, Vector3>
        {
            [Joint.LeftLeg] = new(rig.Kneeling, 0, 0), [Joint.LeftKnee] = new(-rig.Kneeling, 0, 0), [Joint.RightKnee] = new(-1.62f, 0, 0), [Joint.RightFoot] = new(-0.55f, 0, 0),
        });
        Check(At("RightLeg").Y is > 0.05f and < 0.09f && At("LeftFoot").Y < 0.13f, $"Kneels with the knee on the ground: knee {At("RightLeg").Y}, other foot {At("LeftFoot").Y}.");
        world.QueueFree();
        yield return null;
    }

    /// <summary>A film look bleaches skin. As a drawing it arrives closer to the colour that was chosen.</summary>
    private IEnumerator Drawings()
    {
        var world = GetTree().Root.Add(new Node3D());
        var chosen = new Color(0.98f, 0.85f, 0.77f);
        ShaderMaterial Skin(ToonLook look) => Toon.Create(look with { Outline = 0, Rim = 0, Tint = chosen });
        var (plain, drawn) = (Skin(ToonLook.Skin), Skin(ToonCharacterOptions.Drawn.Skin));
        Check(Toon.Create(ToonCharacterOptions.Drawn.Hair).NextPass is { NextPass: null }, "A drawing has a line, but no light along the edge.");
        if (DisplayServer.GetName() == "headless")
        {
            world.QueueFree();
            yield break;
        }
        Runner.Paused = true;
        world.Add(new Camera3D()).MakeCurrent();
        var environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = Colors.Black, TonemapMode = Godot.Environment.ToneMapper.Agx, TonemapExposure = 1.6f,
            AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(0.8f, 0.9f, 1), AmbientLightEnergy = 0.8f,
        };
        world.Add(new WorldEnvironment { Environment = environment });
        world.Add(new DirectionalLight3D { LightEnergy = 2.7f, RotationDegrees = new Vector3(-40, 20, 0) });
        Toon.FitTo(environment);
        foreach (var (material, x) in new[] { (plain, -1f), (drawn, 1f) })
            world.Add(new MeshInstance3D { Mesh = new QuadMesh { Size = Vector2.One * 1.8f }, MaterialOverride = material, Position = new Vector3(x, 0, -3) });
        for (int i = 0; i < 3; i++) yield return null;
        var picture = Picture();
        float Off(float across)
        {
            var c = picture.GetPixel((int)(picture.GetWidth() / 2 + across * picture.GetHeight()), picture.GetHeight() / 2);
            GD.Print($"skin {(across < 0 ? "lit" : "drawn")}: {c}, chosen {chosen}");
            return new Vector3(c.R - chosen.R, c.G - chosen.G, c.B - chosen.B).Length();
        }
        float lit = Off(-0.2f), shown = Off(0.2f);
        Check(shown < 0.16f && shown < lit, $"Skin keeps its colour: off by {shown}, without it by {lit}.");
        world.QueueFree();
        Runner.Paused = false;
        yield return null;
    }

    /// <summary>What was built until the last frame, drawn now: the runner skips drawing most frames.</summary>
    private Image Picture()
    {
        RenderingServer.ForceDraw(swapBuffers: false);
        return GetViewport().GetTexture().GetImage();
    }

    /// <summary>A box close to the camera with the HUD over a part of it, and one far away.</summary>
    private IEnumerator Effects()
    {
        Runner.Paused = true; // the scenario's ticks must not run out
        var root = RuntimeCheckView.Root;
        var world = root.Add(new Node3D());
        world.Add(new Camera3D { Fov = 60 }).MakeCurrent();
        world.Add(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = Colors.Black } });
        var blue = new StandardMaterial3D { AlbedoColor = Colors.Blue, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        world.Add(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(3, 3, 1) }, MaterialOverride = blue, Position = new Vector3(-2, 0, -5) });
        world.Add(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(12, 12, 1) }, MaterialOverride = blue, Position = new Vector3(10, 0, -30) });
        var hud = root.AddHud().Add(new ColorRect { Color = Colors.Yellow, Size = new Vector2(40, 40), Position = new Vector2(180, 160) });
        yield return null;
        yield return null;
        if (DisplayServer.GetName() == "headless")
        {
            Runner.Paused = false;
            yield break; // no pictures: the run with a screenshot checks the rest
        }

        // The near box, the HUD on it, the far box.
        (Color Near, Color Hud, Color Far) Look()
        {
            var picture = Picture();
            return (picture.GetPixel(150, 180), picture.GetPixel(200, 180), picture.GetPixel(420, 180));
        }
        static bool Same(Color a, Color b) => Mathf.Abs(a.R - b.R) + Mathf.Abs(a.G - b.G) + Mathf.Abs(a.B - b.B) < 0.05f;
        void Expect(Color near, Color far, string what)
        {
            var seen = Look();
            Check(Same(seen.Near, near) && Same(seen.Far, far) && Same(seen.Hud, Colors.Yellow), $"{what} Seen: near {seen.Near}, HUD {seen.Hud}, far {seen.Far}.");
        }
        Expect(Colors.Blue, Colors.Blue, "Without effects.");

        var near = new ScreenEffect(root, "res://shaders/near.gdshader");
        yield return null;
        Expect(Colors.Red, Colors.Blue, "A spatial effect reads depth and normals, below the HUD.");
        near.Set("reach", 100);
        Expect(Colors.Red, Colors.Red, "A uniform is set.");
        near.Set("reach", 10);

        var invert = new ScreenEffect(root, "res://shaders/invert.gdshader");
        yield return null;
        Expect(Colors.Cyan, Colors.Yellow, "A canvas_item effect changes the finished picture, below the HUD.");
        var again = new ScreenEffect(root, "res://shaders/invert.gdshader");
        yield return null;
        Expect(Colors.Red, Colors.Blue, "A second one works on the result of the first.");
        again.Remove();
        near.Strength = 0;
        yield return null;
        Expect(Colors.Yellow, Colors.Yellow, "Strength 0 shows nothing.");
        try
        {
            invert.Set("colour", Colors.Red);
            Check(false, "A wrong name is an error.");
        }
        catch (ArgumentException ex)
        {
            Check(ex.Message.Contains("strength"), $"The error lists the names: {ex.Message}");
        }

        // The menu is above it.
        hud.Visible = false;
        RuntimeCheckView.Look = screen =>
        {
            var list = (VBoxContainer)Bare(screen);
            list.AddChild(new ColorRect { Color = Colors.Yellow, CustomMinimumSize = new Vector2(400, 200) });
            return list;
        };
        yield return null;
        Runner.ShowPauseMenu();
        yield return 700; // it fades in
        var menu = Picture();
        Check(Same(menu.GetPixel(200, 200), Colors.Yellow), $"The menu keeps its colours: {menu.GetPixel(200, 200)}.");
        RuntimeCheckView.Look = null;
        One(MenuItemKind.Resume).Control!.GrabFocus();
        Press(Key.Enter);
        yield return null;
        hud.Visible = true;

        // Fading follows the game's time.
        Runner.Paused = true;
        invert.FadeTo(0, 0.05);
        yield return 60;
        Check(invert.Strength == 1, "Nothing fades while paused.");
        Runner.Paused = false;
        for (int i = 0; i < 6; i++) yield return null;
        Runner.Paused = true;
        Check(invert.Strength == 0, $"Faded out: {invert.Strength}.");
        yield return null;
        Expect(Colors.Blue, Colors.Blue, "Faded out.");
        near.Strength = 1;
        near.Remove(0.05);
        Runner.Paused = false;
        for (int i = 0; i < 6; i++) yield return null;
        Check(!near.Alive, "Removed after fading out.");

        // A new game does not inherit the effects of the old one.
        invert.Strength = 1;
        Runner.NewGame("default");
        yield return null;
        Check(!invert.Alive && RuntimeCheckView.Root.FindChildren("ScreenEffect*", owned: false).Count == 0, "Gone with the old view.");
        invert.Set("strength", 1); // allowed after the end
        invert.FadeTo(0, 1);
        invert.Remove(1);
    }
}
