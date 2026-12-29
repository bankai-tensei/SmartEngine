namespace SmartEngine.Runtime;

/// <summary>One line on the settings screen.</summary>
public sealed record GameSetting(string Name, string Label, float Default, float Min, float Max, float Step)
{
    public static GameSetting Slider(string name, string label, float @default = 1, float min = 0, float max = 1, float step = 0.05f) =>
        new(name, label, @default, min, max, step);

    public static GameSetting Toggle(string name, string label, bool @default = false) => new(name, label, @default ? 1 : 0, 0, 1, 1);

    /// <summary>One of several words. The stored value is its index, 0 = the first.</summary>
    public static GameSetting Choice(string name, string label, int @default, params string[] choices) =>
        new(name, label, @default, 0, choices.Length - 1, 1) { Choices = choices };

    public string[]? Choices { get; private init; }

    public bool IsToggle => Choices == null && Step >= Max - Min;
}
