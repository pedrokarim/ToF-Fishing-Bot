using System;
using System.IO;

namespace ToF_Fishing_Bot;

internal sealed class SessionLog(string? directory = null) : IDisposable
{
    internal static string Folder => Path.Combine(Environment.GetFolderPath(
        Environment.SpecialFolder.LocalApplicationData), "ToF_Fishing_Bot", "Logs");
    readonly object gate = new();
    StreamWriter? writer;
    long next;

    internal void Start(GameBindings keys, IAppSettings s)
    {
        Directory.CreateDirectory(directory ?? Folder);
        writer = new StreamWriter(Path.Combine(directory ?? Folder, $"session-{DateTime.Now:yyyyMMdd-HHmmss-fff}.log"))
            { AutoFlush = true };
        string Name(int key) => KeycodeHelper.KeycodeToString(key);
        Write($"{keys.Source} | gauche={Name(keys.Left)} droite={Name(keys.Right)} ferrage={Name(keys.Capture)} fermeture=clic relance automatique={s.AutoRestart}");
        Write($"Délais (ms) | latence={s.Delay_LagCompensation} capture={s.Delay_FishCapture} fermeture={s.Delay_DismissFishCaptureDialogue} relance={s.Delay_Restart}");
    }

    internal void Sample(long now, bool fish, bool line, double target, double cursor)
    {
        if (now < next) return;
        next = now + 1000;
        string Position(double value) => value > 0 ? value.ToString("0.#") : "absent";
        Write($"Mesure | poisson={fish} ligne={line} cible={Position(target)} curseur={Position(cursor)}");
    }

    internal void Write(string message)
    {
        lock (gate)
        {
            try { writer?.WriteLine($"{DateTime.Now:HH:mm:ss.fff}  {message}"); }
            catch (IOException) { Dispose(); }
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            try { writer?.Dispose(); } catch (IOException) { }
            writer = null;
        }
    }
}
