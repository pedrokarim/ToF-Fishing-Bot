using System;
using System.Drawing;

using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using OpenCvSharp;
using OpenCvSharp.Extensions;

using ToF_Fishing_Bot.Addon.DiscordInteractive;
using System.ComponentModel;

namespace ToF_Fishing_Bot
{
    class FishingThread
    {
        private IAppSettings settings;
        public event Action<Exception>? Failed;
        private volatile bool stopped;
        private DateTime _startTime = DateTime.UtcNow;
        private DateTime? _lastResetTime = null;
        private readonly GameKeyboard keyboard;
        private readonly IntPtr? gameWindow;
        private long nextCheck;
        private ResultView? lastResult;

        private System.Windows.Shapes.Rectangle left;
        private System.Windows.Shapes.Rectangle right;
        private System.Windows.Controls.Label cursorLabel;
        private System.Windows.Controls.Label middleBarLabel;
        private System.Windows.Controls.Label statusLabel;
        private System.Windows.Controls.Image middleBarImage;
        private System.Windows.Controls.Image cursorImage;
        private System.Windows.Shapes.Ellipse fishSignal;
        private System.Windows.Shapes.Ellipse lineSignal;

        private bool APressed = false;
        private bool DPressed = false;

        private readonly GameBindings keys;
        private readonly FishingCycle cycle;
        private readonly SessionLog log = new();
        private bool counted;
        private long nextPreview;
        private bool preview = true;
        public event Action? ResultDetected;
        private string lastStatus = "";

        private double colorThreshold;
        private double middleBarCenterThreshold;

        private ScreenStateLogger screenStateLogger;

        private Dispatcher dis = Dispatcher.CurrentDispatcher;
        private IDiscordService? discordService;

        public FishingThread(
            IAppSettings _settings,
            System.Windows.Shapes.Rectangle _left,
            System.Windows.Shapes.Rectangle _right,
            System.Windows.Controls.Label _cursorLabel,
            System.Windows.Controls.Label _middleBarLabel,
            System.Windows.Controls.Label _statusLabel,
            System.Windows.Controls.Image _middleBarImage,
            System.Windows.Controls.Image _cursorImage,
            System.Windows.Shapes.Ellipse _fishSignal,
            System.Windows.Shapes.Ellipse _lineSignal,
            IntPtr? _gameHandle, GameBindings? bindings = null)
        {
            settings = _settings;
            left = _left;
            right = _right;
            cursorLabel = _cursorLabel;
            middleBarLabel = _middleBarLabel;
            statusLabel = _statusLabel;
            middleBarImage = _middleBarImage;
            cursorImage = _cursorImage;
            fishSignal = _fishSignal;
            lineSignal = _lineSignal;
            keys = bindings ?? GameBindings.Read(settings);
            cycle = new FishingCycle(settings);
            gameWindow = _gameHandle;
            keyboard = new GameKeyboard(_gameHandle, log);
            dis = Dispatcher.CurrentDispatcher;

            colorThreshold = settings.StaminaColorDetectionThreshold;
            middleBarCenterThreshold = settings.MiddlebarColorDetectionThreshold;

            screenStateLogger = new ScreenStateLogger();

            if (!string.IsNullOrEmpty(_settings.DiscordHookUrl))
            {

                try
                {
                    _lastResetTime = null;
                    discordService = new DiscordService(_settings.DiscordHookUrl, _settings.DiscordUserId);
                }
                catch (ArgumentException e)
                {
                    MessageBox.Show(e.Message, "Discord Hook URL invalid", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        public void Start()
        {
            log.Start(keys, settings);
            screenStateLogger.Failed += ex =>
            {
                log.Write($"Erreur {ex.GetType().Name} (0x{ex.HResult:X})");
                dis.BeginInvoke(() => Failed?.Invoke(ex));
            };
            screenStateLogger.ScreenRefreshed += (sender, bmp) =>
            {
                if (stopped) return;
                bool fishStaminaDetected = FishStaminaDetector(bmp);
                bool playerStaminaDetected = PlayerStaminaDetector(bmp);
                using Mat frame = ExtractCroppedFrame(bmp);
                long now = Environment.TickCount64;
                preview = now >= nextPreview;
                if (preview)
                {
                    nextPreview = now + 125;
                    dis.Invoke(() =>
                    {
                        fishSignal.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, fishStaminaDetected ? "Accent" : "Muted");
                        lineSignal.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, playerStaminaDetected ? "Accent" : "Muted");
                        fishSignal.ToolTip = fishStaminaDetected ? "Poisson détecté" : "Poisson absent";
                        lineSignal.ToolTip = playerStaminaDetected ? "Ligne détectée" : "Ligne absente";
                    });
                }
                var middleBarPos = GetMiddleBarAveragePos(frame);
                var fishingCursorPos = GetFishingCursorPos(frame);
                if (stopped) return;
                bool track = middleBarPos > 0 && fishingCursorPos > 0;
                log.Sample(now, fishStaminaDetected, playerStaminaDetected, middleBarPos, fishingCursorPos);
                System.Drawing.Rectangle client = default;
                ResultView result = ResultView.Unknown;
                if (gameWindow.HasValue && (cycle.CheckingResult || cycle.InitialCheck && now >= nextCheck))
                {
                    nextCheck = now + 250;
                    result = CatchScreen.Inspect(bmp, gameWindow.Value, out client);
                    if (lastResult != result)
                    {
                        lastResult = result;
                        log.Write(result switch
                        {
                            ResultView.Visible => "Résultat reconnu",
                            ResultView.Absent => "Écran de résultat absent",
                            _ => "Résultat incertain ou fenêtre masquée"
                        });
                    }
                }
                if (result == ResultView.Visible && !counted)
                {
                    counted = true;
                    dis.Invoke(() => { if (!stopped) ResultDetected?.Invoke(); });
                }
                if (cycle.State == Phase.Tracking) counted = false;
                var command = cycle.Update(now, fishStaminaDetected, playerStaminaDetected, track, result);
                bool tracking = cycle.State == Phase.Tracking && track && playerStaminaDetected && fishStaminaDetected;
                string status = tracking ? cycle.Status : cycle.State == Phase.Tracking ? "Repère perdu" : cycle.Status;
                if (status != lastStatus)
                {
                    lastStatus = status;
                    log.Write($"{status} | poisson={fishStaminaDetected} ligne={playerStaminaDetected} piste={track}");
                    dis.Invoke(() => { if (!stopped) statusLabel.Content = status; });
                }
                if (tracking) CenterCursor(middleBarPos, fishingCursorPos);
                else Move(false, false);
                if (stopped) return;
                if (command != Command.None)
                {
                    if (command == Command.Restart) _lastResetTime = DateTime.UtcNow;
                    log.Write(command switch
                    {
                        Command.Dismiss => "Fermeture du résultat",
                        Command.Capture => "Ferrage",
                        _ => "Relance"
                    });
                    if (command == Command.Dismiss)
                    {
                        dis.Invoke(() =>
                        {
                            if (!stopped && gameWindow.HasValue)
                            {
                                CatchScreen.Click(gameWindow.Value, client);
                                log.Write("Clic envoyé au jeu");
                            }
                        });
                    }
                    else keyboard.Tap(keys.Capture);
                }
                if (cycle.State == Phase.Waiting && discordService != null && _lastResetTime != null &&
                    DateTime.UtcNow - _lastResetTime > TimeSpan.FromMinutes(3))
                {
                    var notification = discordService.BuildOutOfBaitNotification(_startTime).GetAwaiter().GetResult();
                    discordService.SendMessage(notification).GetAwaiter().GetResult();
                    _lastResetTime = null;
                }
            };

            _startTime = DateTime.UtcNow;
            screenStateLogger.Start();
        }

        internal Mat ExtractCroppedFrame(Bitmap image)
        {
            using var cropped = image.CropSmall(
                                settings.UpperLeftBarPoint_X,
                                settings.UpperLeftBarPoint_Y,
                                settings.LowerRightBarPoint_X - settings.UpperLeftBarPoint_X,
                                settings.LowerRightBarPoint_Y - settings.UpperLeftBarPoint_Y);

            if (cropped.Height > 5)
            {
                using var bordered = new Bitmap(cropped.Width + 20, cropped.Height);
                using (Graphics g = Graphics.FromImage(bordered))
                {
                    g.DrawImage(cropped, new System.Drawing.Point(9, 0));
                }

                var frame = BitmapConverter.ToMat(bordered);
                /*Cv2.ImShow("test", frame);
                  Cv2.WaitKey();*/
                /*var frame = BitmapConverter.ToMat(OldCapture());*/
                return frame;
            }
            else
            {
                using var bordered = new Bitmap(cropped.Width * 4 + 20, cropped.Height * 4);
                using (Graphics g = Graphics.FromImage(bordered))
                {
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    g.DrawImage(cropped, 9, 0, cropped.Width * 4 + 20, cropped.Height * 4);
                }

                var frame = BitmapConverter.ToMat(bordered);
                /*Cv2.ImShow("test", frame);
                  Cv2.WaitKey();*/
                /*var frame = BitmapConverter.ToMat(OldCapture());*/
                return frame;
            }
        }

        private bool FishStaminaDetector(Bitmap image)
        {
            System.Drawing.Color pixelColor = image.GetPixel(settings.FishStaminaPoint_X, settings.FishStaminaPoint_Y);
            var colorDistance = Math.Sqrt(
                Math.Pow(pixelColor.R - settings.FishStaminaColor_R, 2) +
                Math.Pow(pixelColor.G - settings.FishStaminaColor_G, 2) +
                Math.Pow(pixelColor.B - settings.FishStaminaColor_B, 2));
            cursorLabel.Dispatcher.Invoke(new Action(() => { cursorLabel.Content = colorDistance.ToString("0.##"); }));
            return colorDistance < colorThreshold;
        }

        private bool PlayerStaminaDetector(Bitmap image)
        {
            System.Drawing.Color pixelColor = image.GetPixel(settings.PlayerStaminaPoint_X, settings.PlayerStaminaPoint_Y);
            var colorDistance = Math.Sqrt(
                Math.Pow(pixelColor.R - settings.PlayerStaminaColor_R, 2) +
                Math.Pow(pixelColor.G - settings.PlayerStaminaColor_G, 2) +
                Math.Pow(pixelColor.B - settings.PlayerStaminaColor_B, 2));
            middleBarLabel.Dispatcher.Invoke(new Action(() => { middleBarLabel.Content = colorDistance.ToString("0.##"); }));
            return colorDistance < colorThreshold;
        }

        private void CenterCursor(double middleBarPos, double fishingCursorPos)
        {
            Move(middleBarPos + middleBarCenterThreshold < fishingCursorPos,
                 middleBarPos - middleBarCenterThreshold > fishingCursorPos);
        }

        private void Move(bool moveLeft, bool moveRight)
        {
            if (stopped || (APressed == moveLeft && DPressed == moveRight)) return;
            if (!moveLeft) keyboard.Set(keys.Left, false);
            if (!moveRight) keyboard.Set(keys.Right, false);
            if (moveLeft) keyboard.Set(keys.Left, true);
            if (moveRight) keyboard.Set(keys.Right, true);
            ShowDirection(moveLeft, moveRight);
        }

        private void ShowDirection(bool moveLeft, bool moveRight)
        {
            APressed = moveLeft;
            DPressed = moveRight;
            dis.Invoke(() =>
            {
                left.Fill = moveLeft && !stopped ? System.Windows.Media.Brushes.DodgerBlue : System.Windows.Media.Brushes.Transparent;
                right.Fill = moveRight && !stopped ? System.Windows.Media.Brushes.DodgerBlue : System.Windows.Media.Brushes.Transparent;
            });
        }
        public Win32Exception? Stop()
        {
            _lastResetTime = null;
            stopped = true;
            screenStateLogger.Stop();
            var failure = keyboard.Close();
            log.Write(failure == null ? "Arrêt" : $"Arrêt avec erreur Windows {failure.NativeErrorCode}");
            log.Dispose();
            ShowDirection(false, false);
            return failure;
        }

        public double GetMiddleBarAveragePos(Mat frame)
        {
            // MASK MIDDLE RECTANGLE COLOR
            var lowerBoundsColor = new OpenCvSharp.Scalar(
                Math.Clamp(settings.MiddleBarColor_B * 0.90, 0, 255),
                Math.Clamp(settings.MiddleBarColor_G * 0.90, 0, 255),
                Math.Clamp(settings.MiddleBarColor_R * 0.90, 0, 255),
                0);
            var upperBoundsColor = new OpenCvSharp.Scalar(
                Math.Clamp(settings.MiddleBarColor_B * 1.10, 0, 255),
                Math.Clamp(settings.MiddleBarColor_G * 1.10, 0, 255),
                Math.Clamp(settings.MiddleBarColor_R * 1.10, 0, 255),
                255);

            return Locate(frame, lowerBoundsColor, upperBoundsColor, middleBarImage, true);
        }

        public double GetFishingCursorPos(Mat frame) =>
            Locate(frame, new Scalar(225, 225, 225, 0), new Scalar(255, 255, 255, 255), cursorImage, false);

        // Une ligne verticale peut ne faire qu’un pixel de large sur les petites pistes.
        static BitmapPalette MaskPalette(System.Windows.Media.Color color) =>
            new(Enumerable.Repeat(Colors.Transparent, 255).Append(color).ToArray());
        static readonly BitmapPalette TrackPalette = MaskPalette(Colors.Orange);
        static readonly BitmapPalette CursorPalette = MaskPalette(Colors.White);

        private double Locate(Mat frame, Scalar low, Scalar high, System.Windows.Controls.Image image, bool target)
        {
            using var mask = new Mat();
            Cv2.InRange(frame, low, high, mask);
            if (preview)
            {
                if (!target)
                {
                    using var kernel = Cv2.GetStructuringElement(MorphShapes.Rect, new OpenCvSharp.Size(5, 1));
                    using var wide = new Mat();
                    Cv2.Dilate(mask, wide, kernel);
                    ShowMask(wide, image, CursorPalette);
                }
                else ShowMask(mask, image, TrackPalette);
            }
            return FindBand(mask, target);
        }

        private void ShowMask(Mat mask, System.Windows.Controls.Image image, BitmapPalette palette)
        {
                var source = BitmapSource.Create(mask.Width, mask.Height, 96, 96, PixelFormats.Indexed8, palette,
                    mask.Data, checked((int)(mask.Step() * mask.Rows)), (int)mask.Step());
                source.Freeze();
                dis.Invoke(() => image.Source = source);
        }

        internal static double FindBand(Mat mask, bool target)
        {
            int best = 0, start = 0, width = 0;
            int previousStart = 0, previousEnd = -10000;
            int minimum = target ? Math.Max(3, mask.Width / 60) : 1;
            int maximum = target ? mask.Width / 2 : Math.Max(5, mask.Width / 35);
            var pixels = mask.GetGenericIndexer<byte>();
            for (int x = 0; x <= mask.Width; x++)
            {
                int count = 0;
                if (x < mask.Width)
                    for (int y = 0; y < mask.Height; y++)
                        if (pixels[y, x] != 0) count++;
                if (count * 2 >= mask.Height)
                {
                    width++;
                    continue;
                }
                if (width == 0) continue;
                int first = x - width;
                // Le curseur blanc peut couper la cible orange en deux.
                if (target && first - previousEnd <= Math.Max(5, mask.Width / 45) && x - previousStart <= maximum)
                    first = previousStart;
                previousStart = first;
                previousEnd = x;
                int span = x - first;
                if (span >= minimum && span <= maximum && span > best)
                {
                    best = span;
                    start = first;
                }
                width = 0;
            }
            return best == 0 ? 0 : start + (best - 1) / 2.0;
        }
    }
}
