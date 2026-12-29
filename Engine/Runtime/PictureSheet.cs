using Godot;

namespace SmartEngine.Runtime.Internal;

/// <summary>Pictures with labels on a dark ground, to be saved as one file. Draw a few frames before <see cref="Save"/>.</summary>
internal sealed class PictureSheet
{
    private readonly SubViewport _view;

    public PictureSheet(Node parent, Vector2I size, string title = "")
    {
        _view = parent.Add(new SubViewport { Size = size, Disable3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always });
        _view.Add(new ColorRect { Color = new Color(0.13f, 0.15f, 0.19f), Size = size });
        if (title.Length > 0) Label(title, new Vector2(10, 3), 17);
    }

    public void Picture(Texture2D picture, Rect2 place) => _view.Add(new TextureRect
    {
        // Before the size: a TextureRect is never smaller than its texture otherwise.
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, Texture = picture, Position = place.Position, Size = place.Size,
    });

    public Label Label(string text, Vector2 position, int fontSize) => _view.AddLabel(text, position, fontSize);

    /// <summary>Writes a .png and removes the sheet.</summary>
    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var error = _view.GetTexture().GetImage().SavePng(path);
        if (error != Error.Ok) throw new IOException($"{path}: {error}");
        _view.QueueFree();
    }
}
