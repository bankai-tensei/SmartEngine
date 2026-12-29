using Godot;

namespace SmartEngine.Runtime.Internal;

/// <summary>One surface of a character's mesh, while <see cref="ToonParts"/> cuts it up: finds out what each triangle belongs
/// to, where the face is, and mends what automatic models get wrong.</summary>
internal sealed class ToonSurface
{
    private static readonly int Parts = ToonParts.All.Length;

    private readonly HumanRig _rig;
    private readonly Vector3[] _points, _normals;
    private readonly Vector2[] _uvs, _second;
    private readonly int[] _bones, _index;
    private readonly float[] _weights;
    private readonly int _per; // bones per corner

    // Measured in the space of the character: looks towards -Z, stands on y = 0.
    private readonly Vector3[] _place;
    private readonly float[] _inHead;
    private readonly Vector3 _nose, _chin;
    private readonly float _unit; // from the chin to the nose

    private readonly int[] _weld; // number of the place of each corner
    private readonly int _welds;
    private readonly Picture _picture;
    private readonly Vector3[] _colors; // of each triangle
    private readonly Color[] _mended;
    private readonly ToonPart[] _kind; // of each triangle

    private ToonSurface(MeshInstance3D part, int surface, Godot.Collections.Array arrays, HumanRig rig, ToonCharacterOptions o)
    {
        _rig = rig;
        _points = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        _uvs = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
        _bones = arrays[(int)Mesh.ArrayType.Bones].AsInt32Array();
        _weights = arrays[(int)Mesh.ArrayType.Weights].AsFloat32Array();
        _index = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
        _per = _bones.Length / _points.Length;

        // The mesh can lie in other axes than the bones; the bind pose knows how.
        var toBody = rig.FromSkeleton * rig.Skeleton.GetBoneGlobalRest(BoneOf(part.Skin, 0)) * part.Skin.GetBindPose(0);
        _place = _points.Select(p => toBody * p).ToArray();
        var ofHead = Enumerable.Range(0, part.Skin.GetBindCount()).Select(b => rig.IsHead(BoneOf(part.Skin, b))).ToArray();
        _inHead = new float[_points.Length];
        for (int i = 0; i < _bones.Length; i++) if (ofHead[_bones[i]]) _inHead[i / _per] += _weights[i];

        PartLegs(part.Skin);
        _weld = Weld(_points, out _welds);
        _picture = Picture.Of(part.Mesh.SurfaceGetMaterial(surface));
        _colors = _index.Chunk(3).Select(t => _picture.At((_uvs[t[0]] + _uvs[t[1]] + _uvs[t[2]]) / 3)).ToArray();
        _mended = Mend();
        (_nose, _chin) = FindFace(o);
        _unit = _nose.Y - _chin.Y;
        if (Enum.TryParse<ToonPart>(part.Mesh.SurfaceGetMaterial(surface)?.ResourceName, ignoreCase: true, out var named))
        {
            _kind = new ToonPart[_index.Length / 3]; // whoever made the model knows it
            Array.Fill(_kind, named);
        }
        else
        {
            _kind = Classify();
            Settle();
            Fill();
        }
        _normals = Calm(arrays[(int)Mesh.ArrayType.Normal].AsVector3Array(), toBody.Basis, o.RoundHair);
        // Place in the face: nose = (0.5, 0.5), chin = (0.5, 0.75), the cheeks reach to about 0.1 and 0.9.
        _second = _place.Select(p => new Vector2(0.5f + (p.X - _nose.X) / _unit * 0.34f, 0.5f - (p.Y - _nose.Y) / _unit * 0.25f)).ToArray();
        if (_kind.Contains(ToonPart.Face)) Face = FindEyes();
    }

    /// <summary>Null if the surface lacks what it takes: a picture and bones.</summary>
    public static ToonSurface? Read(MeshInstance3D part, int surface, HumanRig rig, ToonCharacterOptions options)
    {
        var arrays = part.Mesh.SurfaceGetArrays(surface);
        var needed = new[] { Mesh.ArrayType.Vertex, Mesh.ArrayType.TexUV, Mesh.ArrayType.Index, Mesh.ArrayType.Bones };
        return needed.Any(a => arrays[(int)a].Obj is not Array { Length: > 0 }) ? null : new ToonSurface(part, surface, arrays, rig, options);
    }

    /// <summary>Eight instead of four bones move a corner.</summary>
    public bool EightBones => _per == 8;

    /// <summary>Null if there is no face on this surface.</summary>
    public DrawnFace? Face { get; }

    /// <summary>Adds the triangles of one part to a piece of the new mesh.</summary>
    public void CopyTo(ToonPiece piece, ToonPart part)
    {
        var map = new int[_points.Length];
        Array.Fill(map, -1);
        for (int t = 0; t < _kind.Length; t++)
        {
            if (_kind[t] != part || IsBridge(t)) continue;
            foreach (int i in _index.AsSpan(t * 3, 3))
            {
                if (map[i] < 0)
                {
                    map[i] = piece.Points.Count;
                    piece.Points.Add(_points[i]);
                    piece.Normals.Add(_normals[i]);
                    piece.Uvs.Add(_uvs[i]);
                    piece.Second.Add(_second[i]);
                    piece.Colors.Add(_mended[i]);
                    piece.Bones.AddRange(_bones.AsSpan(i * _per, _per));
                    piece.Weights.AddRange(_weights.AsSpan(i * _per, _per));
                }
                piece.Index.Add(map[i]);
            }
        }
    }

    /// <summary>Draws the face without the hair in front of it, as it lies in uv2.</summary>
    public void DrawFront(Image front)
    {
        int wide = front.GetWidth(), high = front.GetHeight();
        var near = new float[wide * high];
        Array.Fill(near, float.PositiveInfinity);
        for (int t = 0; t < _kind.Length; t++)
        {
            if (_kind[t] != ToonPart.Face) continue;
            var (i, j, k) = (_index[t * 3], _index[t * 3 + 1], _index[t * 3 + 2]);
            Vector2 a = FaceSheet.ToPixels(_second[i]), b = FaceSheet.ToPixels(_second[j]), c = FaceSheet.ToPixels(_second[k]);
            float area = (b - a).Cross(c - a);
            if (Mathf.IsZeroApprox(area)) continue;
            int x0 = Math.Max(0, (int)MathF.Min(a.X, MathF.Min(b.X, c.X))), x1 = Math.Min(wide - 1, (int)MathF.Max(a.X, MathF.Max(b.X, c.X)) + 1);
            int y0 = Math.Max(0, (int)MathF.Min(a.Y, MathF.Min(b.Y, c.Y))), y1 = Math.Min(high - 1, (int)MathF.Max(a.Y, MathF.Max(b.Y, c.Y)) + 1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float v = (p - a).Cross(c - a) / area, w = (b - a).Cross(p - a) / area, u = 1 - v - w;
                    if (u < -0.001f || v < -0.001f || w < -0.001f) continue;
                    float z = _place[i].Z * u + _place[j].Z * v + _place[k].Z * w; // -Z is the front
                    if (z >= near[y * wide + x]) continue;
                    near[y * wide + x] = z;
                    var color = _picture.At(_uvs[i] * u + _uvs[j] * v + _uvs[k] * w);
                    front.SetPixel(x, y, new Color(color.X, color.Y, color.Z));
                }
        }
    }

    /// <summary>Where shoes or legs of the model have grown together, the skin between them goes.</summary>
    private bool IsBridge(int triangle)
    {
        var (a, b, c) = (_place[_index[triangle * 3]], _place[_index[triangle * 3 + 1]], _place[_index[triangle * 3 + 2]]);
        float middle = _rig.Middle;
        return MathF.Max(a.Y, MathF.Max(b.Y, c.Y)) < _rig.HipHeight - 0.45f * _rig.LegLength && (a.X < middle != b.X < middle || a.X < middle != c.X < middle);
    }

    /// <summary>Automatic rigs tie shoes and knees that nearly touch to the bones of both legs, and then the shoes stretch
    /// with every step. Below the hem each side keeps only its own leg.</summary>
    private void PartLegs(Skin skin)
    {
        int binds = skin.GetBindCount();
        var bindOf = Enumerable.Range(0, binds).ToDictionary(b => BoneOf(skin, b));
        var other = new (int Bind, int Side)[binds];
        for (int b = 0; b < binds; b++)
            if (_rig.OtherLeg(BoneOf(skin, b)) is { } leg && bindOf.TryGetValue(leg.Other, out int bind)) other[b] = (bind, leg.Side);
        float middle = _rig.Middle, from = _rig.HipHeight - 0.25f * _rig.LegLength, to = _rig.HipHeight - 0.45f * _rig.LegLength;
        for (int i = 0; i < _place.Length; i++)
        {
            float share = Mathf.Clamp((from - _place[i].Y) / (from - to), 0, 1);
            int side = _place[i].X < middle ? -1 : 1;
            if (share == 0) continue;
            for (int n = i * _per; n < (i + 1) * _per; n++)
            {
                var leg = other[_bones[n]];
                if (_weights[n] == 0 || leg.Side == 0 || leg.Side == side) continue;
                float moved = _weights[n] * share;
                int target = -1, free = -1;
                for (int m = i * _per; m < (i + 1) * _per; m++)
                {
                    if (_weights[m] > 0 && _bones[m] == leg.Bind) target = m;
                    else if (_weights[m] == 0) free = m;
                }
                if (target >= 0) _weights[target] += moved;
                else if (free >= 0) (_bones[free], _weights[free]) = (leg.Bind, moved);
                else
                {
                    _bones[n] = leg.Bind;
                    continue;
                }
                _weights[n] -= moved;
            }
        }
    }

    private int BoneOf(Skin skin, int bind)
    {
        int bone = skin.GetBindBone(bind);
        return bone >= 0 ? bone : _rig.Skeleton.FindBone(skin.GetBindName(bind));
    }

    /// <summary>Gives each corner the number of its place: corners that differ only in uv share it.</summary>
    private static int[] Weld(Vector3[] points, out int count)
    {
        var ids = new Dictionary<(int, int, int), int>(points.Length);
        var weld = new int[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            var p = points[i] * 20000;
            var key = ((int)MathF.Round(p.X), (int)MathF.Round(p.Y), (int)MathF.Round(p.Z));
            if (!ids.TryGetValue(key, out int id)) ids[key] = id = ids.Count;
            weld[i] = id;
        }
        count = ids.Count;
        return weld;
    }

    /// <summary>Automatic pictures have thousands of scraps that cover only a few triangles, often with a wrong colour: specks
    /// on the model. Those get the colour of their surroundings: alpha 1 = this colour, 0 = the picture.</summary>
    private Color[] Mend()
    {
        const int scrap = 30;
        var islands = new Islands(_weld.Length);
        for (int i = 0; i < _index.Length; i++) islands.Join(_index[i], _index[i - i % 3]);
        var size = new int[_weld.Length];
        for (int t = 0; t < _colors.Length; t++) size[islands.Root(_index[t * 3])]++;
        bool Scrap(int t) => size[islands.Root(_index[t * 3])] < scrap;

        var known = new Vector4[_welds]; // W: how many colours are in the sum
        for (int t = 0; t < _colors.Length; t++)
            if (!Scrap(t))
                for (int c = 0; c < 3; c++) known[_weld[_index[t * 3 + c]]] += new Vector4(_colors[t].X, _colors[t].Y, _colors[t].Z, 1);
        var scraps = Enumerable.Range(0, _colors.Length).Where(Scrap).ToArray();
        for (int step = 0; step < 12; step++)
        {
            var found = new Dictionary<int, Vector4>();
            foreach (int t in scraps)
                for (int c = 0; c < 3; c++)
                {
                    var from = known[_weld[_index[t * 3 + c]]];
                    if (from.W == 0) continue;
                    for (int n = 1; n < 3; n++)
                    {
                        int to = _weld[_index[t * 3 + (c + n) % 3]];
                        if (known[to].W == 0) found[to] = found.GetValueOrDefault(to) + from / from.W;
                    }
                }
            if (found.Count == 0) break;
            foreach (var (to, sum) in found) known[to] = sum;
        }
        var mended = new Color[_weld.Length];
        foreach (int t in scraps)
        {
            var corners = new[] { known[_weld[_index[t * 3]]], known[_weld[_index[t * 3 + 1]]], known[_weld[_index[t * 3 + 2]]] };
            if (corners.Any(c => c.W == 0)) continue;
            var sum = Vector4.Zero;
            for (int c = 0; c < 3; c++)
            {
                var color = corners[c] / corners[c].W;
                sum += color / 3;
                mended[_index[t * 3 + c]] = new Color(color.X, color.Y, color.Z, 1);
            }
            _colors[t] = new Vector3(sum.X, sum.Y, sum.Z);
        }
        return mended;
    }

    /// <summary>The nose is what reaches farthest forward in the lower half of the head, the chin the lowest point below it.</summary>
    private (Vector3 Nose, Vector3 Chin) FindFace(ToonCharacterOptions o)
    {
        float neck = _rig.HeadPlace.Y, top = neck + 0.1f, middle = _rig.HeadPlace.X;
        for (int i = 0; i < _place.Length; i++) if (_inHead[i] > 0.5f) top = Math.Max(top, _place[i].Y);
        float height = top - neck;
        var nose = o.Nose ?? _place.Where((p, i) => _inHead[i] > 0.5f && MathF.Abs(p.X - middle) < 0.07f * height && p.Y > neck + 0.08f * height && p.Y < neck + 0.36f * height)
            .DefaultIfEmpty(_rig.HeadPlace + new Vector3(0, 0.25f * height, -0.4f * height)).MinBy(p => p.Z);
        var chin = o.Chin ?? _place.Where((p, i) => _inHead[i] > 0.5f && MathF.Abs(p.X - nose.X) < 0.05f * height && p.Y < nose.Y && p.Z < nose.Z + 0.19f * height)
            .DefaultIfEmpty(nose - new Vector3(0, 0.22f * height, 0)).MinBy(p => p.Y);
        return (nose with { X = middle }, chin with { X = middle });
    }

    /// <summary>By the place of a triangle in the body, and whether its colour is more like that of the skin or the hair.</summary>
    private ToonPart[] Classify()
    {
        int count = _index.Length / 3;
        var middles = new Vector3[count];
        var head = new bool[count];
        for (int t = 0; t < count; t++)
        {
            var (a, b, c) = (_index[t * 3], _index[t * 3 + 1], _index[t * 3 + 2]);
            middles[t] = (_place[a] + _place[b] + _place[c]) / 3;
            head[t] = _inHead[a] + _inHead[b] + _inHead[c] > 1.5f;
        }
        // Colours to compare with: around the nose there is only skin, at the back of the head only hair.
        Vector3 Typical(Func<int, bool> where)
        {
            var found = Enumerable.Range(0, count).Where(where).Select(t => _colors[t]).ToList();
            if (found.Count == 0) return new Vector3(-9, -9, -9);
            float Middle(Func<Vector3, float> f) => found.Select(f).Order().ElementAt(found.Count / 2);
            return new Vector3(Middle(c => c.X), Middle(c => c.Y), Middle(c => c.Z));
        }
        var skin = Typical(t => head[t] && MathF.Abs(middles[t].X - _nose.X) < 0.8f * _unit && middles[t].Z < _nose.Z + 0.85f * _unit && MathF.Abs(middles[t].Y - _nose.Y) < 0.5f * _unit);
        var hair = Typical(t => head[t] && middles[t].Z > _rig.HeadPlace.Z + 0.3f * _unit && middles[t].Y > _nose.Y);

        var kind = new ToonPart[count];
        for (int t = 0; t < count; t++)
        {
            var p = middles[t];
            float toSkin = _colors[t].DistanceTo(skin), toHair = _colors[t].DistanceTo(hair);
            bool hairy = toHair < toSkin && toHair < 0.35f;
            float aside = new Vector2(p.X - _nose.X, p.Z - _rig.HeadPlace.Z).Length();
            // Below the line of the jaw begins the neck.
            float jaw = _chin.Y - 0.12f * _unit + 0.45f * MathF.Max(0, p.Z - _chin.Z - 0.25f * _unit);
            if (head[t])
            {
                bool front = MathF.Abs(p.X - _nose.X) < 1.45f * _unit && p.Z < _nose.Z + 1.7f * _unit && p.Y > jaw && p.Y < _nose.Y + 1.3f * _unit;
                kind[t] = front && !hairy ? ToonPart.Face : toSkin < toHair && p.Y < _nose.Y && toSkin < 0.25f ? ToonPart.Skin : ToonPart.Hair;
            }
            else kind[t] = hairy && toHair < 0.2f && aside > 1.2f * _unit && aside < 3.2f * _unit && p.Y > _chin.Y - 2.2f * _unit ? ToonPart.Hair : toSkin < 0.3f && _colors[t].X - _colors[t].Z > 0.4f * (skin.X - skin.Z) ? ToonPart.Skin : ToonPart.Cloth;
        }
        return kind;
    }

    /// <summary>Single triangles take the part of those around them.</summary>
    private void Settle()
    {
        var votes = new int[_welds * Parts];
        for (int round = 0; round < 4; round++)
        {
            Array.Clear(votes);
            for (int i = 0; i < _index.Length; i++) votes[_weld[_index[i]] * Parts + (int)_kind[i / 3]]++;
            for (int t = 0; t < _kind.Length; t++)
            {
                var best = _kind[t];
                int most = -1;
                foreach (var k in ToonParts.All)
                {
                    int sum = k == _kind[t] ? 1 : 0;
                    for (int c = 0; c < 3; c++) sum += votes[_weld[_index[t * 3 + c]] * Parts + (int)k];
                    if (sum > most) (best, most) = (k, sum);
                }
                _kind[t] = best;
            }
        }
    }

    /// <summary>Small islands (an eye that has the colour of the hair, a spot of light on the cloth) belong to what surrounds them.</summary>
    private void Fill()
    {
        for (int round = 0; round < 2; round++)
        {
            // Triangles of one kind that share a corner are one island.
            var islands = new Islands(_welds * Parts);
            int Root(int i) => islands.Root(i);
            int Node(int t, int c, ToonPart k) => _weld[_index[t * 3 + c]] * Parts + (int)k;
            for (int t = 0; t < _kind.Length; t++)
                for (int c = 1; c < 3; c++) islands.Join(Node(t, c, _kind[t]), Node(t, 0, _kind[t]));
            var size = new int[_welds * Parts];
            for (int t = 0; t < _kind.Length; t++) size[Root(Node(t, 0, _kind[t]))]++;
            var touching = new Dictionary<int, int[]>();
            for (int t = 0; t < _kind.Length; t++)
                foreach (var k in ToonParts.All)
                {
                    if (k == _kind[t]) continue;
                    for (int c = 0; c < 3; c++)
                    {
                        int island = Root(Node(t, c, k));
                        if (size[island] == 0 || size[island] > _kind.Length / 150) continue;
                        if (!touching.TryGetValue(island, out var around)) touching[island] = around = new int[Parts];
                        around[(int)_kind[t]]++;
                    }
                }
            for (int t = 0; t < _kind.Length; t++)
                if (touching.TryGetValue(Root(Node(t, 0, _kind[t])), out var around)) _kind[t] = (ToonPart)Array.IndexOf(around, around.Max());
        }
    }

    /// <summary>Averages the normals over their neighbours: small dents of the model would give a ragged border of the shade.</summary>
    private Vector3[] Calm(Vector3[] normals, Basis toBody, float round)
    {
        var own = new ToonPart[_welds];
        for (int i = 0; i < _index.Length; i++) own[_weld[_index[i]]] = _kind[i / 3];
        var now = new Vector3[_welds];
        for (int i = 0; i < normals.Length; i++) now[_weld[i]] += normals[i];
        for (int i = 0; i < _welds; i++) now[i] = now[i].Normalized();
        var next = new Vector3[_welds];
        for (int step = 0; step < 14; step++)
        {
            Array.Copy(now, next, _welds);
            for (int t = 0; t < _kind.Length; t++)
            {
                if (step >= _kind[t] switch { ToonPart.Cloth => 5, ToonPart.Hair => 8, _ => 14 }) continue;
                int a = _weld[_index[t * 3]], b = _weld[_index[t * 3 + 1]], c = _weld[_index[t * 3 + 2]];
                var sum = now[a] + now[b] + now[c];
                next[a] += sum * 0.5f;
                next[b] += sum * 0.5f;
                next[c] += sum * 0.5f;
            }
            for (int i = 0; i < _welds; i++) now[i] = next[i].Normalized();
        }
        var centre = _nose + new Vector3(0, 0.9f * _unit, 1.9f * _unit); // of the skull
        var back = toBody.Inverse();
        var result = new Vector3[normals.Length];
        for (int i = 0; i < normals.Length; i++)
        {
            var n = now[_weld[i]];
            if (own[_weld[i]] == ToonPart.Hair)
            {
                var outward = _place[i] - centre;
                outward.Y = MathF.Max(outward.Y, -0.15f * outward.Length()); // hanging hair is lit like a curtain, not like the underside of a ball
                n = n.Lerp((back * outward.Normalized()).Normalized(), round).Normalized();
            }
            result[i] = n.IsZeroApprox() ? normals[i] : n;
        }
        return result;
    }

    /// <summary>The iris is what is neither warm like skin nor white, above the nose.</summary>
    private DrawnFace FindEyes()
    {
        const int grid = 8;
        var none = DrawnFace.None with { Nose = _nose, Unit = _unit };
        var places = new[] { new List<Vector2>(), new List<Vector2>() };
        var colors = new List<Vector3>();
        for (int t = 0; t < _kind.Length; t++)
        {
            if (_kind[t] != ToonPart.Face) continue;
            var (a, b, c) = (_index[t * 3], _index[t * 3 + 1], _index[t * 3 + 2]);
            var middle = (_second[a] + _second[b] + _second[c]) / 3;
            if (middle.Y is < 0.2f or > 0.48f) continue;
            // Large triangles count more than small ones.
            float area = MathF.Abs((_second[b] - _second[a]).Cross(_second[c] - _second[a]));
            int steps = Math.Clamp((int)(MathF.Sqrt(area) * 400), 1, grid);
            for (int i = 0; i < steps; i++)
                for (int j = 0; j < steps - i; j++)
                {
                    float u = (i + 0.33f) / steps, v = (j + 0.33f) / steps;
                    var color = _picture.At(_uvs[a] * (1 - u - v) + _uvs[b] * u + _uvs[c] * v);
                    float light = MathF.Max(color.X, MathF.Max(color.Y, color.Z));
                    if (color.Z < color.X + 0.02f || light is > 0.86f or < 0.2f) continue;
                    var at = _second[a] * (1 - u - v) + _second[b] * u + _second[c] * v;
                    places[at.X < 0.5f ? 0 : 1].Add(at);
                    colors.Add(color);
                }
        }
        if (places.Any(p => p.Count < 60)) return none;
        Vector4 Iris(List<Vector2> at)
        {
            float Part(Func<Vector2, float> f, float part) => at.Select(f).Order().ElementAt((int)(part * (at.Count - 1)));
            float left = Part(p => p.X, 0.02f), right = Part(p => p.X, 0.98f), low = Part(p => p.Y, 0.985f);
            float wide = (right - left) / 2, high = wide * 0.25f / 0.34f; // round in metres
            return new Vector4((left + right) / 2, low - high, wide, high);
        }
        var (l, r) = (Iris(places[0]), Iris(places[1]));
        // Eyes of very different size are a mistake: better the picture alone.
        if (MathF.Max(l.Z, r.Z) > 1.5f * MathF.Min(l.Z, r.Z) || l.Z is < 0.02f or > 0.16f) return none;
        var mean = colors.Aggregate(Vector3.Zero, (sum, c) => sum + c) / colors.Count;
        return none with { Left = l, Right = r, Iris = new Color(mean.X, mean.Y, mean.Z) };
    }

    /// <summary>Which numbers belong together.</summary>
    private sealed class Islands(int count)
    {
        private readonly int[] _parent = Enumerable.Range(0, count).ToArray();

        public int Root(int i)
        {
            while (_parent[i] != i) i = _parent[i] = _parent[_parent[i]];
            return i;
        }

        public void Join(int a, int b) => _parent[Root(a)] = Root(b);
    }

    private sealed class Picture(byte[]? pixels, int w, int h)
    {
        public static Picture Of(Material? material)
        {
            if (material is not BaseMaterial3D { AlbedoTexture: { } texture }) return new Picture(null, 0, 0);
            var image = texture.GetImage();
            if (image.IsCompressed()) image.Decompress();
            image.ClearMipmaps();
            image.Convert(Image.Format.Rgb8);
            return new Picture(image.GetData(), image.GetWidth(), image.GetHeight());
        }

        public Vector3 At(Vector2 uv)
        {
            if (pixels == null) return Vector3.One;
            int i = (Mathf.PosMod((int)(uv.Y * h), h) * w + Mathf.PosMod((int)(uv.X * w), w)) * 3;
            return new Vector3(pixels[i], pixels[i + 1], pixels[i + 2]) / 255;
        }
    }
}
