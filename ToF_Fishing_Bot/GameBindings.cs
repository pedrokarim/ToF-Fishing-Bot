using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Input;

namespace ToF_Fishing_Bot;

internal record GameBindings(int Left, int Right, int Capture, string Source)
{
    internal static GameBindings Read(IAppSettings s, bool? automatic = null)
    {
        if (!(automatic ?? s.ImportBindings))
            return new(s.KeyCode_MoveLeft, s.KeyCode_MoveRight, s.KeyCode_FishCapture,
                "Touches manuelles");
        try
        {
            string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var files = from folder in new[] { "Hotta", "HottaGame" }
                        from profile in new[] { "Saved_Global", "Saved", "Saved_Epic" }
                        let path = Path.Combine(root, folder, profile, "Config", "WindowsNoEditor", "Input.ini")
                        where File.Exists(path) && new FileInfo(path).Length > 4
                        orderby File.GetLastWriteTimeUtc(path) descending
                        select path;
            var file = files.FirstOrDefault();
            if (file != null) return Parse(File.ReadLines(file));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return new(0, 0, 0, "Input.ini inaccessible");
    }

    static int Code(string name)
    {
        if (name.Length == 1 && char.IsAsciiLetterOrDigit(name[0])) return char.ToUpperInvariant(name[0]);
        string[] digits = ["Zero", "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine"];
        int digit = Array.IndexOf(digits, name);
        if (digit >= 0) return 48 + digit;
        if (name.StartsWith("NumPad") && Array.IndexOf(digits, name[6..]) is int index && index >= 0)
            return 96 + index;
        return name switch
        {
            "Ampersand" => 49, "E_AccentAigu" => 50, "Quote" => 51, "Apostrophe" => 52,
            "Tilde" => 192, "SpaceBar" => 32, "Escape" => 27,
            _ => Enum.TryParse<Key>(name, true, out var key) && Enum.IsDefined(key)
                ? KeyInterop.VirtualKeyFromKey(key) : 0
        };
    }

    internal static GameBindings Parse(IEnumerable<string> lines)
    {
        int left = 0, right = 0, skill = 0, reel = 0;
        foreach (var raw in lines)
        {
            string line = raw.Trim().TrimStart('+');
            string Field(string name) => Regex.Match(line, name + @"=([^,)]+)", RegexOptions.IgnoreCase)
                .Groups[1].Value.Trim().Trim('"');
            if (!line.StartsWith("AxisMappings=") && !line.StartsWith("ActionMappings=")) continue;
            if (Regex.IsMatch(line, @"b(Shift|Ctrl|Alt|Cmd)=True", RegexOptions.IgnoreCase)) continue;
            int code = Code(Field("Key"));
            if (code == 0) continue;
            if (Field("AxisName") == "MoveRight" &&
                double.TryParse(Field("Scale"), NumberStyles.Float, CultureInfo.InvariantCulture, out var scale))
            {
                if (scale < 0) left = code;
                if (scale > 0) right = code;
            }
            switch (Field("ActionName"))
            {
                case "WeaponSkill": skill = code; break;
                case "FishCapture": case "ReelIn": reel = code; break;
            }
        }
        // shortcut: sans action de pêche explicite, vérifier WeaponSkill si le raccourci affiché en jeu diffère.
        return new(left, right, reel != 0 ? reel : skill, reel != 0 ? "Input.ini" : "Input.ini · ferrage estimé via WeaponSkill");
    }

    internal bool Valid()
    {
        var codes = new[] { Left, Right, Capture };
        return codes.All(k => k > 0) && codes.Distinct().Count() == codes.Length &&
            Left != 27 && Right != 27 && Capture != 27;
    }
}
