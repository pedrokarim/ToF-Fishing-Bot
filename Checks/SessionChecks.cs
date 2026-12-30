using System;
using System.IO;
using System.Linq;
using ToF_Fishing_Bot;

internal static class SessionChecks
{
    internal static void Run(IAppSettings settings)
    {
        var local = GameBindings.Read(settings);
        Console.WriteLine($"Profil local {local.Source} | {local.Left} {local.Right} {local.Capture}");
        var keys = GameBindings.Parse([
            "AxisMappings=(AxisName=\"MoveRight\",Scale=-1.000000,Key=Q)",
            "AxisMappings=(AxisName=\"MoveRight\",Scale=1.000000,Key=d)",
            "AxisMappings=(AxisName=\"MoveRight\",Scale=1.000000,Key=Gamepad_LeftX)",
            "ActionMappings=(ActionName=\"WeaponSkill\",Key=Ampersand)",
            "ActionMappings=(ActionName=\"WeaponSkill\",bAlt=True,Key=F)",
            "ActionMappings=(ActionName=\"UI_SelfMenu\",Key=Escape)",
            "ActionMappings=(ActionName=\"Cancel\",Key=Tilde)"]);
        if (keys.Left != 81 || keys.Right != 68 || keys.Capture != 49 ||
            !keys.Valid() || GameBindings.Parse([]).Valid()) throw new Exception("Import incorrect");
        using (var log = new SessionLog(Environment.CurrentDirectory))
        {
            log.Start(keys, settings);
            for (int i = 0; i < 3000; i += 10) log.Sample(i, true, true, 120, 80);
        }
        if (File.ReadLines(Directory.GetFiles(".", "*.log").Single()).Count(l => l.Contains("Mesure")) != 3)
            throw new Exception("Fréquence du journal");
        var cycle = new FishingCycle(settings);
        void Step(long t, bool fish, bool line, bool track, Command expected = Command.None)
        {
            if (cycle.Update(t, fish, line, track) != expected) throw new Exception($"Commande imprévue à {t}");
        }
        Step(0, true, true, true);
        Step(125, true, true, true);
        Step(140, false, false, false);
        Step(200, true, true, true);
        if (cycle.State != Phase.Tracking) throw new Exception("Suivi perdu");
        Step(6010, false, false, false);
        Step(6600, false, false, false);
        if (cycle.State != Phase.Waiting) throw new Exception("Perte des jauges");
        Step(7000, true, true, true);
        Step(7150, true, true, true);
        Step(12500, false, true, true);
        Step(12900, false, true, true);
        Step(15910, false, true, false, Command.Capture);
        Step(22000, false, false, false);
        Step(25000, false, false, false);
        if (cycle.State != Phase.Result) throw new Exception("Le résultat doit être attendu");
        void Result(long t, ResultView result, Command expected = Command.None)
        {
            if (cycle.Update(t, false, false, false, result) != expected)
                throw new Exception($"Résultat imprévu à {t}");
        }
        Result(25100, ResultView.Visible);
        Result(25200, ResultView.Absent);
        Result(25300, ResultView.Visible);
        Result(25700, ResultView.Visible, Command.Dismiss);
        Result(28000, ResultView.Visible);
        Result(28100, ResultView.Absent);
        Result(29800, ResultView.Unknown);
        Result(30000, ResultView.Absent);
        Result(32100, ResultView.Absent, Command.Restart);
        Result(35000, ResultView.Absent);
        cycle = new FishingCycle(settings);
        Result(0, ResultView.Visible);
        Result(4100, ResultView.Visible, Command.Dismiss);
        Result(8000, ResultView.Visible);
        Result(8200, ResultView.Absent);
        Result(10300, ResultView.Absent, Command.Restart);
        settings.AutoRestart = false;
        cycle = new FishingCycle(settings);
        Result(0, ResultView.Visible);
        Result(4200, ResultView.Visible);
        if (cycle.State != Phase.Waiting) throw new Exception("Relance désactivée");
        settings.AutoRestart = true;
        if (Environment.GetEnvironmentVariable("TOF_TEST_SCREEN") is string file)
        {
            using var image = new System.Drawing.Bitmap(file);
            foreach (int width in new[] {1280, 1920, 2048, 2560})
            {
                using var resized = new System.Drawing.Bitmap(image, width, width * 9 / 16);
                var view = CatchScreen.Detect(resized, new(0, 0, resized.Width, resized.Height));
                Console.WriteLine($"Résultat {width} {view}");
                if (view != ResultView.Visible) throw new Exception("Résultat manqué");
            }
        }
        using var mask = OpenCvSharp.Mat.Zeros(9, 628, OpenCvSharp.MatType.CV_8UC1).ToMat();
        if (FishingThread.FindBand(mask, false) != 0) throw new Exception("Curseur fantôme");
        for (int y = 0; y < 9; y++) mask.Set(y, 312, (byte)255);
        if (FishingThread.FindBand(mask, false) != 312 || FishingThread.FindBand(mask, true) != 0)
            throw new Exception("Curseur fin");
        for (int y = 0; y < 9; y++)
            for (int x = 70; x < 140; x++)
                if (x < 100 || x > 105) mask.Set(y, x, (byte)255);
        if (FishingThread.FindBand(mask, true) != 104.5) throw new Exception("Cible traversée");
        Console.WriteLine("Import, pertes de piste, ferrage, cible traversée et curseur fin testés.");
    }
}
