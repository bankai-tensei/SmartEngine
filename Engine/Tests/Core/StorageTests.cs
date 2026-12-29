using SmartEngine.Core;

namespace SmartEngine.Tests.Core;

public sealed class StorageTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("smart-test-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private static SaveInfo Info(string slot, int minute = 0, string summary = "") =>
        new(slot, new DateTimeOffset(2026, 12, 22, 10, minute, 0, TimeSpan.Zero), "default", summary);

    [Fact]
    public void Saves_AreListedNewestFirst_AndReadBack()
    {
        var saves = new SaveStore(Path.Combine(_root, "saves"));
        Assert.Empty(saves.List());
        saves.Write(Info("1", 1, "ステージ1"), """{"tick":5}""");
        saves.Write(Info("auto", 3), """{"tick":7}""");
        saves.Write(Info("2", 2), """{"tick":6}""");
        Assert.Equal(new[] { "auto", "2", "1" }, saves.List().Select(s => s.Slot));

        var (info, json) = saves.Read("1");
        Assert.Equal(Info("1", 1, "ステージ1"), info);
        Assert.Equal("""{"tick":5}""", json);

        saves.Write(Info("1", 9, "again"), """{"tick":8}""");
        Assert.Equal(("1", "again"), (saves.List()[0].Slot, saves.List()[0].Summary));
        saves.Delete("1");
        Assert.False(saves.Exists("1"));
        Assert.Throws<InvalidDataException>(() => saves.Read("1"));
    }

    [Theory]
    [InlineData("{ oops")]
    [InlineData("{}")]
    [InlineData("[1]")]
    [InlineData("""{"savedAt":"yesterday","scenario":"a","summary":"b","simulation":{}}""")]
    public void DamagedSave_IsListedButNotRead(string text)
    {
        File.WriteAllText(Path.Combine(_root, "1.json"), text);
        var saves = new SaveStore(_root);
        Assert.True(Assert.Single(saves.List()).Damaged);
        Assert.Contains("damaged", Assert.Throws<InvalidDataException>(() => saves.Read("1")).Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("../1")]
    [InlineData("a b")]
    public void SlotNames_CannotLeaveTheFolder(string slot) =>
        Assert.Throws<ArgumentException>(() => new SaveStore(_root).Write(Info(slot), "{}"));

    [Fact]
    public void Settings_AreKept_AndReportChanges()
    {
        var path = Path.Combine(_root, "settings.json");
        var settings = new SettingsStore(path);
        var changed = new List<string>();
        settings.Changed += changed.Add;
        Assert.Equal(0.8f, settings.Get("volume", 0.8f));
        settings.Set("volume", 0.5f);
        settings.Set("volume", 0.5f);
        settings.Set("fullscreen", 1);
        Assert.Equal(new[] { "volume", "fullscreen" }, changed);
        settings.Save();

        var again = new SettingsStore(path);
        Assert.Equal(0.5f, again.Get("volume", 0.8f));
        Assert.True(again.IsOn("fullscreen"));
        Assert.False(again.IsOn("other"));
        Assert.Throws<ArgumentOutOfRangeException>(() => again.Set("volume", float.NaN));
    }

    [Fact]
    public void DamagedSettings_MeanDefaults()
    {
        var path = Path.Combine(_root, "settings.json");
        File.WriteAllText(path, "{ oops");
        Assert.Equal(1, new SettingsStore(path).Get("volume", 1));
    }
}
