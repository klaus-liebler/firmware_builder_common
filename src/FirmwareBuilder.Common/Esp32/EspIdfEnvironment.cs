namespace FirmwareBuilder.Common.Esp32;

// Die ESP-IDF-Werkzeuge (esptool, idf.py, das Python der IDF) stehen nur in einer Konsole bereit, in der
// vorher export.bat lief. Statt das dem Benutzer zu ueberlassen: fehlt esptool im PATH, fuehrt Ensure()
// export.bat einmal aus und uebernimmt die damit gesetzten Umgebungsvariablen in diesen Prozess --
// alle danach gestarteten Werkzeuge (auch idf.py ueber Esp32FirmwareBuildService) laufen dann in der
// richtigen Umgebung. Ein in der Konsole schon aktiviertes ESP-IDF bleibt unberuehrt.
public static class EspIdfEnvironment
{
    private static bool ensured;
    private static readonly object gate = new();

    public static void Ensure()
    {
        lock (gate)
        {
            if (ensured) return;
            if (OnPath("esptool.exe") || OnPath("esptool"))
            {
                ensured = true;
                return;
            }
            var idf = Environment.GetEnvironmentVariable("IDF_PATH");
            if (string.IsNullOrEmpty(idf))
            {
                throw new InvalidOperationException("esptool nicht gefunden und IDF_PATH nicht gesetzt -- ESP-IDF installieren und IDF_PATH auf die Installationswurzel setzen (enthaelt export.bat).");
            }
            var exportBat = Path.Combine(idf, "export.bat");
            if (!File.Exists(exportBat))
            {
                throw new InvalidOperationException($"IDF_PATH zeigt auf \"{idf}\", dort gibt es aber keine export.bat.");
            }
            Console.WriteLine($"ESP-IDF-Umgebung nicht aktiv -- fuehre {exportBat} aus ...");
            // export.bat schreibt Hinweise auf stdout; die verwerfen, danach die Umgebung mit "set" ausgeben
            var output = ProcessRunner.Run("cmd.exe", ["/d", "/c", $"\"{exportBat}\" >nul 2>&1 && set"], idf);
            int n = 0;
            foreach (var line in output.Split('\n'))
            {
                var l = line.TrimEnd('\r');
                int eq = l.IndexOf('=');
                if (eq <= 0) continue;
                var key = l[..eq];
                var value = l[(eq + 1)..];
                if (Environment.GetEnvironmentVariable(key) == value) continue;
                Environment.SetEnvironmentVariable(key, value);
                n++;
            }
            if (!OnPath("esptool.exe") && !OnPath("esptool"))
            {
                throw new InvalidOperationException($"Nach {exportBat} ist esptool immer noch nicht im PATH -- ESP-IDF-Werkzeuge mit install.bat installieren.");
            }
            Console.WriteLine($"ESP-IDF-Umgebung uebernommen ({n} Variablen).");
            ensured = true;
        }
    }

    private static bool OnPath(string file)
    {
        var path = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var dir in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                if (File.Exists(Path.Combine(dir.Trim('"'), file))) return true;
            }
            catch (ArgumentException)
            {
                // ungueltiger Eintrag im PATH
            }
        }
        return false;
    }
}
