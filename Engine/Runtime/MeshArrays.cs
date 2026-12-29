using Godot;

namespace SmartEngine.Runtime.Internal;

/// <summary>Triangles made by code, in the form Godot wants them.</summary>
internal static class MeshArrays
{
    public static Godot.Collections.Array Create(Vector3[] points, Vector3[] normals, int[] index, Color[]? colors = null, Vector2[]? uvs = null)
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = points;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.Index] = index;
        if (colors != null) arrays[(int)Mesh.ArrayType.Color] = colors;
        if (uvs != null) arrays[(int)Mesh.ArrayType.TexUV] = uvs;
        return arrays;
    }

    public static ArrayMesh ToMesh(Godot.Collections.Array arrays)
    {
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
