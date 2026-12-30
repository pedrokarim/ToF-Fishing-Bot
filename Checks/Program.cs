using System;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ToF_Fishing_Bot;

class Program
{
    [STAThread]
    static void Main()
    {
        var source = new BitmapImage(new Uri(Path.GetFullPath("ToF_Fishing_Bot/img/tut.jpg")));
        foreach (double scale in new[] {1, .75, .5, 1.4})
        {
            var image = new FormatConvertedBitmap(new TransformedBitmap(source, new ScaleTransform(scale, scale)), PixelFormats.Bgra32, null, 0);
            var detector = new Detector(image);
            int S(int x) => (int)(x * scale);
            var points = detector.Find(new(S(455), S(65), S(1460), S(230)));
            Console.WriteLine($"{scale}  " + (points == null ? "Échec" : string.Join(" ", points)));
            if (points == null || Math.Abs(points[0].X - S(628)) > S(18) ||
                Math.Abs(points[1].X - S(1769)) > S(18) || points[2].X < S(945) || points[2].X > S(1080) ||
                Math.Abs(points[3].Y - S(235)) > 6 || Math.Abs(points[4].Y - S(235)) > 6 ||
                detector.Find(new(S(650), S(80), S(1100), S(200))) != null ||
                detector.Find(new(0, S(350), S(800), S(400))) != null)
                Environment.ExitCode = 1;
        }
        Views.Run(source);
    }
}
