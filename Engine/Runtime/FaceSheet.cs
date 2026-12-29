using Godot;

namespace SmartEngine.Runtime.Internal;

/// <summary>One part of a face (eyes, brows, mouth) in all its shapes.</summary>
/// <param name="Place">Where it lies on the face, in uv2: left, top, width, height.</param>
/// <param name="Size">Its width and height in the sheet, in uv.</param>
/// <param name="Shapes">Where the picture of each shape begins in the sheet.</param>
internal sealed record FacePart(Rect2 Place, Vector2 Size, Dictionary<string, Vector2> Shapes);

/// <summary>
/// Eyes, brows and mouths of a character in one picture, made from the files faces/&lt;name&gt;/&lt;part&gt;_&lt;shape&gt;.png of a game.
/// Each of these is as large as the front view of the face (<see cref="Front"/>) and transparent where the face stays as it is.
/// </summary>
internal sealed class FaceSheet(Texture2D picture, Dictionary<string, FacePart> parts)
{
    public const string Eyes = "eyes", Brows = "brows", Mouth = "mouth";

    /// <summary>The front view in uv2: wider than 0..1, or the outer ends of big eyes would be cut off.</summary>
    public static readonly Rect2 View = new(-0.35f, 0, 1.7f, 1);

    /// <summary>Its size in pixels, without distortion.</summary>
    public static readonly Vector2I Front = new(1700, 1360);

    /// <summary>From uv2 to the pixels of the front view. As uv2 it runs from her left to her right; the files show her as one
    /// sees her, so they are mirrored on the way in and out.</summary>
    public static Vector2 ToPixels(Vector2 second) => (second - View.Position) / View.Size * Front;

    private const int Gap = 6, Largest = 8192;

    public Texture2D Picture => picture;

    public FacePart? Part(string name) => parts.GetValueOrDefault(name);

    /// <summary>Null if the folder has no pictures.</summary>
    public static FaceSheet? Read(string folder)
    {
        if (!Directory.Exists(folder)) return null;
        var pictures = new Dictionary<string, List<(string Shape, Image Picture)>>();
        foreach (var file in Directory.GetFiles(folder, "*.png").Order(StringComparer.Ordinal))
        {
            var name = Path.GetFileNameWithoutExtension(file);
            if (name.Split('_') is not [Eyes or Brows or Mouth, { Length: > 0 }] and var words) throw new InvalidDataException($"{file}: the name must be eyes_, brows_ or mouth_ with a shape, e.g. eyes_smile.png");
            words = name.Split('_');
            var picture = Image.LoadFromFile(file) ?? throw new InvalidDataException($"{file} cannot be read.");
            if (picture.GetSize() != Front) throw new InvalidDataException($"{file} is {picture.GetWidth()} x {picture.GetHeight()}, not {Front.X} x {Front.Y} like the front view of the face.");
            picture.Convert(Image.Format.Rgba8);
            picture.FlipX();
            if (!pictures.TryGetValue(words[0], out var list)) pictures[words[0]] = list = [];
            list.Add((words[1], picture));
        }
        if (pictures.Count == 0) return null;

        // Every shape of a part gets a cell of the same size, large enough for all of them.
        var cells = pictures.ToDictionary(p => p.Key, p => p.Value.Select(s => s.Picture.GetUsedRect()).Where(u => u.HasArea()).Aggregate(new Rect2I(), (all, u) => all.HasArea() ? all.Merge(u) : u)
            .Grow(4).Intersection(new Rect2I(Vector2I.Zero, Front)));
        if (cells.FirstOrDefault(c => !c.Value.HasArea()).Key is { } empty) throw new InvalidDataException($"{folder}: all pictures of the {empty} are empty.");
        var (places, wide, high) = new[] { 2048, 4096 }.Select(wide => (Lay(pictures, cells, wide, out int high), Wide: wide, High: high)).MinBy(s => Math.Max(s.Wide, s.High));
        if (high > Largest) throw new InvalidDataException($"{folder}: too many pictures for one sheet.");
        var sheet = Image.CreateEmpty(wide, high, false, Image.Format.Rgba8);
        foreach (var (part, _, picture, at) in places)
        {
            picture.FixAlphaEdges(); // or the rim would take over the colour of what is transparent
            sheet.BlitRect(picture, cells[part], at);
        }
        sheet.GenerateMipmaps();
        sheet.Compress(Image.CompressMode.Bptc, Image.CompressSource.Srgb);
        var whole = new Vector2(wide, high);
        return new FaceSheet(ImageTexture.CreateFromImage(sheet), cells.ToDictionary(c => c.Key, c => new FacePart(
            new Rect2(View.Position + (Vector2)c.Value.Position / Front * View.Size, (Vector2)c.Value.Size / Front * View.Size), (Vector2)c.Value.Size / whole,
            places.Where(p => p.Part == c.Key).ToDictionary(p => p.Shape, p => (Vector2)p.At / whole))));
    }

    /// <summary>Puts the pictures into rows. high: a multiple of 4, as compression wants it.</summary>
    private static List<(string Part, string Shape, Image Picture, Vector2I At)> Lay(Dictionary<string, List<(string Shape, Image Picture)>> pictures, Dictionary<string, Rect2I> cells, int wide, out int high)
    {
        var places = new List<(string Part, string Shape, Image Picture, Vector2I At)>();
        int x = Gap, y = Gap, row = 0;
        foreach (var (part, shapes) in pictures)
            foreach (var (shape, picture) in shapes)
            {
                var size = cells[part].Size;
                if (x + size.X + Gap > wide) (x, y, row) = (Gap, y + row + Gap, 0);
                places.Add((part, shape, picture, new Vector2I(x, y)));
                (x, row) = (x + size.X + Gap, Math.Max(row, size.Y));
            }
        high = (y + row + Gap + 3) / 4 * 4;
        return places;
    }

    public Godot.Collections.Dictionary Save()
    {
        var all = new Godot.Collections.Dictionary { ["picture"] = picture };
        foreach (var (name, part) in parts)
        {
            var shapes = new Godot.Collections.Dictionary();
            foreach (var (shape, at) in part.Shapes) shapes[shape] = at;
            all[name] = new Godot.Collections.Dictionary { ["place"] = part.Place, ["size"] = part.Size, ["shapes"] = shapes };
        }
        return all;
    }

    public static FaceSheet Load(Godot.Collections.Dictionary all) => new((Texture2D)all["picture"].AsGodotObject(), all.Keys.Select(k => k.AsString()).Where(k => k != "picture").ToDictionary(k => k, k =>
    {
        var part = all[k].AsGodotDictionary();
        return new FacePart(part["place"].AsRect2(), part["size"].AsVector2(), part["shapes"].AsGodotDictionary().ToDictionary(s => s.Key.AsString(), s => s.Value.AsVector2()));
    }));
}
