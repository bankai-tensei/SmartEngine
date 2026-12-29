using Godot;
using SampleReal.Core;
using SmartEngine.Runtime;

namespace SampleReal.View;

/// <summary>Small and out of the way: what to do next, what can be used, a dot to aim with.</summary>
internal sealed class Hud
{
    public static bool Japanese => OS.GetLocaleLanguage() == "ja";

    private readonly Label _goal, _prompt, _message, _end;
    private readonly ColorRect _dot;
    private float _messageTime;

    public Hud(Node root)
    {
        var layer = root.AddHud();
        var all = layer.Add(new Control { MouseFilter = Control.MouseFilterEnum.Ignore });
        all.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        Label Text(int size, Control.LayoutPreset where, Vector2 shift)
        {
            var label = all.Add(new Label { HorizontalAlignment = HorizontalAlignment.Center, GrowHorizontal = Control.GrowDirection.Both });
            label.AddThemeFontSizeOverride("font_size", size);
            label.AddThemeColorOverride("font_shadow_color", new Color(0, 0.08f, 0.12f, 0.65f));
            label.AddThemeConstantOverride("shadow_outline_size", 6);
            label.SetAnchorsAndOffsetsPreset(where);
            label.Position += shift;
            return label;
        }
        _goal = Text(22, Control.LayoutPreset.TopLeft, new Vector2(36, 28));
        _goal.GrowHorizontal = Control.GrowDirection.End;
        _prompt = Text(24, Control.LayoutPreset.Center, new Vector2(0, 64));
        _message = Text(26, Control.LayoutPreset.CenterBottom, new Vector2(0, -110));
        _end = Text(54, Control.LayoutPreset.Center, new Vector2(0, -40));
        _dot = all.Add(new ColorRect { Size = new Vector2(4, 4), Color = new Color(1, 1, 1, 0.7f), MouseFilter = Control.MouseFilterEnum.Ignore });
        _dot.SetAnchorsPreset(Control.LayoutPreset.Center, true);
        _dot.Position -= new Vector2(2, 2);
    }

    public static string Text(Goal goal) => goal switch
    {
        Goal.ReadTimetable => Japanese ? "ホームの時刻表を見る" : "Read the timetable on the platform",
        Goal.BuyDrink => Japanese ? "自動販売機で飲み物を買う" : "Buy a drink from the machine",
        Goal.WaitForTrain => Japanese ? "海を見ながら列車を待つ" : "Wait for the train and look at the sea",
        Goal.Board => Japanese ? "列車に乗る" : "Board the train",
        _ => "",
    };

    public void Say(string text) => (_message.Text, _messageTime) = (text, 4);

    public void Update(StationState state, float seconds)
    {
        _goal.Text = Text(state.Goal);
        _prompt.Text = StationRules.Focus(state)?.Id switch
        {
            "timetable" when !state.TimetableRead => Japanese ? "E　時刻表を見る" : "E   Read",
            "vending" when state.Drinks < 3 => Japanese ? "E　飲み物を買う" : "E   Buy a drink",
            "door" => Japanese ? "E　乗る" : "E   Board",
            _ => "",
        };
        _messageTime = Mathf.Max(0, _messageTime - seconds);
        _message.Modulate = new Color(1, 1, 1, Mathf.Min(1, _messageTime));
        _dot.Visible = !state.Boarded;
        _end.Text = Japanese ? "夏波をあとにして" : "Leaving Natsunami";
        _end.Modulate = new Color(1, 1, 1, Mathf.Clamp((state.RideTicks / 60f - 14) / 3, 0, 1));
    }
}
