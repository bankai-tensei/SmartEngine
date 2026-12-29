using Godot;
using SmartEngine.Runtime.Internal;

namespace SmartEngine.Runtime;

/// <summary>How a rigged model from elsewhere is turned into an anime character.</summary>
public sealed record ToonCharacterOptions
{
    public ToonLook Face { get; init; } = ToonLook.Face;
    public ToonLook Skin { get; init; } = ToonLook.Skin;
    public ToonLook Hair { get; init; } = ToonLook.Hair;
    public ToonLook Cloth { get; init; } = ToonLook.Cloth;

    /// <summary>Tip of the nose and of the chin in the model, in metres and in the pose without animation. Null: found by
    /// itself. Only needed when the shade on the face sits wrong. A model with a file models/&lt;name&gt;.toon.json has these, and
    /// <see cref="RoundHair"/>, in there.</summary>
    public Vector3? Nose { get; init; }
    public Vector3? Chin { get; init; }

    /// <summary>0..1: how much the shading ignores the relief of single locks and sees the hair as one round shape.</summary>
    public float RoundHair { get; init; } = 0.45f;

    /// <summary>0..1: how much of the iris is drawn anew, sharp and in the colour it has in the picture. Only for models whose
    /// eyes are blurred beyond use; 0 shows the eyes of the picture.</summary>
    public float Eyes { get; init; }

    /// <summary>For models whose picture is a finished drawing with light and shade in it, as AI model makers paint them: shown like the
    /// drawing, also among realistic surroundings. See <see cref="ToonLook.Drawn"/>.</summary>
    public static ToonCharacterOptions Drawn { get; } = new()
    {
        Face = Drawing(ToonLook.Face, Colors.White), Skin = Drawing(ToonLook.Skin, new Color(0.97f, 0.88f, 0.88f)),
        Hair = Drawing(ToonLook.Hair, new Color(0.88f, 0.86f, 0.95f)), Cloth = Drawing(ToonLook.Cloth, new Color(0.86f, 0.84f, 0.94f)),
    };

    private static ToonLook Drawing(ToonLook look, Color shade) => look with { Drawn = true, Shade = shade };

    /// <summary>Shows the parts that were found in plain colours: face red, skin yellow, hair green, cloth blue.</summary>
    public bool ShowParts { get; init; }
}

/// <summary>
/// Gives a rigged model (.fbx or .glb in assets/models, for example from an AI model maker) the look of an anime game, even
/// if face, hair and clothes are one mesh with one picture. Finds the parts by their colour and place, calms the normals, so
/// that light and shade meet in clean lines, and lets the shade of the face follow the bone of the head.
/// <para>Finding the parts takes a second or more. With a file models/&lt;name&gt;.toon.json next to the model, even an empty one
/// ({}), smart does it beforehand. Without, the game stands still for that time when the character first appears.</para>
/// </summary>
public sealed class ToonCharacter
{
    private static readonly Dictionary<string, ToonReady> Made = [];
    private static ImageTexture? _shade;

    private ToonCharacter(Node3D model, Skeleton3D skeleton)
    {
        (Model, Skeleton) = (model, skeleton);
        Rig = new HumanRig(model, skeleton);
        Sway = new HumanSway(Rig);
    }

    /// <summary>Stands at the origin and looks towards -Z.</summary>
    public Node3D Model { get; }

    public Skeleton3D Skeleton { get; }

    public HumanRig Rig { get; }

    /// <summary>Hair and cloth that swing, if the model has bones for them. <see cref="Update"/> moves it.</summary>
    public HumanSway Sway { get; }

    /// <summary>Moods, blinking and speaking. Null if nobody has drawn pictures for it (faces/&lt;name&gt;/).</summary>
    public HumanFace? Face { get; private set; }

    /// <summary>Call every frame, after the pose was set (<see cref="HumanMotion.Update"/>).</summary>
    public void Update(float seconds)
    {
        Sway.Update(seconds);
        Face?.Update(seconds);
    }

    public static ToonCharacter Add(Node parent, string path, ToonCharacterOptions? options = null)
    {
        var o = options ?? new ToonCharacterOptions();
        var character = Read(parent, path);
        var ready = Ready(character, path, o);
        character.Rig.OwnHands = ready.Hands;
        foreach (var part in character.Skinned) character.Dress(part, ready.Parts[part.Name], o, ready.Sheet);
        return character;
    }

    /// <summary>Reads a model in the background, some seconds before <see cref="Add"/>, so that nothing stops when the character enters.</summary>
    public static void Preload(string path)
    {
        foreach (var file in new[] { path, ToonFile.PathOf(path) })
            if (ResourceLoader.Exists(file)) ResourceLoader.LoadThreadedRequest(file);
    }

    /// <summary>The slow part of <see cref="Add"/>, by the names of the meshes.</summary>
    /// <param name="front">Gets the picture of the face, seen from the front.</param>
    internal static Dictionary<string, (ArrayMesh Mesh, DrawnFace Face)> FindParts(Node parent, string path, ToonCharacterOptions options, Image front)
    {
        var character = Read(parent, path);
        var parts = character.Skinned.ToDictionary(p => p.Name.ToString(), p => ToonParts.Split(p, character.Rig, options, front));
        character.Model.QueueFree();
        return parts.Count > 0 ? parts : throw new InvalidDataException("no mesh of this model follows its bones.");
    }

    private static ToonReady Ready(ToonCharacter character, string path, ToonCharacterOptions o)
    {
        var plain = new ToonCharacterOptions();
        var key = $"{path}|{o.Nose}|{o.Chin}|{o.RoundHair}";
        if (Made.TryGetValue(key, out var made) && made.Parts.Values.All(m => GodotObject.IsInstanceValid(m.Mesh))) return made;
        if (ToonFile.Load(path) is { } ready)
        {
            if ((o.Nose, o.Chin, o.RoundHair) != (plain.Nose, plain.Chin, plain.RoundHair))
                throw new InvalidOperationException($"The parts of {path} were found beforehand: nose, chin and roundHair belong in {path.GetBaseName()}.toon.json.");
            return Made[key] = ready;
        }
        var watch = System.Diagnostics.Stopwatch.StartNew();
        made = new ToonReady(character.Skinned.ToDictionary(p => p.Name.ToString(), p => ToonParts.Split(p, character.Rig, o)));
        GD.Print($"[toon] {path}: finding its parts held up the game for {watch.ElapsedMilliseconds} ms. With a file {path.GetFile().GetBaseName()}.toon.json next to it ({{}} is enough) smart does it beforehand.");
        return Made[key] = made;
    }

    private static ToonCharacter Read(Node parent, string path)
    {
        var model = parent.AddModel(path);
        var skeleton = model.FindChildren("*", nameof(Skeleton3D), owned: false).OfType<Skeleton3D>().FirstOrDefault()
            ?? throw new InvalidDataException($"{path} has no bones: use Surfaces with a ToonLook instead.");
        // The one pose in the file is no animation, and it would fight with those of the game.
        foreach (var player in model.FindChildren("*", nameof(AnimationPlayer), owned: false).OfType<AnimationPlayer>())
            if (player.GetAnimationList().All(name => player.GetAnimation(name).Length < 0.05)) player.Active = false;
        skeleton.ResetBonePoses();
        return new ToonCharacter(model, skeleton);
    }

    private IEnumerable<MeshInstance3D> Skinned => Model.FindChildren("*", nameof(MeshInstance3D), owned: false).OfType<MeshInstance3D>().Where(m => m.Skin != null);

    private void Dress(MeshInstance3D part, (ArrayMesh, DrawnFace) made, ToonCharacterOptions o, FaceSheet? sheet)
    {
        var picture = Enumerable.Range(0, part.Mesh.GetSurfaceCount()).Select(part.Mesh.SurfaceGetMaterial).FirstOrDefault();
        var (mesh, drawn) = made;
        part.Mesh = mesh;
        part.GIMode = GeometryInstance3D.GIModeEnum.Disabled;
        for (int i = 0; i < mesh.GetSurfaceCount(); i++)
        {
            var kind = Enum.Parse<ToonPart>(mesh.SurfaceGetName(i));
            var (look, plain) = kind switch
            {
                ToonPart.Face => (o.Face with { IsFace = true }, Colors.Red),
                ToonPart.Skin => (o.Skin, Colors.Yellow),
                ToonPart.Hair => (o.Hair, Colors.Green),
                _ => (o.Cloth, Colors.Blue),
            };
            if (o.ShowParts)
            {
                part.SetSurfaceOverrideMaterial(i, new StandardMaterial3D { AlbedoColor = plain });
                continue;
            }
            var material = Toon.Create(look, picture);
            part.SetSurfaceOverrideMaterial(i, material);
            var passes = new List<ShaderMaterial>();
            for (Material? m = material; m is ShaderMaterial pass; m = pass.NextPass) passes.Add(pass);
            foreach (var pass in passes) pass.SetShaderParameter("mended", true);
            if (kind != ToonPart.Face) continue;
            Rig.Face = drawn.Nose + new Vector3(0, 0.23f * drawn.Unit, 0.03f);
            if (sheet != null)
            {
                passes[^1].NextPass = Toon.Fresh(look with { IsFace = true }, picture);
                passes.Add((ShaderMaterial)passes[^1].NextPass);
                passes[^1].SetShaderParameter("mended", true);
                Face = new HumanFace(passes, sheet, Model.Name);
            }
            DrawFace(passes, drawn, look, o);
        }
    }

    /// <summary>Tells the materials of the face where eyes and nose are, and turns their shade along with the head.</summary>
    private void DrawFace(List<ShaderMaterial> passes, DrawnFace drawn, ToonLook look, ToonCharacterOptions o)
    {
        foreach (var pass in passes)
        {
            pass.SetShaderParameter("follows_bone", true);
            pass.SetShaderParameter("eyes", drawn.Left.Z > 0 && drawn.Right.Z > 0 ? o.Eyes : 0);
            pass.SetShaderParameter("eye_left", drawn.Left);
            pass.SetShaderParameter("eye_right", drawn.Right);
            pass.SetShaderParameter("iris", drawn.Iris);
            pass.SetShaderParameter("nose_size", drawn.Unit * 0.5f);
            if (look.FaceShade != null) continue;
            pass.SetShaderParameter("face_map", _shade ??= ImageTexture.CreateFromImage(ShadeOfFace()));
            pass.SetShaderParameter("has_face_map", true);
        }
        void Follow()
        {
            var move = Rig.HeadMove; // of the head away from the pose without animation, in the space of the skeleton
            var turn = move.Basis.Orthonormalized();
            var nose = move * (Rig.FromSkeleton.AffineInverse() * drawn.Nose);
            foreach (var pass in passes)
            {
                pass.SetShaderParameter("bone_side", turn * Rig.Side);
                pass.SetShaderParameter("bone_front", turn * Rig.Front);
                pass.SetShaderParameter("nose", nose);
            }
        }
        Follow();
        Skeleton.SkeletonUpdated += Follow;
    }

    /// <summary>The way the shade wanders over a drawn face, for light that goes round on the side of u = 1. See <see cref="ToonLook.FaceShade"/>.</summary>
    private static Image ShadeOfFace()
    {
        const int size = 256;
        var bytes = new byte[size * size];
        for (int v = 0; v < size; v++)
            for (int u = 0; u < size; u++)
            {
                // Nose (0, 0), chin (0, -1).
                float x = ((u + 0.5f) / size - 0.5f) / 0.34f, y = (0.5f - (v + 0.5f) / size) / 0.25f;
                float Bell(float cx, float cy, float wx, float wy) => MathF.Exp(-(x - cx) * (x - cx) / wx / wx - (y - cy) * (y - cy) / wy / wy);
                float half = Mathf.Lerp(0.50f, 1.25f, Mathf.SmoothStep(-1.2f, 0.3f, y)); // the face is narrow at the chin
                float until = 0.5f + 0.40f * Mathf.Clamp(x / half, -1.15f, 1.15f);
                // Behind the nose: a small triangle that appears at once, as if drawn with one stroke.
                float down = Mathf.Clamp((0.26f - y) / 0.30f, 0, 1);
                float inside = MathF.Min(MathF.Min(-0.02f - x, x + 0.03f + 0.12f * down), y + 0.04f + 0.25f * MathF.Max(0, -0.03f - x));
                until -= 0.17f * Mathf.SmoothStep(-0.008f, 0.012f, inside);
                until += 0.17f * Bell(-0.52f, -0.13f, 0.24f, 0.18f); // the patch of light on the far cheek
                until -= 0.07f * Bell(-0.06f, -0.68f, 0.25f, 0.08f); // below the lip
                bytes[v * size + u] = (byte)(255 * Mathf.Clamp(until, 0.01f, 0.99f));
            }
        return Image.CreateFromData(size, size, false, Image.Format.R8, bytes);
    }
}
