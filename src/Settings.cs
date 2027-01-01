using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Flip;

/// <summary>Einstellungen in %LOCALAPPDATA%\Flip\settings.json.</summary>
sealed class Settings
{
    /// <summary>Datenordner. Nur die Tests setzen ihn um, bevor etwas geladen wird.</summary>
    public static string Folder { get; set; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Flip");
    static string FilePath => Path.Combine(Folder, "settings.json");

    public AudioDevice? Speaker { get; set; }
    public AudioDevice? Headphones { get; set; }

    /// <summary>Beim ersten Start wird der Autostart einmal eingeschaltet.</summary>
    public bool FirstRunDone { get; set; }

    /// <summary>Einmal am Tag bei GitHub nachsehen, ob es eine neue Version gibt.</summary>
    public bool CheckForUpdates { get; set; } = true;
    public DateTime LastUpdateCheck { get; set; }
    /// <summary>Neueste bekannte Version und die, für die schon eine Meldung kam.</summary>
    public string? LatestVersion { get; set; }
    public string? AnnouncedVersion { get; set; }

    /// <summary>ID des Kopfhörers, für den schon gemeldet wurde, dass Equalizer APO dort nicht greift.</summary>
    public string? EqualizerWarnedFor { get; set; }

    public static Settings Load()
    {
        try
        {
            return File.Exists(FilePath) ? JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new() : new();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            Log.Write($"Einstellungen nicht lesbar: {ex.Message}");
            // Nicht als ersten Start behandeln, sonst ginge ein abgeschalteter Autostart wieder an.
            return new() { FirstRunDone = true };
        }
    }

    public void Save() =>
        DataFile.TryWrite(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));

    /// <summary>
    /// Ergänzt fehlende Geräte: Kopfhörer = das Gerät für Kommunikation (Discord, Teams), Lautsprecher =
    /// das Standardgerät, falls es ein anderes ist, sonst das nächste. Monitor-Ton über HDMI kommt nur
    /// in Frage, wenn es nichts anderes gibt. Im Menü änderbar.
    /// </summary>
    public bool FillMissingDevices()
    {
        if (Speaker is not null && Headphones is not null)
            return false;
        try
        {
            var outputs = Audio.ActiveOutputs();
            var candidates = outputs.Where(d => !Audio.IsDisplayAudio(d.Id)).ToList();
            if (candidates.Count == 0)
                candidates = outputs;
            AudioDevice? Find(string? id) => candidates.FirstOrDefault(d => d.Id == id);
            var (speaker, headphones) = (Speaker, Headphones);

            if (Headphones is null)
            {
                var communication = Find(Audio.DefaultOutput(Audio.RoleCommunications));
                Headphones = communication is not null && communication.Id != Speaker?.Id
                    ? communication
                    : candidates.FirstOrDefault(d => d.Id != Speaker?.Id);
            }
            if (Speaker is null)
            {
                var console = Find(Audio.DefaultOutput());
                Speaker = console is not null && console.Id != Headphones?.Id
                    ? console
                    : candidates.FirstOrDefault(d => d.Id != Headphones?.Id);
            }
            return Speaker != speaker || Headphones != headphones;
        }
        catch (COMException ex)
        {
            Log.Write($"Geräte nicht lesbar: {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// Findet ein gemerktes Gerät wieder, wenn Windows es mit neuer ID angelegt hat: nach einem Treiber-Update
    /// oder an einem anderen USB-Anschluss. Erkannt am Namen ohne die Nummer, die Windows davorsetzt
    /// („5- USB AUDIO CODEC“), und nur, wenn genau ein aktives Gerät so heißt.
    /// </summary>
    public bool RelinkMovedDevices()
    {
        try
        {
            if ((Speaker is null || Audio.IsActive(Speaker.Id)) && (Headphones is null || Audio.IsActive(Headphones.Id)))
                return false;
            var outputs = Audio.ActiveOutputs();
            var (speaker, headphones) = (Speaker, Headphones);
            (Speaker, Headphones) = (Relink(Speaker, outputs), Relink(Headphones, outputs));
            return Speaker != speaker || Headphones != headphones;
        }
        catch (COMException ex)
        {
            Log.Write($"Geräte nicht lesbar: {ex.Message}");
            return false;
        }
    }

    /// <summary>Das gemerkte Gerät selbst oder, wenn seine ID fehlt, das einzige aktive Gerät mit diesem Namen.</summary>
    internal static AudioDevice? Relink(AudioDevice? device, List<AudioDevice> outputs)
    {
        if (device is null || outputs.Any(d => d.Id == device.Id))
            return device;
        var matches = outputs.Where(d => WithoutNumber(d.Name) == WithoutNumber(device.Name)).ToList();
        if (matches.Count != 1)
            return device;
        Log.Write($"Wiedergefunden: {device.Name} -> {matches[0].Name} ({matches[0].Id})");
        return matches[0];
    }

    static string WithoutNumber(string name) => Regex.Replace(name, @"\(\d+- ", "(");
}

/// <summary>Schreibt Datendateien so, dass ein Absturz mittendrin die alte Fassung heil lässt.</summary>
static class DataFile
{
    static readonly Lock writing = new();

    /// <summary>Schreibt erst eine Nebendatei und tauscht sie dann aus; false, wenn das nicht geht.</summary>
    public static bool TryWrite(string path, string text)
    {
        try
        {
            lock (writing)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                string temp = path + ".tmp";
                using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    stream.Write(Encoding.UTF8.GetBytes(text));
                    stream.Flush(flushToDisk: true);
                }
                File.Move(temp, path, overwrite: true);
            }
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Write($"{Path.GetFileName(path)} nicht speicherbar: {ex.Message}");
            return false;
        }
    }
}

/// <summary>
/// Autostart als Aufgabe „Flip“ in der Aufgabenplanung: bei der Anmeldung, nur für den eigenen
/// Benutzer, ohne Admin-Rechte. Gleicher Weg wie bei JUICE, weil Windows 11 Build 26300 den
/// Run-Schlüssel beim Anmelden übersprungen hat.
/// </summary>
static class Autostart
{
    const string TaskName = "Flip";
    const int CreateOrUpdate = 6, InteractiveToken = 3;

    static string ExePath => Environment.ProcessPath!;

    public static bool IsEnabled
    {
        get
        {
            try
            {
                dynamic task = TaskFolder().GetTask(TaskName);
                return (bool)task.Enabled && ((string)task.Xml).Contains(SecurityElement.Escape(ExePath));
            }
            catch (Exception ex) when (ex is FileNotFoundException or COMException)
            {
                return false;
            }
        }
    }

    public static void Set(bool enabled)
    {
        try
        {
            if (enabled)
                TaskFolder().RegisterTask(TaskName, TaskXml(), CreateOrUpdate, null, null, InteractiveToken, null);
            else
                TaskFolder().DeleteTask(TaskName, 0);
            Log.Write($"Autostart {(enabled ? "an" : "aus")}: {ExePath}");
        }
        catch (Exception ex) when (ex is FileNotFoundException or COMException)
        {
            Log.Write($"Autostart {(enabled ? "an" : "aus")} fehlgeschlagen: {ex.Message}");
        }
    }

    static dynamic TaskFolder()
    {
        dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", throwOnError: true)!)!;
        service.Connect();
        return service.GetFolder(@"\");
    }

    // 10 s Verzögerung, damit die Taskleiste steht, bevor das Symbol kommt. Priorität 7 ist der
    // Standard der Aufgabenplanung (unter normal), für ein Tool im Hintergrund passend.
    static string TaskXml()
    {
        string user = SecurityElement.Escape($@"{Environment.UserDomainName}\{Environment.UserName}");
        return $"""
            <?xml version="1.0" encoding="UTF-16"?>
            <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
              <RegistrationInfo><Description>FLIP: Umschalter zwischen Lautsprecher und Kopfhörer in der Taskleiste.</Description></RegistrationInfo>
              <Triggers><LogonTrigger><Enabled>true</Enabled><UserId>{user}</UserId><Delay>PT10S</Delay></LogonTrigger></Triggers>
              <Principals><Principal id="Author"><UserId>{user}</UserId><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal></Principals>
              <Settings>
                <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
                <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
                <Priority>7</Priority>
              </Settings>
              <Actions Context="Author"><Exec><Command>{SecurityElement.Escape(ExePath)}</Command></Exec></Actions>
            </Task>
            """;
    }
}

static class Log
{
    static readonly string FilePath = Path.Combine(Settings.Folder, "flip.log");
    const long MaxBytes = 256 * 1024;
    static readonly Lock writing = new();

    public static void Write(string message)
    {
        try
        {
            lock (writing)
            {
                Directory.CreateDirectory(Settings.Folder);
                var info = new FileInfo(FilePath);
                if (info.Exists && info.Length > MaxBytes)
                {
                    var lines = File.ReadAllLines(FilePath);
                    File.WriteAllLines(FilePath, lines[(lines.Length / 2)..]);
                }
                File.AppendAllText(FilePath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {message}{Environment.NewLine}");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Protokoll ist nur zur Fehlersuche da.
        }
    }
}
