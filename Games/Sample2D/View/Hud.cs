using Godot;
using Sample2D.Core;
using SmartEngine.Runtime;

namespace Sample2D.View;

/// <summary>Stardust, light and waves above; the flowers to choose from below.</summary>
internal sealed class Hud
{
    private const float CardWidth = 206, CardHeight = 70, CardTop = 642;

    private readonly PaintControl _paint;
    private readonly GardenState _state;
    private readonly Texture2D _dust = Art.Get("stardust.svg"), _lily = Art.Get("lily.svg");
    private readonly StyleBoxFlat _pill = Box(Art.Cream with { A = 0.93f }, 24), _card = Box(Art.Cream with { A = 0.95f }, 18), _chosen = Box(new Color(1, 0.94f, 0.72f), 18, Art.Violet), _dear = Box(new Color(0.83f, 0.82f, 0.9f, 0.88f), 18);
    private float _dustShown, _bump, _pain;

    public Hud(CanvasLayer layer, GardenState state)
    {
        (_state, _dustShown) = (state, state.Stardust);
        _paint = layer.Add(new PaintControl { OnDraw = Draw, MouseFilter = Control.MouseFilterEnum.Ignore });
        _paint.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    }

    public int Chosen { get; set; }

    public static string Name(string flower) => flower switch
    {
        "daisy" => Art.Say("ひなぎく", "Daisy"), "bluebell" => Art.Say("つりがね草", "Bluebell"), _ => Art.Say("ひまわり", "Sunflower"),
    };

    private static string Does(string flower) => flower switch
    {
        "daisy" => Art.Say("すばやい花びら", "Quick petals"), "bluebell" => Art.Say("凍えさせる鐘", "Chills and slows"), _ => Art.Say("はじける陽の光", "Bursts of sunlight"),
    };

    public void Hurt() => _pain = 1;

    public void Update(float seconds)
    {
        if (_state.Stardust > _dustShown + 0.5f) _bump = 1;
        _dustShown = Mathf.MoveToward(_dustShown, _state.Stardust, seconds * 260);
        _bump = Mathf.Max(0, _bump - seconds * 4);
        _pain = Mathf.Max(0, _pain - seconds * 1.6f);
        _paint.QueueRedraw();
    }

    private Rect2 Card(int i) => new(640 - (_state.FlowerDefs.Count * (CardWidth + 14) - 14) / 2 + i * (CardWidth + 14), CardTop - (i == Chosen ? 8 : 0), CardWidth, CardHeight);

    /// <summary>The card at this place, or -1.</summary>
    public int CardAt(Vector2 at)
    {
        for (int i = 0; i < _state.FlowerDefs.Count; i++)
            if (Card(i).HasPoint(at)) return i;
        return -1;
    }

    private static StyleBoxFlat Box(Color color, int radius, Color? border = null)
    {
        var box = new StyleBoxFlat { BgColor = color, BorderColor = border ?? Art.Ink, ShadowColor = new Color(0.05f, 0.1f, 0.2f, 0.3f), ShadowSize = 6, ShadowOffset = new Vector2(0, 3) };
        box.SetCornerRadiusAll(radius);
        box.SetBorderWidthAll(border != null ? 5 : 3);
        return box;
    }

    private static void Text(CanvasItem g, string text, Vector2 at, int size, Color color, float width = -1, HorizontalAlignment align = HorizontalAlignment.Left) =>
        g.DrawString(Art.Bold, at, text, align, width, size, color);

    private void Draw(PaintControl g)
    {
        g.DrawStyleBox(_pill, new Rect2(22, 14, 150, 50));
        float star = 38 * (1 + 0.25f * _bump);
        g.DrawTextureRect(_dust, new Rect2(new Vector2(50, 39) - Vector2.One * star / 2, Vector2.One * star), false);
        Text(g, Mathf.RoundToInt(_dustShown).ToString(), new Vector2(76, 49), 28, Art.Ink);

        // The light that is left: one small flame each.
        int all = _state.Garden.Light;
        float shake = Mathf.Sin(_pain * 40) * _pain * 7;
        g.DrawStyleBox(_pill, new Rect2(186 + shake, 14, 62 + all * 17, 50));
        g.DrawTextureRect(_lily, new Rect2(196 + shake, 17, 38, 43), false);
        for (int i = 0; i < all; i++)
        {
            var c = new Vector2(246 + i * 17 + shake, 39);
            Vector2[] gem = [c + new Vector2(0, -12), c + new Vector2(7, 0), c + new Vector2(0, 12), c + new Vector2(-7, 0)];
            g.DrawColoredPolygon(gem, i < _state.Light ? new Color(1, 0.72f, 0.24f) : new Color(0.72f, 0.7f, 0.82f));
            if (i < _state.Light) g.DrawColoredPolygon([gem[0], c, gem[3]], new Color(1, 0.93f, 0.6f));
        }

        g.DrawStyleBox(_pill, new Rect2(1070, 14, 188, 50));
        int waves = _state.Garden.Waves.Count;
        Text(g, Art.Say($"ウェーブ  {_state.Wave} / {waves}", $"Wave  {_state.Wave} / {waves}"), new Vector2(1070, 47), 22, Art.Ink, 188, HorizontalAlignment.Center);
        if (_state.Peace)
        {
            g.DrawStyleBox(_pill, new Rect2(445, 14, 400, 50));
            Text(g, Art.Say($"次のウェーブまで {_state.WaitTicks / GardenRules.TicksPerSecond + 1}　[Space] すぐ呼ぶ", $"Next wave in {_state.WaitTicks / GardenRules.TicksPerSecond + 1}   [Space] now"), new Vector2(445, 46), 19, Art.Violet, 400, HorizontalAlignment.Center);
        }

        for (int i = 0; i < _state.FlowerDefs.Count; i++)
        {
            var def = _state.FlowerDefs[i];
            var card = Card(i);
            bool dear = def.Cost > _state.Stardust;
            g.DrawStyleBox(i == Chosen ? _chosen : dear ? _dear : _card, card);
            g.DrawTextureRect(Art.Get(def.Id + ".svg"), new Rect2(card.Position + new Vector2(8, 6), Vector2.One * 58), false, dear ? new Color(0.7f, 0.7f, 0.8f, 0.75f) : Colors.White);
            Text(g, Name(def.Id), card.Position + new Vector2(72, 27), 18, Art.Ink);
            Text(g, Does(def.Id), card.Position + new Vector2(72, 44), 12, Art.Ink with { A = 0.7f });
            g.DrawTextureRect(_dust, new Rect2(card.Position + new Vector2(71, 47), Vector2.One * 18), false);
            Text(g, def.Cost.ToString(), card.Position + new Vector2(93, 62), 16, dear ? new Color(0.75f, 0.2f, 0.35f) : Art.Ink);
            Text(g, (i + 1).ToString(), card.Position + new Vector2(CardWidth - 24, 24), 16, Art.Violet);
        }
    }
}
