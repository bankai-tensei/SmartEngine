using Godot;

namespace SmartEngine.Runtime.Internal;

/// <summary>What is known about a character before it is shown.</summary>
/// <param name="Parts">New mesh and face for each skinned mesh of the model, by the name of its node.</param>
/// <param name="Hands">Shapes of the hands that differ from the usual ones, see <see cref="HandBones.AnglesOf"/>.</param>
/// <param name="Sheet">Pictures of eyes, brows and mouths, if there are any.</param>
internal sealed record ToonReady(IReadOnlyDictionary<string, (ArrayMesh Mesh, DrawnFace Face)> Parts, IReadOnlyDictionary<string, float[]>? Hands = null, FaceSheet? Sheet = null);

/// <summary>The parts of a character, found when its model was prepared (<see cref="ToonPreparation"/>): models/hero.toon.res next to
/// models/hero.fbx. Finding them takes more than a second, too long for the moment somebody enters the scene.</summary>
internal static class ToonFile
{
    private const string Nose = "nose", Unit = "unit", Left = "left", Right = "right", Iris = "iris";

    public static string PathOf(string model) => model.GetBaseName() + ".toon.res";

    public static void Save(string model, ToonReady ready)
    {
        var file = new Resource();
        foreach (var (name, (mesh, face)) in ready.Parts)
        {
            mesh.ResourceName = name;
            foreach (var (key, value) in new (string, Variant)[] { (Nose, face.Nose), (Unit, face.Unit), (Left, face.Left), (Right, face.Right), (Iris, face.Iris) }) mesh.SetMeta(key, value);
        }
        file.SetMeta("parts", new Godot.Collections.Array<ArrayMesh>(ready.Parts.Values.Select(p => p.Mesh)));
        if (ready.Hands is { Count: > 0 } hands)
        {
            var shapes = new Godot.Collections.Dictionary();
            foreach (var (shape, angles) in hands) shapes[shape] = angles;
            file.SetMeta("hands", shapes);
        }
        if (ready.Sheet is { } sheet) file.SetMeta("sheet", sheet.Save());
        var error = ResourceSaver.Save(file, PathOf(model));
        if (error != Error.Ok) throw new IOException($"Could not write {PathOf(model)}: {error}");
    }

    /// <summary>Null if the model was not prepared.</summary>
    public static ToonReady? Load(string model)
    {
        if (!ResourceLoader.Exists(PathOf(model))) return null;
        var file = ViewKit.Load<Resource>(PathOf(model));
        return new ToonReady(
            file.GetMeta("parts").AsGodotArray<ArrayMesh>().ToDictionary(m => m.ResourceName, m =>
                (m, new DrawnFace(m.GetMeta(Nose).AsVector3(), m.GetMeta(Unit).AsSingle(), m.GetMeta(Left).AsVector4(), m.GetMeta(Right).AsVector4(), m.GetMeta(Iris).AsColor()))),
            file.HasMeta("hands") ? file.GetMeta("hands").AsGodotDictionary().ToDictionary(p => p.Key.AsString(), p => p.Value.AsFloat32Array()) : null,
            file.HasMeta("sheet") ? FaceSheet.Load(file.GetMeta("sheet").AsGodotDictionary()) : null);
    }
}
