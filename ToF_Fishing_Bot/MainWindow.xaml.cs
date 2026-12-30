using Config.Net;
using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Pixel = System.Drawing.Point;
using Drawing = System.Drawing;

namespace ToF_Fishing_Bot;

public partial class MainWindow : Window
{
    readonly IAppSettings settings = new ConfigurationBuilder<IAppSettings>().UseJsonFile("settings.json").Build();
    readonly System.Windows.Threading.DispatcherTimer clock = new() { Interval = TimeSpan.FromSeconds(1) };
    readonly Stopwatch elapsed = new();
    int catches;
    Size previousSize;
    FishingThread? bot;
    GameBindings keys = null!;
    static Drawing.Rectangle Screen => System.Windows.Forms.Screen.PrimaryScreen!.Bounds;

    public MainWindow()
    {
        InitializeComponent();
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        clock.Tick += (_, _) => UpdateClock();
        Closed += (_, _) => { clock.Stop(); bot?.Stop(); };
        ApplyTheme();
        Refresh();
    }

    void ToggleTheme(object sender, RoutedEventArgs e)
    {
        settings.IsDarkMode = 1 - settings.IsDarkMode;
        ApplyTheme();
    }

    void ApplyTheme()
    {
        bool dark = settings.IsDarkMode == 1;
        Mode.Tag = dark ? "\uE706" : "\uE708";
        Mode.ToolTip = dark ? "Mode clair" : "Mode sombre";
        void Set(string key, string light, string night) =>
            Application.Current.Resources[key] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(dark ? night : light));
        Set("Ink", "#122E3C", "#EDF7FA");
        Set("Muted", "#475F6B", "#B0C7D0");
        Set("Base", "#EFF5F6", "#0B1920");
        Set("Soft", "#E6F0F2", "#23404C");
        Set("Paper", "#FFFFFF", "#142B36");
        Set("Accent", "#006D69", "#68E7D1");
    }

    void Refresh()
    {
        var s = settings;
        Pixel[] points = [new(s.UpperLeftBarPoint_X, s.UpperLeftBarPoint_Y), new(s.LowerRightBarPoint_X, s.LowerRightBarPoint_Y),
            default, new(s.FishStaminaPoint_X, s.FishStaminaPoint_Y), new(s.PlayerStaminaPoint_X, s.PlayerStaminaPoint_Y)];
        var screen = Screen;
        bool ready = points.All(p => screen.Contains(p)) && CalibrationWindow.Valid(points, s.MinimumMiddleBarHeight)
            && s.MiddleBarColor_A == 255;
        Start.IsEnabled = ready;
        Samples.Visibility = ready ? Visibility.Visible : Visibility.Collapsed;
        HeroLabel.Text = "SESSION";
        Summary.Text = ready ? $"Zone enregistrée · {points[1].X - points[0].X} × {points[1].Y - points[0].Y} px"
            : "Revenez au jeu sous 3 secondes, puis encadrez les deux jauges et la barre orange.";
        Select.Content = ready ? "Modifier la zone" : "Sélectionner la zone";
        Select.Style = ready ? (Style)FindResource(typeof(Button)) : (Style)FindResource("Action");
        void Swatch(Border dot, int r, int g, int b) =>
            dot.Background = new SolidColorBrush(Color.FromRgb((byte)r, (byte)g, (byte)b));
        Swatch(Fish, s.FishStaminaColor_R, s.FishStaminaColor_G, s.FishStaminaColor_B);
        Swatch(Line, s.PlayerStaminaColor_R, s.PlayerStaminaColor_G, s.PlayerStaminaColor_B);
        Swatch(Target, s.MiddleBarColor_R, s.MiddleBarColor_G, s.MiddleBarColor_B);
        keys = GameBindings.Read(s);
        LeftKey.Content = KeycodeHelper.KeycodeToString(keys.Left);
        RightKey.Content = KeycodeHelper.KeycodeToString(keys.Right);
        LeftBinding.Text = LeftKey.Content.ToString();
        RightBinding.Text = RightKey.Content.ToString();
        CatchBinding.Text = KeycodeHelper.KeycodeToString(keys.Capture);
        BindingsSummary.Text = keys.Source.Contains("WeaponSkill") ? "Touches du jeu · Ferrage estimé" : keys.Source;
        BindingsSummary.ToolTip = keys.Source;
        if (!keys.Valid())
        {
            BindingsSummary.Text = $"{keys.Source} · Touches manquantes ou en conflit. Vérifiez les réglages.";
            Start.IsEnabled = false;
        }
        SessionInfo.Text = s.AutoRestart ? "Relance automatique" : "Relance manuelle";
        Guide.Text = ready ? "Lancez la première pêche dans le jeu." : "L’essai fonctionne sans le jeu.";
        Status.Content = !ready ? "Zone à définir" : Start.IsEnabled ? "Prêt à pêcher" : "Touches à vérifier";
        Telemetry.Visibility = Visibility.Collapsed;
    }

    internal CalibrationWindow Sample()
    {
        var image = new BitmapImage(new Uri("pack://application:,,,/ToF_Fishing_Bot;component/img/tut.jpg"));
        var strip = new CroppedBitmap(image, new Int32Rect(390, 0, 1620, 350));
        return new CalibrationWindow(new FormatConvertedBitmap(strip, PixelFormats.Bgr32, null, 0), 5, true);
    }

    void TrySample(object sender, RoutedEventArgs e) => Sample().ShowDialog();

    async void Capture(object sender, RoutedEventArgs e)
    {
        Hide();
        try
        {
            await Task.Delay(3000);
            var bounds = Screen;
            using var bitmap = new Drawing.Bitmap(bounds.Width, bounds.Height, Drawing.Imaging.PixelFormat.Format32bppRgb);
            using (var graphics = Drawing.Graphics.FromImage(bitmap))
                graphics.CopyFromScreen(bounds.Location, Pixel.Empty, bounds.Size);
            var data = bitmap.LockBits(new(Pixel.Empty, bounds.Size), Drawing.Imaging.ImageLockMode.ReadOnly, bitmap.PixelFormat);
            BitmapSource frame;
            try
            {
                frame = BitmapSource.Create(bounds.Width, bounds.Height, 96, 96, PixelFormats.Bgr32,
                    null, data.Scan0, data.Stride * bounds.Height, data.Stride);
            }
            finally { bitmap.UnlockBits(data); }
            var overlay = new CalibrationWindow(frame, settings.MinimumMiddleBarHeight);
            if (overlay.ShowDialog() == true)
            {
                Save(overlay);
                Refresh();
            }
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Sélection impossible"); }
        finally { Show(); Activate(); }
    }

    internal void Save(CalibrationWindow overlay)
    {
        var p = overlay.Points;
        var s = settings;
        (s.UpperLeftBarPoint_X, s.UpperLeftBarPoint_Y) = (p[0].X, p[0].Y);
        (s.LowerRightBarPoint_X, s.LowerRightBarPoint_Y) = (p[1].X, p[1].Y);
        (s.FishStaminaPoint_X, s.FishStaminaPoint_Y) = (p[3].X, p[3].Y);
        (s.PlayerStaminaPoint_X, s.PlayerStaminaPoint_Y) = (p[4].X, p[4].Y);
        var c = overlay.ColorAt(2);
        (s.MiddleBarColor_A, s.MiddleBarColor_R, s.MiddleBarColor_G, s.MiddleBarColor_B) = (255, c.R, c.G, c.B);
        c = overlay.ColorAt(3);
        (s.FishStaminaColor_A, s.FishStaminaColor_R, s.FishStaminaColor_G, s.FishStaminaColor_B) = (255, c.R, c.G, c.B);
        c = overlay.ColorAt(4);
        (s.PlayerStaminaColor_A, s.PlayerStaminaColor_R, s.PlayerStaminaColor_G, s.PlayerStaminaColor_B) = (255, c.R, c.G, c.B);
    }

    void Settings(object sender, RoutedEventArgs e)
    {
        new SettingsWindow(settings) { Owner = this }.ShowDialog();
        Refresh();
    }

    void PinWindow(object sender, RoutedEventArgs e)
    {
        Topmost = !Topmost;
        Pin.Tag = Topmost ? "\uE77A" : "\uE718";
        Pin.ToolTip = Topmost ? "Détacher la fenêtre" : "Garder au premier plan";
        Pin.SetResourceReference(ForegroundProperty, Topmost ? "Accent" : "Ink");
    }

    void UpdateClock()
    {
        SessionInfo.Text = elapsed.Elapsed.ToString(@"hh\:mm\:ss") +
            (settings.AutoRestart ? $"   ·   {catches} {(catches > 1 ? "prises" : "prise")}" : "   ·   Manuel");
    }

    internal void SetRunning(bool running)
    {
        Setup.Visibility = running ? Visibility.Collapsed : Visibility.Visible;
        Telemetry.Visibility = running ? Visibility.Visible : Visibility.Collapsed;
        Options.Visibility = running ? Visibility.Collapsed : Visibility.Visible;
        Guide.Visibility = running ? Visibility.Collapsed : Visibility.Visible;
        Start.Tag = running ? "\uE71A" : "\uE768";
        Start.Content = running ? "Arrêter la pêche" : "Démarrer la pêche";
        Start.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(running ? "#B23742" : "#006D69"));
        if (running)
        {
            previousSize = new Size(Width, Height);
            HeroLabel.Text = "EN DIRECT";
            Status.Content = "En attente";
            catches = 0;
            elapsed.Restart();
            UpdateClock();
            clock.Start();
            TrackImage.Source = CursorImage.Source = null;
            FishDistance.Content = LineDistance.Content = "";
        }
        else
        {
            clock.Stop();
            elapsed.Stop();
            Refresh();
        }
        if (WindowState != WindowState.Normal) return;
        var area = SystemParameters.WorkArea;
        if (IsVisible)
        {
            var monitor = System.Windows.Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(this).Handle);
            var bounds = monitor.WorkingArea;
            var scale = VisualTreeHelper.GetDpi(this);
            area = new Rect(bounds.Left / scale.DpiScaleX, bounds.Top / scale.DpiScaleY,
                bounds.Width / scale.DpiScaleX, bounds.Height / scale.DpiScaleY);
        }
        Width = Math.Min(area.Width, running ? 384 : previousSize.Width);
        Height = Math.Min(area.Height, running ? 472 : previousSize.Height);
        if (IsVisible)
        {
            if (running && new Rect(Left, Top, Width, Height).Contains(area.Left + area.Width / 2, area.Top + area.Height / 2))
                Left = area.Right - Width - 16;
            Left = Math.Clamp(Left, area.Left, Math.Max(area.Left, area.Right - Width));
            Top = Math.Clamp(Top, area.Top, Math.Max(area.Top, area.Bottom - Height));
        }
    }

    void OpenLogs(object sender, RoutedEventArgs e)
    {
        try
        {
            System.IO.Directory.CreateDirectory(SessionLog.Folder);
            Process.Start(new ProcessStartInfo(SessionLog.Folder) { UseShellExecute = true });
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Journaux indisponibles"); }
    }

    void StartOrStop(object sender, RoutedEventArgs e)
    {
        if (bot != null) { Stop(); return; }
        Refresh();
        if (!Start.IsEnabled) return;
        try
        {
            var games = Process.GetProcessesByName(settings.GameProcessName);
            if (games.Length != 1 || games[0].MainWindowHandle == IntPtr.Zero)
            {
                Status.Content = games.Length > 1 ? "Plusieurs jeux" : "Jeu introuvable";
                Guide.Text = "Ouvrez une seule fenêtre du jeu, puis réessayez.";
                return;
            }
            if (ProcessLevel.Elevated(Environment.ProcessId) == false && ProcessLevel.Elevated(games[0].Id) == true)
            {
                Status.Content = "Droits différents";
                Guide.Text = "Le jeu tourne en administrateur. Relancez le jeu en mode standard ou ouvrez le bot en administrateur.";
                return;
            }
            bot = new FishingThread(settings, LeftBox, RightBox, FishDistance, LineDistance, Status, TrackImage,
                CursorImage, FishSignal, LineSignal, games[0].MainWindowHandle, keys);
            SetRunning(true);
            var current = bot;
            bot.ResultDetected += () => { if (current == bot) { catches++; UpdateClock(); } };
            bot.Failed += ex =>
            {
                if (current != bot) return;
                Stop(ex);
            };
            bot.Start();
        }
        catch (Exception ex) { Stop(ex); }
    }

    void Stop(Exception? cause = null)
    {
        var releaseError = bot?.Stop();
        bot = null;
        if (Setup.Visibility == Visibility.Collapsed) SetRunning(false);
        else Refresh();
        if (cause == null && releaseError == null) return;
        var message = cause?.Message ?? releaseError!.Message;
        if (cause != null && releaseError != null && cause.Message != releaseError.Message)
            message += "\n\nRelâchement des touches impossible. " + releaseError.Message;
        MessageBox.Show(this, message, "Session interrompue", MessageBoxButton.OK, MessageBoxImage.Warning);
    }
}
