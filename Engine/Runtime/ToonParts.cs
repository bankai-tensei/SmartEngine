using Godot;

namespace SmartEngine.Runtime.Internal;

internal enum ToonPart { Face, Skin, Hair, Cloth }

/// <summary>What the shader has to know about the face. Eyes: centre and half size of the iris in uv2.</summary>
internal sealed record DrawnFace(Vector3 Nose, float Unit, Vector4 Left, Vector4 Right, Color Iris)
{
    public static readonly DrawnFace None = new(Vector3.Zero, 0, Vector4.Zero, Vector4.Zero, Colors.White);
}

/// <summary>Triangles of a new mesh, while they are collected.</summary>
internal sealed class ToonPiece
{
    public readonly List<Vector3> Points = [], Normals = [];
    public readonly List<Vector2> Uvs = [], Second = [];
    public readonly List<Color> Colors = [];
    public readonly List<int> Bones = [], Index = [];
    public readonly List<float> Weights = [];
}

/// <summary>Cuts the mesh of a character into face, skin, hair and cloth. See <see cref="ToonSurface"/> for how they are found.</summary>
internal static class ToonParts
{
    public static readonly ToonPart[] All = Enum.GetValues<ToonPart>();

    /// <summary>The surfaces of the new mesh have the names of <see cref="ToonPart"/>. It has uv2 for the drawn face, and
    /// colours that mend the picture.</summary>
    /// <param name="front">Gets the picture of the face, seen from the front (<see cref="FaceSheet.Front"/>).</param>
    public static (ArrayMesh Mesh, DrawnFace Face) Split(MeshInstance3D part, HumanRig rig, ToonCharacterOptions options, Image? front = null)
    {
        var surfaces = Enumerable.Range(0, part.Mesh.GetSurfaceCount()).Select(s => ToonSurface.Read(part, s, rig, options)).OfType<ToonSurface>().ToList();
        if (front != null) foreach (var surface in surfaces) surface.DrawFront(front);
        bool eight = surfaces.Any(s => s.EightBones);
        var result = new ImporterMesh();
        foreach (var kind in All)
        {
            var piece = new ToonPiece();
            foreach (var surface in surfaces) surface.CopyTo(piece, kind);
            if (piece.Index.Count == 0) continue;
            var arrays = MeshArrays.Create([.. piece.Points], [.. piece.Normals], [.. piece.Index], [.. piece.Colors], [.. piece.Uvs]);
            arrays[(int)Mesh.ArrayType.TexUV2] = piece.Second.ToArray();
            arrays[(int)Mesh.ArrayType.Bones] = piece.Bones.ToArray();
            arrays[(int)Mesh.ArrayType.Weights] = piece.Weights.ToArray();
            result.AddSurface(Mesh.PrimitiveType.Triangles, arrays, name: kind.ToString(), flags: eight ? (ulong)Mesh.ArrayFormat.FlagUse8BoneWeights : 0);
        }
        result.GenerateLods(60, -1, []);
        return (result.GetMesh(), surfaces.Select(s => s.Face).LastOrDefault(f => f != null) ?? DrawnFace.None);
    }
}
