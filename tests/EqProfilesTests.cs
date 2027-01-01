namespace Flip.Tests;

public class EqProfilesTests
{
    [Theory]
    [InlineData("Gaming")]
    [InlineData("Mit Leerzeichen und ü")]
    [InlineData(null)]
    public void Geschriebenes_Profil_wird_wieder_erkannt(string? profile) =>
        Assert.Equal(profile, EqProfiles.ActiveIn(EqProfiles.ContentFor(profile).Split('\n')));

    [Fact]
    public void Geraeteauswahl_startet_aus_ihrem_eigenen_Ordner() =>
        Assert.Equal(@"C:\Program Files\EqualizerAPO",
            EqProfiles.StartInfoFor(@"C:\Program Files\EqualizerAPO\DeviceSelector.exe").WorkingDirectory);

    [Fact]
    public void Geraete_ID_ohne_Vorspann() =>
        Assert.Equal("{a61fe5f9-d058-474f-a988-08a55056d7ad}",
            EqProfiles.EndpointOf("{0.0.0.00000000}.{a61fe5f9-d058-474f-a988-08a55056d7ad}"));

    [Fact]
    public void Unbekanntes_Format_loest_keine_Warnung_aus() => Assert.True(EqProfiles.IsAttachedTo("unbekannt"));

    [Fact]
    public void Equalizer_APO_wird_einzeln_und_in_Listen_erkannt()
    {
        Assert.True(EqProfiles.MentionsApo(["{eacd2258-fcac-4ff4-b36d-419e924a6d79}"]));
        Assert.True(EqProfiles.MentionsApo([1, new[] { "{andere}", "{EC1CC9CE-FAED-4822-828A-82A81A6F018F}" }]));
        Assert.False(EqProfiles.MentionsApo([null, 1, "{andere}", new[] { "{andere}" }]));
    }
}
