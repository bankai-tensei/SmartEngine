namespace SmartEngine.Runtime;

/// <summary>Words of the menu.</summary>
public sealed record MenuTexts
{
    public string Start { get; init; } = "New Game";
    public string Continue { get; init; } = "Continue";
    public string Settings { get; init; } = "Settings";
    public string Quit { get; init; } = "Quit";
    public string Paused { get; init; } = "Paused";
    public string Resume { get; init; } = "Resume";
    public string Restart { get; init; } = "Start Over";
    public string Save { get; init; } = "Save";
    public string Load { get; init; } = "Load";
    public string ToTitle { get; init; } = "Title Screen";
    public string Back { get; init; } = "Back";
    public string Yes { get; init; } = "Yes";
    public string No { get; init; } = "No";
    public string MasterVolume { get; init; } = "Volume";
    public string MusicVolume { get; init; } = "Music";
    public string SoundVolume { get; init; } = "Sound effects";
    public string Fullscreen { get; init; } = "Full screen";
    public string On { get; init; } = "On";
    public string Off { get; init; } = "Off";
    public string EmptySlot { get; init; } = "Empty";
    public string DamagedSlot { get; init; } = "Cannot be read";
    public string AskOverwrite { get; init; } = "Replace this save?";
    public string AskLeave { get; init; } = "Progress since the last save will be lost. Continue?";
    public string SaveFailed { get; init; } = "The game could not be saved.";
    public string LoadFailed { get; init; } = "This save could not be loaded.";

    /// <summary>For .NET's DateTime.ToString.</summary>
    public string DateFormat { get; init; } = "yyyy-MM-dd HH:mm";

    public static MenuTexts English { get; } = new();

    public static MenuTexts Japanese { get; } = new()
    {
        Start = "はじめから", Continue = "つづきから", Settings = "設定", Quit = "終了", Paused = "ポーズ", Resume = "再開",
        Restart = "最初からやり直す", Save = "セーブ", Load = "ロード", ToTitle = "タイトルへ戻る", Back = "戻る", Yes = "はい", No = "いいえ",
        MasterVolume = "全体の音量", MusicVolume = "音楽", SoundVolume = "効果音", Fullscreen = "フルスクリーン", On = "オン", Off = "オフ",
        EmptySlot = "空き", DamagedSlot = "読み込めません", AskOverwrite = "上書きしますか？",
        AskLeave = "前回のセーブより後の進行は失われます。よろしいですか？",
        SaveFailed = "セーブできませんでした。", LoadFailed = "このセーブは読み込めませんでした。", DateFormat = "yyyy/MM/dd HH:mm",
    };

    public static MenuTexts ForLanguage(string language) => language == "ja" ? Japanese : English;
}
