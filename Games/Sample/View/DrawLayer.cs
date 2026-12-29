using Godot;

namespace Sample.View;

/// <summary>A Node2D whose <c>_Draw</c> is supplied by its owner, so a view can draw many shapes (a whole map,
/// all units) with one node. Call <see cref="CanvasItem.QueueRedraw"/> to redraw.</summary>
public partial class DrawLayer : Node2D
{
    public Action<DrawLayer>? OnDraw { get; set; }

    public override void _Draw() => OnDraw?.Invoke(this);
}
