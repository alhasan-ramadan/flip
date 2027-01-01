# FLIP

**Fast Loudspeaker / In-ear Profiles.** Ein Symbol in der Taskleiste: Linksklick wechselt zwischen Lautsprecher und Kopfhörer, Rechtsklick wählt das Klangprofil für den Kopfhörer (über [Equalizer APO](https://sourceforge.net/projects/equalizerapo/)).

## Starten

1. `Flip.exe` vom [neuesten Release](https://github.com/alhasan-ramadan/flip/releases/latest) laden und in einen festen Ordner legen, denn der Autostart merkt sich den Pfad.
2. Falls noch nicht vorhanden, die [.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/10.0) installieren.
3. `Flip.exe` doppelklicken. Die Datei ist nicht signiert, deshalb kann Windows beim ersten Start warnen. Die SHA-256-Prüfsumme liegt als `Flip.exe.sha256` beim Release.

Beim ersten Start schaltet sich der Autostart ein; im Menü lässt er sich abschalten.

## Bedienung

- **Symbol:** Lautsprecher oder Kopfhörer, je nachdem, was gerade spielt. Grau heißt: Ein drittes Gerät ist Standard, etwa eine Bluetooth-Box.
- **Linksklick:** wechselt. FLIP stellt alle drei Windows-Rollen um (Standard, Multimedia, Kommunikation). Programme, die auf „Standard“ stehen, wechseln also mit, auch Discord.
- **Rechtsklick:** Lautsprecher oder Kopfhörer direkt wählen, Klangprofil am Kopfhörer, „Geräte festlegen“, „Mit Windows starten“, „Beenden“.
- **Erster Start:** Kopfhörer wird das Gerät für Kommunikation, Lautsprecher das Standardgerät oder, wenn beides dasselbe ist, das nächste Gerät. Ton über HDMI/DisplayPort (Monitore) kommt nur in Frage, wenn es nichts anderes gibt. Unter „Geräte festlegen“ lässt sich das ändern.
- **Neue Geräte-ID:** Nach einem Treiber-Update oder an einem anderen USB-Anschluss legt Windows ein Gerät manchmal mit neuer ID an. FLIP findet es dann am Namen wieder (ohne die Nummer davor, also „5- USB AUDIO CODEC“ wie „USB AUDIO CODEC“), solange genau ein aktives Gerät so heißt.

Neue Symbole legt Windows zuerst in den Überlauf (^ neben der Uhr). Zum Anheften in die Taskleiste ziehen.

## Updates

Gibt es eine neue Version, meldet FLIP das einmal. Installiert wird sie erst, wenn du im Menü auf „Version … installieren“ klickst: FLIP lädt sie vom GitHub-Release, prüft die Prüfsumme und ob sie startet, tauscht die `Flip.exe` aus und startet neu. Geht etwas schief, bleibt die alte Version. Abschalten lässt sich das Nachsehen im Menü mit „Neue Versionen melden“.

## Klangprofile einrichten

Ohne diesen Schritt funktioniert nur das Umschalten.

1. Equalizer APO installieren und im „Device Selector“ den Kopfhörer anhaken, dann neu starten.
2. Im Konfigurationsordner (`C:\Program Files\EqualizerAPO\config`) einen Ordner `flip` anlegen und die Profile als `.txt` hineinlegen. Der Dateiname ist der Name im Menü. Beispiele liegen in [`beispiele/flip`](beispiele/flip).
3. In `config.txt` den Kopfhörer eintragen und die Datei einbinden, die FLIP schreibt:

   ```
   Device: USB AUDIO CODEC Lautsprecher
   Include: flip-aktiv.txt
   ```

   Hinter `Device:` stehen Wörter aus Gerätename und Anschluss, so wie die Soundeinstellungen sie zeigen; alle müssen vorkommen. Das übersteht neue Geräte-IDs. Eine feste GUID geht auch (der Teil der Geräte-ID nach dem Punkt; `Flip.exe --dump` zeigt alle IDs), ist aber nach einem Treiber-Update weg.

   Nach einem Treiber-Update, das Windows die Geräte neu anlegen lässt, muss der Kopfhörer im „Device Selector“ erneut angehakt werden. FLIP meldet das einmal pro neuer ID und zeigt im Menü „Klang wirkt nicht: Equalizer APO einrichten …“; ein Klick darauf öffnet den „Device Selector“.

FLIP ändert nur `flip-aktiv.txt`. Equalizer APO merkt die Änderung und lädt sofort neu, ohne Neustart.

Die Beispiele gehören zu In-Ears KZ ZS10 Pro: `Neutral.txt` ist die Klangkorrektur von [AutoEq](https://github.com/jaakkopasanen/AutoEq) (Messung crinacle), `Gaming.txt` nimmt zusätzlich Bass unter 150 Hz weg und hebt 2,8 und 5 kHz an, wo Schritte und Nachladen liegen. Für andere Kopfhörer bei AutoEq das eigene Modell suchen und dessen `ParametricEQ.txt` nehmen.

## Kommandozeile

Gut für Tastenkürzel: eine Verknüpfung auf `Flip.exe --toggle` anlegen (Desktop oder Startmenü) und in deren Eigenschaften eine Tastenkombination setzen.

| Aufruf | Wirkung |
| --- | --- |
| `Flip.exe --toggle` | zwischen Lautsprecher und Kopfhörer wechseln |
| `Flip.exe --profile Gaming` | Klangprofil wählen; `--profile off` schaltet es aus |
| `Flip.exe --dump` | Geräte, Rollen und Profile ausgeben |
| `Flip.exe --update` | die neueste Version installieren |

## Dateien

- `%LOCALAPPDATA%\Flip\settings.json`: die beiden Geräte und der Stand der Update-Suche
- `%LOCALAPPDATA%\Flip\flip.log`: Protokoll, begrenzt auf 256 KB
- `flip-aktiv.txt` im Konfigurationsordner von Equalizer APO: das aktive Profil
- Autostart: Aufgabe `Flip` in der Aufgabenplanung („Bei Anmeldung“, 10 s Verzögerung, nur dein Benutzer, normale Rechte)

## Im Hintergrund

Ein Programm ohne Fenster: `Flip.exe`, rund 6 bis 8 MB eigener Speicher (Task-Manager, Spalte „Arbeitsspeicher“). Solange nichts passiert, rechnet es nicht: Windows meldet Gerätewechsel von selbst. Kein Dienst, kein Treiber. Ins Netz geht FLIP nur, um höchstens einmal am Tag bei GitHub nach einer neuen Version zu sehen.

Das Standardgerät setzt FLIP über `IPolicyConfig`. Die Schnittstelle ist nicht dokumentiert, die Soundeinstellungen von Windows nutzen aber dieselbe.

## Entfernen

Im Menü „Mit Windows starten“ abschalten und „Beenden“ wählen. Danach diesen Ordner und `%LOCALAPPDATA%\Flip` löschen und in `config.txt` die Zeile `Include: flip-aktiv.txt` entfernen.

## Bauen

```powershell
.\build.ps1
```

Braucht nur das .NET-10-SDK und lädt nichts herunter; das Ergebnis liegt in `dist\Flip.exe`. Die Tests laufen mit `dotnet run --project tests` und laden dafür beim ersten Mal xUnit von NuGet.

GitHub baut und testet jeden Pull Request und jeden Push auf `main`. Für ein Release die `<Version>` in `Flip.csproj` erhöhen und den passenden Tag pushen, zum Beispiel `v0.2.0`; GitHub testet, baut und veröffentlicht dann die `Flip.exe`.
