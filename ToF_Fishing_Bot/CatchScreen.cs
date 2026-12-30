using System;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;

namespace ToF_Fishing_Bot;

internal enum ResultView { Unknown, Absent, Visible }

internal static class CatchScreen
{
    [StructLayout(LayoutKind.Sequential)]
    struct Bounds { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")]
    static extern bool GetClientRect(IntPtr window, out Bounds bounds);
    [DllImport("user32.dll")]
    static extern bool ClientToScreen(IntPtr window, ref Point origin);
    [DllImport("user32.dll")]
    static extern IntPtr WindowFromPoint(Point point);
    [DllImport("user32.dll", EntryPoint = "PostMessageW", SetLastError = true)]
    static extern bool PostMessage(IntPtr window, uint message, nuint buttons, nint coordinates);

    static Rectangle Client(IntPtr window)
    {
        Point origin = default;
        if (!GetClientRect(window, out var bounds) || !ClientToScreen(window, ref origin)) return Rectangle.Empty;
        return new Rectangle(origin.X, origin.Y, bounds.Right, bounds.Bottom);
    }

    static Point Prompt(Rectangle area) => new(area.Left + area.Width / 2, area.Top + (int)(area.Height * .906));

    internal static ResultView Inspect(Bitmap frame, IntPtr window, out Rectangle client)
    {
        client = Client(window);
        if (client.IsEmpty || WindowFromPoint(Prompt(client)) != window ||
            WindowFromPoint(new Point(client.Left + client.Width / 2, client.Top + client.Height / 2)) != window)
            return ResultView.Unknown;
        return Detect(frame, client);
    }

    internal static ResultView Detect(Bitmap frame, Rectangle area)
    {
        if (area.Height < 300 || area.Width < area.Height ||
            !new Rectangle(Point.Empty, frame.Size).Contains(area)) return ResultView.Unknown;
        int h = area.Height;
        var prompt = Prompt(area);
        // Le bord droit du médaillon est blanc et son intérieur coloré.
        int arcs = 0;
        for (int angle = -70; angle <= 70; angle += 5)
        {
            double a = angle * Math.PI / 180;
            Color Sample(double radius) => frame.GetPixel(prompt.X + (int)(radius * h * Math.Cos(a)),
                area.Top + h / 2 + (int)(radius * h * Math.Sin(a)));
            bool White(Color c) => c.R > 195 && c.G > 195 && c.B > 195 && Math.Abs(c.R - c.B) < 50;
            if ((White(Sample(.213)) || White(Sample(.23)) || White(Sample(.24))) &&
                !White(Sample(.18))) arcs++;
        }

        // Le texte clair doit traverser plusieurs parties du bandeau sombre.
        int sections = 0;
        for (int section = -3; section < 3; section++)
        {
            int light = 0, dark = 0;
            for (int x = 0; x < 20; x++)
            for (int y = -4; y <= 4; y++)
            {
                var pixel = frame.GetPixel(prompt.X + (int)((section * 20 + x) * h * .0024),
                    prompt.Y + (int)(y * h * .0025));
                if (pixel.R > 165 && pixel.G > 165 && pixel.B > 165) light++;
                if (pixel.R < 95 && pixel.G < 105 && pixel.B < 120) dark++;
            }
            if (light >= 5 && dark >= 45) sections++;
        }
        if (arcs >= 13 && sections >= 4) return ResultView.Visible;
        return arcs >= 10 || sections >= 4 ? ResultView.Unknown : ResultView.Absent;
    }

    internal static void Click(IntPtr window, Rectangle client)
    {
        var p = Prompt(client);
        if (client != Client(window) || WindowFromPoint(p) != window)
            throw new InvalidOperationException("La fenêtre du jeu a changé. Clic annulé.");
        nint location = ((p.Y - client.Top) << 16) | (p.X - client.Left);
        if (!PostMessage(window, 0x0201, 1, location) || !PostMessage(window, 0x0202, 0, location))
            throw new Win32Exception(Marshal.GetLastPInvokeError(), "Le jeu n’a pas reçu le clic de fermeture.");
    }
}
