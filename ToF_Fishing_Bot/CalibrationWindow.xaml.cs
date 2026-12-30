using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Pixel = System.Drawing.Point;
using Area = System.Drawing.Rectangle;

namespace ToF_Fishing_Bot;

public partial class CalibrationWindow : Window
{
    readonly BitmapSource frame;
    readonly Detector detector;
    static readonly string[] names = ["Coin supérieur gauche", "Coin inférieur droit", "Cible orange", "Bas de l’arc cyan", "Bas de l’arc rose"];
    readonly int minimum;
    Pixel anchor;
    Area area;
    int selected = -1;
    int placed;
    bool dragging;
    bool manual;
    public Pixel[] Points { get; private set; } = new Pixel[5];
    public System.Drawing.Color ColorAt(int i) => detector.Sample(Points[i]);

    public CalibrationWindow(BitmapSource image, int minHeight, bool demo = false)
    {
        InitializeComponent();
        Width = SystemParameters.PrimaryScreenWidth;
        Height = SystemParameters.PrimaryScreenHeight;
        frame = image;
        minimum = minHeight;
        detector = new Detector(frame);
        Surface.Background = new ImageBrush(image) { Stretch = Stretch.Fill };
        if (demo)
        {
            Confirm.Content = "Terminer l’essai";
            Surface.VerticalAlignment = VerticalAlignment.Center;
            Surface.Height = Math.Min(Height * .55, Width * image.PixelHeight / image.PixelWidth);
        }
        Restart();
    }

    double X(double pixel) => pixel * Surface.ActualWidth / frame.PixelWidth;
    double Y(double pixel) => pixel * Surface.ActualHeight / frame.PixelHeight;
    Pixel PixelAt(MouseEventArgs e)
    {
        var p = e.GetPosition(Surface);
        return new(Math.Clamp((int)(p.X / X(1)), 0, frame.PixelWidth - 1),
                   Math.Clamp((int)(p.Y / Y(1)), 0, frame.PixelHeight - 1));
    }

    void Restart(object? sender = null, RoutedEventArgs? e = null)
    {
        selected = -1;
        placed = 0;
        manual = false;
        area = Area.Empty;
        Tools.VerticalAlignment = VerticalAlignment.Bottom;
        Draw();
    }

    void Begin(object sender, MouseButtonEventArgs e)
    {
        anchor = PixelAt(e);
        if (placed == 5)
        {
            selected = Enumerable.Range(0, 5).MinBy(i =>
                Math.Pow(X(Points[i].X - anchor.X), 2) + Math.Pow(Y(Points[i].Y - anchor.Y), 2));
            if (Math.Abs(X(Points[selected].X - anchor.X)) > 16 ||
                Math.Abs(Y(Points[selected].Y - anchor.Y)) > 16) { selected = -1; return; }
        }
        else if (manual) selected = placed;
        dragging = Surface.CaptureMouse();
        MovePointer(sender, e);
    }

    void MovePointer(object sender, MouseEventArgs e)
    {
        if (!dragging && !manual) return;
        var p = PixelAt(e);
        if (dragging)
        {
            if (selected >= 0) Points[selected] = p;
            else area = Area.FromLTRB(Math.Min(p.X, anchor.X), Math.Min(p.Y, anchor.Y),
                                       Math.Max(p.X, anchor.X) + 1, Math.Max(p.Y, anchor.Y) + 1);
        }
        Draw();
        if (selected < 0 && !manual) return;
        int n = Math.Min(17, Math.Min(frame.PixelWidth, frame.PixelHeight));
        int x = Math.Clamp(p.X - n / 2, 0, frame.PixelWidth - n);
        int y = Math.Clamp(p.Y - n / 2, 0, frame.PixelHeight - n);
        var zoom = new Image { Width = n * 7, Height = n * 7, Source = new CroppedBitmap(frame, new(x, y, n, n)) };
        RenderOptions.SetBitmapScalingMode(zoom, BitmapScalingMode.NearestNeighbor);
        double lx = X(p.X) > Surface.ActualWidth / 2 ? X(p.X) - 145 : X(p.X) + 24;
        double ly = Math.Clamp(Y(p.Y) - 60, 0, Math.Max(0, Surface.ActualHeight - n * 7));
        Add(zoom, lx, ly);
        Box(lx + 7 * (p.X - x), ly + 7 * (p.Y - y), 7, 7);
    }

    void Finish(object sender, MouseButtonEventArgs e)
    {
        if (!dragging) return;
        MovePointer(sender, e);
        dragging = false;
        Surface.ReleaseMouseCapture();
        if (selected == -1)
        {
            Detect(area);
        }
        else if (manual) manual = ++placed < 5;
        Draw();
    }

    internal void Detect(Area region)
    {
        area = region;
        var found = detector.Find(area);
        placed = found == null ? 0 : 5;
        if (found != null) Points = found;
        Tools.VerticalAlignment = area.Top + area.Height / 2 < frame.PixelHeight / 2
            ? VerticalAlignment.Bottom : VerticalAlignment.Top;
        Draw();
    }

    void Add(UIElement item, double x, double y)
    {
        Canvas.SetLeft(item, x);
        Canvas.SetTop(item, y);
        Surface.Children.Add(item);
    }

    void Box(double x, double y, double w, double h)
    {
        foreach (var color in new[] { Brushes.Black, Brushes.White })
            Add(new Rectangle { Width = w, Height = h, Stroke = color,
                StrokeThickness = color == Brushes.Black ? 3 : 1 }, x, y);
    }

    public static bool Valid(Pixel[] p, int minHeight) =>
        p[1].X > p[0].X && p[1].Y - p[0].Y >= Math.Max(1, minHeight) &&
        p[3].Y > p[1].Y && p[4].Y > p[1].Y && p[3].X < p[0].X && p[4].X > p[1].X;

    void Draw()
    {
        Surface.Children.Clear();
        bool ready = placed == 5;
        bool valid = ready && Valid(Points, minimum) &&
            Area.FromLTRB(Points[0].X, Points[0].Y, Points[1].X, Points[1].Y).Contains(Points[2]);
        Confirm.Visibility = ready ? Visibility.Visible : Visibility.Collapsed;
        Confirm.IsEnabled = valid;
        Retry.Visibility = manual || ready || !area.IsEmpty ? Visibility.Visible : Visibility.Collapsed;
        Manual.Visibility = !manual && !ready ? Visibility.Visible : Visibility.Collapsed;
        Hint.Text = manual ? $"{placed + 1} / 5   ·   {names[placed]}   ·   Cliquez pour placer le repère." :
            valid ? "Vérifiez la piste, la cible orange et le bas des deux arcs. Glissez un point ou ajustez-le avec les flèches." :
            ready ? $"Encadrez la cible entre les deux arcs, au-dessus de leurs pointes (hauteur minimale de {minimum} px)." :
            area.IsEmpty || dragging ? "Tracez un rectangle autour des deux arcs et de la barre orange. Échap pour annuler." :
            "Repérage incomplet. Incluez les deux arcs et la cible orange ou placez les points à la main.";
        if (!manual && !ready && !area.IsEmpty)
            Box(X(area.X), Y(area.Y), X(area.Width), Y(area.Height));
        if (placed >= 2 && Points[1].X > Points[0].X && Points[1].Y > Points[0].Y)
            Box(X(Points[0].X), Y(Points[0].Y), X(Points[1].X - Points[0].X), Y(Points[1].Y - Points[0].Y));
        for (int i = 0; i < placed; i++)
        {
            var p = Points[i];
            double x = X(p.X + .5), y = Y(p.Y + .5);
            Add(new Ellipse { Width = 16, Height = 16, Stroke = Brushes.Black, StrokeThickness = 4 }, x - 8, y - 8);
            Add(new Ellipse { Width = 14, Height = 14, Stroke = Brushes.White, StrokeThickness = 2,
                ToolTip = names[i], Cursor = Cursors.SizeAll }, x - 7, y - 7);
            if (i < 2) continue;
            var label = new TextBlock { Text = i == 2 ? "Cible" : i == 3 ? "Poisson" : "Ligne",
                Padding = new Thickness(6, 2, 6, 2), Foreground = Brushes.White, Background = Brushes.Black };
            label.Measure(new Size(200, 50));
            Add(label, Math.Clamp(x - label.DesiredSize.Width / 2, 0, Surface.ActualWidth - label.DesiredSize.Width),
                y < 46 ? y + 15 : i == 2 || y > Surface.ActualHeight - 44 ? y - 40 : y + 15);
        }
    }

    void KeyPressed(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) Close();
        if (selected < 0 || dragging || manual || e.Key is < Key.Left or > Key.Down) return;
        var p = Points[selected];
        p.Offset(e.Key == Key.Left ? -1 : e.Key == Key.Right ? 1 : 0, e.Key == Key.Up ? -1 : e.Key == Key.Down ? 1 : 0);
        if (new Area(0, 0, frame.PixelWidth, frame.PixelHeight).Contains(p)) Points[selected] = p;
        e.Handled = true;
        Draw();
    }

    void Place(object sender, RoutedEventArgs e) { manual = true; Draw(); }
    void Cancel(object sender, RoutedEventArgs e) => Close();
    void Accept(object sender, RoutedEventArgs e) => DialogResult = true;
}
