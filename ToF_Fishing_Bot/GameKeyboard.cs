using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading;

namespace ToF_Fishing_Bot;

internal sealed class GameKeyboard
{
    readonly Action<int, bool> send;
    readonly HashSet<int> held = new();
    bool closed;

    [DllImport("user32.dll", EntryPoint = "PostMessageW", SetLastError = true)]
    static extern bool PostMessage(IntPtr window, uint message, nuint key, nint data);

    internal GameKeyboard(IntPtr? window, SessionLog? log = null) : this((key, down) =>
    {
        if (window == null) return;
        string action = $"{KeycodeHelper.KeycodeToString(key)} {(down ? "enfoncée" : "relâchée")}";
        if (PostMessage(window.Value, down ? 0x0100u : 0x0101u, (nuint)key, 0))
        {
            log?.Write(action);
            return;
        }
        int code = Marshal.GetLastPInvokeError();
        log?.Write($"Échec {action} (Windows {code})");
        string reason = code switch
        {
            5 => "Accès refusé. Vérifiez que le jeu et le bot ont le même niveau de privilèges.",
            1400 => "La fenêtre du jeu a disparu. Relancez la session.",
            _ => new Win32Exception(code).Message
        };
        throw new Win32Exception(code, $"Commande {KeycodeHelper.KeycodeToString(key)} refusée (Windows {code}). {reason}");
    }) { }

    internal GameKeyboard(Action<int, bool> send) => this.send = send;

    internal void Set(int key, bool down)
    {
        lock (held)
        {
            if (closed || held.Contains(key) == down) return;
            send(key, down);
            if (down) held.Add(key);
            else held.Remove(key);
        }
    }

    internal void Tap(int key)
    {
        Set(key, true);
        Thread.Sleep(25);
        Set(key, false);
        Thread.Sleep(25);
    }

    internal Win32Exception? Close()
    {
        lock (held)
        {
            if (closed) return null;
            closed = true;
            Win32Exception? failure = null;
            foreach (int key in held)
            {
                try { send(key, false); }
                catch (Win32Exception ex) { failure ??= ex; }
            }
            held.Clear();
            return failure;
        }
    }
}
