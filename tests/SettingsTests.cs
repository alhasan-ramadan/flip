namespace Flip.Tests;

public class SettingsTests
{
    static readonly AudioDevice Speaker = new("{0.0.0.00000000}.{a}", "Lautsprecher (Realtek(R) Audio)");

    [Fact]
    public void Einstellungen_ueberstehen_Speichern_und_Laden()
    {
        new Settings { Speaker = Speaker, FirstRunDone = true, EqualizerWarnedFor = "x" }.Save();
        var loaded = Settings.Load();
        Assert.Equal(Speaker, loaded.Speaker);
        Assert.True(loaded.FirstRunDone);
        Assert.Equal("x", loaded.EqualizerWarnedFor);
        Assert.False(File.Exists(TestData.PathOf("settings.json.tmp")));
    }

    [Fact]
    public void Nur_fehlende_Einstellungen_gelten_als_erster_Start()
    {
        var path = TestData.PathOf("settings.json");
        File.WriteAllText(path, "{kaputt");
        Assert.True(Settings.Load().FirstRunDone);
        File.Delete(path);
        Assert.False(Settings.Load().FirstRunDone);
    }

    [Fact]
    public void Gesperrte_Datei_bleibt_heil()
    {
        var path = TestData.PathOf("gesperrt.json");
        File.WriteAllText(path, "alt");
        using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.False(DataFile.TryWrite(path, "neu"));
        Assert.Equal("alt", File.ReadAllText(path));
    }

    [Fact]
    public void Geraet_mit_neuer_ID_wird_am_Namen_erkannt()
    {
        var moved = new AudioDevice("neu", "Lautsprecher (USB AUDIO CODEC)");
        Assert.Equal(moved, Settings.Relink(new("alt", "Lautsprecher (5- USB AUDIO CODEC)"), [Speaker, moved]));
    }

    [Fact]
    public void Bei_zwei_gleichen_Namen_bleibt_das_gemerkte_Geraet()
    {
        var old = new AudioDevice("alt", "Lautsprecher (USB AUDIO CODEC)");
        Assert.Equal(old, Settings.Relink(old, [new("1", "Lautsprecher (2- USB AUDIO CODEC)"), new("2", "Lautsprecher (3- USB AUDIO CODEC)")]));
    }

    [Fact]
    public void Vorhandene_ID_geht_vor() =>
        Assert.Equal(Speaker, Settings.Relink(Speaker, [new("neu", Speaker.Name), Speaker]));
}
