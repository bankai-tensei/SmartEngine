using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;
using SmartEngine.Core;

namespace SmartEngine.Runtime.Internal;

/// <summary>
/// Records a harness run as pictures with their time and events: a sheet for a quick look (sheet.png) and all frames
/// with their events (frames.json), from which <c>smart film</c> makes a page to step through.
/// </summary>
internal sealed class Film
{
    private const int MaxFrames = 360, Width = 640, Columns = 5, Rows = 4;

    private sealed class Shot
    {
        public double Seconds { get; init; }
        public long Tick { get; init; }
        public List<string> Events { get; init; } = [];
        public byte[] Jpg { get; set; } = [];
        [JsonIgnore] public bool Blank { get; set; }
    }

    private readonly Node _root;
    private readonly RunOptions _options;
    private readonly string _dir;
    private readonly Action<string> _warn;
    private readonly List<Shot> _shots = [];
    private readonly List<string> _events = [];
    private int _every = 3, _frame; // game frames per picture; 3 = 20 per second
    private Shot? _drawing;
    private PictureSheet? _sheet;
    private int _sheetFrames;

    /// <param name="warn">Gets what looks wrong in the pictures.</param>
    public Film(Node root, RunOptions options, EventBus events, Action<string> warn)
    {
        if (DisplayServer.GetName() == "headless") throw new InvalidOperationException("--film needs a display.");
        (_root, _options, _dir, _warn) = (root, options, Path.GetFullPath(options.Film!), warn);
        events.SubscribeAll(e => _events.Add(e.GetType().Name));
    }

    /// <summary>Call at the start of a frame: keeps the picture of the previous one, which has been drawn by now.</summary>
    public void Capture()
    {
        if (_drawing == null) return;
        using var image = _root.GetViewport().GetTexture().GetImage();
        image.Convert(Image.Format.Rgb8);
        image.Resize(Width, Mathf.RoundToInt((float)Width * image.GetHeight() / image.GetWidth()), Image.Interpolation.Bilinear);
        _drawing.Jpg = image.SaveJpgToBuffer(0.8f);
        _drawing.Blank = BlankPicture.Is(image);
        _shots.Add(_drawing);
        _drawing = null;
        if (_shots.Count < MaxFrames) return;
        // A long run: keep every other picture. The events of the others move to the next one that stays.
        for (int i = MaxFrames - 1; i > 0; i -= 2)
        {
            (i + 1 < _shots.Count ? _shots[i + 1].Events : _events).InsertRange(0, _shots[i].Events);
            _shots.RemoveAt(i);
        }
        _every *= 2;
    }

    /// <summary>Call after a frame was built.</summary>
    public void Frame(double seconds, long tick)
    {
        if (seconds < _options.From || seconds > _options.To)
        {
            _events.Clear();
            return;
        }
        if (_frame++ % _every != 0) return;
        _drawing = new Shot { Seconds = seconds, Tick = tick, Events = _events.ToList() };
        _events.Clear();
    }

    /// <summary>Writes the files. Returns false while it needs another frame.</summary>
    public bool Finish()
    {
        if (_sheet == null)
        {
            if (_shots.Count == 0) throw new InvalidOperationException("Nothing was recorded: the run ends before --from.");
            Directory.CreateDirectory(_dir);
            File.WriteAllText(Path.Combine(_dir, "frames.json"), JsonSerializer.Serialize(_shots,
                new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.Never }));
            foreach (var (from, to) in BlankPicture.Spans(_shots.Select(s => (s.Seconds, s.Blank)).ToList()))
                _warn(FormattableString.Invariant($"the film shows nothing but one colour from {from:0.0} s to {to:0.0} s"));
            _sheet = BuildSheet();
            return false;
        }
        if (++_sheetFrames < 3) return false;
        _sheet.Save(Path.Combine(_dir, "sheet.png"));
        return true;
    }

    private PictureSheet BuildSheet()
    {
        const int gap = 8, text = 46, cell = (1920 - gap * (Columns + 1)) / Columns;
        int count = Math.Min(_shots.Count, Columns * Rows);
        var pictures = _shots.Select(s =>
        {
            var image = new Image();
            image.LoadJpgFromBuffer(s.Jpg);
            return image;
        }).ToList();
        int height = cell * pictures[0].GetHeight() / pictures[0].GetWidth();
        int rows = (count + Columns - 1) / Columns;

        var sheet = new PictureSheet(_root, new Vector2I(1920, rows * (height + text + gap) + gap));
        int shown = -1;
        for (int i = 0; i < count; i++)
        {
            int index = count == 1 ? 0 : (int)Math.Round(i * (_shots.Count - 1.0) / (count - 1));
            var shot = _shots[index];
            // Everything that happened since the picture before, also on frames that are not on the sheet.
            var events = _shots.Skip(shown + 1).Take(index - shown).SelectMany(s => s.Events).GroupBy(e => e)
                .Select(g => g.Count() > 1 ? $"{g.Key} x{g.Count()}" : g.Key);
            shown = index;
            var at = new Vector2(gap + i % Columns * (cell + gap), gap + i / Columns * (height + text + gap));
            sheet.Picture(ImageTexture.CreateFromImage(pictures[index]), new Rect2(at, cell, height));
            sheet.Label(FormattableString.Invariant($"{shot.Seconds:0.00} s   tick {shot.Tick}"), at + new Vector2(2, height), 16);
            var line = sheet.Label(string.Join(", ", events), at + new Vector2(2, height + 21), 15);
            line.Modulate = new Color(1, 0.8f, 0.35f);
            line.ClipText = true;
            line.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            line.Size = new Vector2(cell - 4, 22);
        }
        return sheet;
    }
}
