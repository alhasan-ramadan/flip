using System.Diagnostics;
using System.Security;
using Microsoft.Win32;

namespace Flip;

/// <summary>
/// Klangprofile für Equalizer APO. Jede .txt-Datei in config\flip ist ein Profil. FLIP schreibt nur
/// config\flip-aktiv.txt, die das gewählte Profil einbindet; für welches Gerät das gilt, legt die
/// config.txt fest (siehe README).
/// </summary>
static class EqProfiles
{
    const string ProfileFolder = "flip";
    const string ActiveFile = "flip-aktiv.txt";

    /// <summary>Konfigurationsordner von Equalizer APO, null wenn es nicht installiert ist.</summary>
    static string? ConfigFolder()
    {
        using var key = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)
            .OpenSubKey(@"SOFTWARE\EqualizerAPO");
        string folder = key?.GetValue("ConfigPath") as string
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "EqualizerAPO", "config");
        return Directory.Exists(folder) ? folder : null;
    }

    public static bool IsSetUp => ConfigFolder() is { } folder && Directory.Exists(Path.Combine(folder, ProfileFolder));

    public static List<string> List()
    {
        if (ConfigFolder() is not { } folder || !Directory.Exists(Path.Combine(folder, ProfileFolder)))
            return [];
        return Directory.GetFiles(Path.Combine(folder, ProfileFolder), "*.txt")
            .Select(file => Path.GetFileNameWithoutExtension(file))
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>Name des eingebundenen Profils, null = aus.</summary>
    public static string? Active()
    {
        if (ConfigFolder() is not { } folder || !File.Exists(Path.Combine(folder, ActiveFile)))
            return null;
        try
        {
            return ActiveIn(File.ReadAllLines(Path.Combine(folder, ActiveFile)));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Write($"Klangprofil nicht lesbar: {ex.Message}");
            return null;
        }
    }

    internal static string? ActiveIn(IEnumerable<string> lines)
    {
        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (trimmed.StartsWith("Include:", StringComparison.OrdinalIgnoreCase))
                return Path.GetFileNameWithoutExtension(trimmed["Include:".Length..].Trim());
        }
        return null;
    }

    /// <summary>Bindet ein Profil ein (null = aus). Equalizer APO merkt die Änderung und lädt sofort neu.</summary>
    public static void SetActive(string? profile)
    {
        string folder = ConfigFolder() ?? throw new IOException("Equalizer APO ist nicht installiert.");
        File.WriteAllText(Path.Combine(folder, ActiveFile), ContentFor(profile));
    }

    internal static string ContentFor(string? profile) => profile is null
        ? "# Von FLIP geschrieben: Klangprofil aus.\n"
        : $"# Von FLIP geschrieben: aktives Klangprofil.\nInclude: {ProfileFolder}\\{profile}.txt\n";

    // Unter diesen Klassen-IDs trägt sich Equalizer APO bei einem Gerät ein (vor und nach dem Mischen).
    static readonly string[] ApoClasses = ["{EACD2258-FCAC-4FF4-B36D-419E924A6D79}", "{EC1CC9CE-FAED-4822-828A-82A81A6F018F}"];

    /// <summary>
    /// Ist Equalizer APO für dieses Wiedergabegerät eingerichtet? Legt Windows ein Gerät mit neuer ID an, fehlt
    /// der Eintrag, und Klangprofile bleiben ohne Wirkung. Im Zweifel true, damit keine falsche Warnung kommt.
    /// </summary>
    public static bool IsAttachedTo(string deviceId)
    {
        if (EndpointOf(deviceId) is not { } endpoint)
            return true;
        try
        {
            using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var known = machine.OpenSubKey($@"SOFTWARE\EqualizerAPO\Child APOs\{endpoint}");
            if (known is not null)
                return true;
            using var effects = machine.OpenSubKey($@"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render\{endpoint}\FxProperties");
            return effects is not null && MentionsApo(effects.GetValueNames().Select(name => effects.GetValue(name)));
        }
        catch (Exception ex) when (ex is SecurityException or UnauthorizedAccessException or IOException)
        {
            Log.Write($"Equalizer APO nicht prüfbar: {ex.Message}");
            return true;
        }
    }

    /// <summary>Der Teil der Geräte-ID nach dem Punkt: {0.0.0.00000000}.{guid} -> {guid}.</summary>
    internal static string? EndpointOf(string deviceId)
    {
        int dot = deviceId.LastIndexOf(".{", StringComparison.Ordinal);
        return dot < 0 ? null : deviceId[(dot + 1)..];
    }

    /// <summary>Registry-Werte sind einzelne Klassen-IDs oder Listen davon.</summary>
    internal static bool MentionsApo(IEnumerable<object?> values) =>
        values.SelectMany(value => value as string[] ?? [value as string ?? ""])
            .Any(text => ApoClasses.Any(apo => text.Contains(apo, StringComparison.OrdinalIgnoreCase)));

    /// <summary>Ein Klangprofil ist gewählt, greift am Kopfhörer aber nicht.</summary>
    public static bool IsIneffective(AudioDevice? headphones) =>
        headphones is not null && IsSetUp && Active() is not null && !IsAttachedTo(headphones.Id);

    /// <summary>Die Geräteauswahl findet ihre Qt-Dateien nur, wenn sie aus ihrem eigenen Ordner startet.</summary>
    internal static ProcessStartInfo StartInfoFor(string selector) =>
        new(selector) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(selector) };

    /// <summary>Die Geräteauswahl von Equalizer APO, null wenn sie fehlt.</summary>
    public static string? DeviceSelector =>
        ConfigFolder() is { } folder && Path.GetDirectoryName(folder.TrimEnd('\\')) is { } parent
            ? new[] { "DeviceSelector.exe", "Configurator.exe" }.Select(name => Path.Combine(parent, name)).FirstOrDefault(File.Exists)
            : null;
}
