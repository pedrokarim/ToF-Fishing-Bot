using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Config.Net;
using ToF_Fishing_Bot;

static class Views
{
    static void Check(FrameworkElement element)
    {
        if (element.Visibility == Visibility.Collapsed) return;
        if (element is ScrollViewer scroll && scroll.Name != "PART_ContentHost" && scroll.ScrollableWidth > 1)
            throw new Exception($"Débordement de {scroll.ScrollableWidth} px");
        if (element is TextBlock text && text.DesiredSize.Height > text.ActualHeight + text.Margin.Top + text.Margin.Bottom + 1)
            throw new Exception($"Texte coupé {text.Text}");
        if (element is Panel panel && element is not Canvas && element.TemplatedParent == null)
        {
            var boxes = panel.Children.OfType<FrameworkElement>()
                .Where(c => c is not Canvas && c.Visibility == Visibility.Visible && c.ActualWidth > 0 && c.ActualHeight > 0)
                .Select(c => new Rect(c.TranslatePoint(new Point(), panel), c.RenderSize)).ToArray();
            foreach (var box in boxes)
                if (box.Left < -1 || box.Right > panel.ActualWidth + 1 || box.Bottom > panel.ActualHeight + 1 ||
                    boxes.Count(other => { var r = Rect.Intersect(box, other); return r.Width > 1 && r.Height > 1; }) > 1)
                    throw new Exception($"{panel.GetType()} {panel.Name} {box} / {panel.RenderSize}");
        }
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++)
            if (VisualTreeHelper.GetChild(element, i) is FrameworkElement child) Check(child);
    }

    static void Measure(Window window)
    {
        var root = (FrameworkElement)window.Content;
        foreach (int width in new[] {390, 1024, 1440})
        {
            var size = new Size(width - 16, 680);
            root.Measure(size);
            root.Arrange(new Rect(size));
            root.UpdateLayout();
            Check(root);
        }
    }

    internal static void Run(BitmapImage source)
    {
        string path = source.UriSource.LocalPath;
        Environment.CurrentDirectory = Directory.CreateTempSubdirectory("tof-checks").FullName;
        var attempts = new System.Collections.Generic.List<int>();
        var keyboard = new GameKeyboard((key, down) =>
        {
            if (down) return;
            attempts.Add(key);
            throw new System.ComponentModel.Win32Exception(5);
        });
        keyboard.Set(65, false);
        keyboard.Set(65, true);
        keyboard.Set(68, true);
        if (keyboard.Close()?.NativeErrorCode != 5 || keyboard.Close() != null ||
            !attempts.Order().SequenceEqual(new[] {65, 68})) throw new Exception("Échec du nettoyage");
        var denied = new GameKeyboard((_, _) => throw new System.ComponentModel.Win32Exception(5));
        try { denied.Set(65, true); throw new Exception("Refus attendu"); }
        catch (System.ComponentModel.Win32Exception) { }
        if (denied.Close() != null) throw new Exception("Touche jamais enfoncée");
        Console.WriteLine("Refus de commande et arrêt testés.");
        Console.WriteLine($"Élévation détectée pour le test : {ProcessLevel.Elevated(Environment.ProcessId)}");
        var app = new App();
        app.InitializeComponent();
        var main = new MainWindow();
        Measure(main);
        void Render(Window window, string name, int width, int height)
        {
            var root = (FrameworkElement)window.Content;
            root.Measure(new Size(width, height));
            root.Arrange(new Rect(0, 0, width, height));
            root.UpdateLayout();
            Check(root);
            if (root is ScrollViewer scroll) Console.WriteLine($"{name} défilement {scroll.ScrollableHeight}");
            var picture = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            var visual = new DrawingVisual();
            using (var context = visual.RenderOpen())
            {
                context.DrawRectangle(window.Background, null, new Rect(0,0,width,height));
                context.DrawRectangle(new VisualBrush(root) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0,0,width,height), Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, new Rect(0,0,width,height));
            }
            picture.Render(visual);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(picture));
            using var output = File.Create(Path.Combine(Path.GetTempPath(), "tof-" + name + ".png"));
            encoder.Save(output);
        }
        var demo = main.Sample();
        Measure(demo);
        demo.Detect(new(65, 65, 1460, 230));
        if (!demo.Confirm.IsEnabled) throw new Exception("Échec du mode d’essai");
        var image = new FormatConvertedBitmap(source, PixelFormats.Bgr32, null, 0);
        var overlay = new CalibrationWindow(image, 5);
        Measure(overlay);
        overlay.Detect(new(650, 80, 1100, 200));
        if (overlay.Confirm.IsEnabled) throw new Exception("Jauges absentes");
        Measure(overlay);
        overlay.Detect(new(455, 65, 1460, 230));
        if (!overlay.Confirm.IsEnabled) throw new Exception("Validation impossible");
        main.Save(overlay);
        var s = new ConfigurationBuilder<IAppSettings>().UseJsonFile("settings.json").Build();
        if (s.UpperLeftBarPoint_X != overlay.Points[0].X) throw new Exception("Sauvegarde impossible");
        SessionChecks.Run(s);
        var loaded = new MainWindow();
        loaded.Samples.Visibility = Visibility.Visible;
        var settings = new SettingsWindow(s);
        settings.User.Text = new string('9', 160);
        settings.Hook.Password = new string('x', 200);
        Render(settings, "settings", 464, 655);
        Render(loaded, "home", 454, 665);
        for (int i = 0; i < 2; i++)
        {
            Measure(loaded);
            loaded.SetRunning(true);
            loaded.Status.Content = "Attente du résultat";
            Measure(loaded);
            if (i == 1) Render(loaded, "live", 368, 433);
            loaded.SetRunning(false);
            settings.Notifications.IsExpanded = true;
            Measure(settings);
            Measure(demo);
            Measure(overlay);
            loaded.Mode.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        Console.WriteLine("Fenêtres mesurées et réglages relus.");
        var bot = new FishingThread(s, loaded.LeftBox, loaded.RightBox, loaded.FishDistance,
            loaded.LineDistance, loaded.Status, loaded.TrackImage, loaded.CursorImage, loaded.FishSignal, loaded.LineSignal, null);
        using var original = new System.Drawing.Bitmap(path);
        using var bitmap = new System.Drawing.Bitmap(original);
        if (CatchScreen.Detect(bitmap, new(0, 0, bitmap.Width, bitmap.Height)) == ResultView.Visible)
            throw new Exception("Résultat détecté en pleine pêche");
        using var frame = bot.ExtractCroppedFrame(bitmap);
        loaded.SetRunning(true);
        loaded.Status.Content = "Suivi de la cible";
        loaded.FishDistance.Content = "12,7";
        loaded.LineDistance.Content = "5,2";
        double target = bot.GetMiddleBarAveragePos(frame), cursor = bot.GetFishingCursorPos(frame);
        if (loaded.TrackImage.Source == null || loaded.CursorImage.Source == null) throw new Exception("Aperçu absent");
        Measure(loaded);
        Render(loaded, "track", 368, 433);
        loaded.SetRunning(false);
        Console.WriteLine($"Cible {target} / curseur {cursor}");
        if (target is < 310 or > 470 || cursor is < 570 or > 620) Environment.ExitCode = 1;
    }
}
