using System.Globalization;
using System.Text.Json;
using Godot;
using SmartEngine.Core;

namespace SmartEngine.Runtime.Internal;

/// <summary>Takes a picture from every place in data/views.json (<c>smart photo</c>) and measures what it costs to draw.</summary>
internal sealed class Photos
{
    /// <summary>Frames for the picture to settle: light that builds up over several frames, smoothing over time, the sky.</summary>
    private const int FirstWait = 90, Wait = 36, Measured = 12;

    private readonly Node _root;
    private readonly string _dir;
    private readonly List<ViewPoint> _views;
    private readonly Action<string> _save;
    private readonly Camera3D _camera = new() { Name = "PhotoCamera", Near = 0.06f, Far = 9000 };
    private readonly List<double> _gpu = [], _cpu = [];
    private int _view, _frame;
    private Camera3D? _before;

    public Photos(Node root, RunOptions options, IContentSource content, JsonSerializerOptions json, Action<string> save)
    {
        (_root, _dir, _save) = (root, options.Photos!, save);
        var all = JsonSerializer.Deserialize<List<ViewPoint>>(content.ReadText("views.json"), json) ?? throw new InvalidDataException("views.json is null.");
        if (options.Views?.Except(all.Select(v => v.Name)).FirstOrDefault() is { } unknown)
            throw new InvalidDataException($"views.json has no view '{unknown}'. There are: {string.Join(", ", all.Select(v => v.Name))}");
        _views = all.Where(v => options.Views?.Contains(v.Name) ?? true).ToList();
    }

    /// <summary>Call once per frame. Returns false until all pictures are taken.</summary>
    public bool Step()
    {
        var screen = _root.GetViewport();
        if (_frame == 0)
        {
            if (_view == 0)
            {
                _before = screen.GetCamera3D();
                _root.Add(_camera);
                _root.ShowHuds(false);
                RenderingServer.ViewportSetMeasureRenderTime(screen.GetViewportRid(), true);
            }
            if (_view == _views.Count)
            {
                _before?.MakeCurrent();
                _camera.QueueFree();
                return true;
            }
            var v = _views[_view];
            _camera.Fov = v.Fov;
            var (at, to) = (v.At.ToGodot(), v.To.ToGodot());
            _camera.LookAtFromPosition(at, to, Mathf.Abs((to - at).Normalized().Y) > 0.999f ? Vector3.Forward : Vector3.Up);
            _camera.MakeCurrent();
            _gpu.Clear();
            _cpu.Clear();
        }
        int wait = _view == 0 ? FirstWait : Wait;
        if (++_frame > wait - Measured)
        {
            _gpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(screen.GetViewportRid()));
            _cpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeCpu(screen.GetViewportRid()) + RenderingServer.GetFrameSetupTimeCpu());
        }
        if (_frame < wait) return false;

        _save(Path.Combine(_dir, _views[_view].Name + ".png"));
        long Count(RenderingServer.RenderingInfo what) => (long)RenderingServer.GetRenderingInfo(what);
        double Middle(List<double> list) => list.Order().ElementAt(list.Count / 2);
        var pixels = DisplayServer.WindowGetSize();
        GD.Print(string.Create(CultureInfo.InvariantCulture,
            $"[photo] {_views[_view].Name,-16} gpu {Middle(_gpu),5:0.0} ms  cpu {Middle(_cpu),4:0.0} ms  {Count(RenderingServer.RenderingInfo.TotalPrimitivesInFrame) / 1e6,5:0.00} M triangles  {Count(RenderingServer.RenderingInfo.TotalDrawCallsInFrame),5} draws  {Count(RenderingServer.RenderingInfo.VideoMemUsed) / 1048576,5} MB video memory  {pixels.X}x{pixels.Y}"));
        _view++;
        _frame = 0;
        return false;
    }
}
