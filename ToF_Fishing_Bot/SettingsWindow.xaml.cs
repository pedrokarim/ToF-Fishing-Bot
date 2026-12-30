using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace ToF_Fishing_Bot;

public partial class SettingsWindow : Window
{
    readonly IAppSettings settings;
    readonly string[] commands = ["Gauche", "Droite", "Ferrer"];
    readonly TextBox[] fields = new TextBox[4];
    readonly Button[] buttons = new Button[3];
    int[] codes;
    int listening = -1;

    public SettingsWindow(IAppSettings s)
    {
        InitializeComponent();
        settings = s;
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        codes = [s.KeyCode_MoveLeft, s.KeyCode_MoveRight, s.KeyCode_FishCapture];
        string[] labels = ["Latence", "Capture", "Fermeture", "Relance"];
        for (int i = 0; i < commands.Length; i++)
        {
            int index = i;
            var button = buttons[i] = new Button { Padding = new Thickness(4, 8, 4, 8) };
            button.Click += (_, _) => { listening = index; Display(); };
            button.LostKeyboardFocus += (_, _) => { listening = -1; Display(); };
            button.PreviewKeyDown += (_, e) =>
            {
                if (listening != index) return;
                e.Handled = true;
                codes[index] = KeyInterop.VirtualKeyFromKey(e.Key == Key.System ? e.SystemKey : e.Key);
                listening = -1;
                Display();
            };
            Keys.Children.Add(button);
        }
        for (int i = 0; i < fields.Length; i++)
        {
            var row = new DockPanel { Margin = new Thickness(2, 3, 2, 3) };
            fields[i] = new TextBox { Padding = new Thickness(6), Width = 96, BorderThickness = new Thickness(0), TextAlignment = TextAlignment.Center };
            fields[i].SetResourceReference(BackgroundProperty, "Soft");
            fields[i].SetResourceReference(ForegroundProperty, "Ink");
            DockPanel.SetDock(fields[i], Dock.Right);
            row.Children.Add(fields[i]);
            row.Children.Add(new TextBlock { Text = labels[i], VerticalAlignment = VerticalAlignment.Center });
            Delays.Children.Add(row);
        }
        Import.IsChecked = s.ImportBindings;
        Restart.IsChecked = s.AutoRestart;
        Import.Click += (_, _) => Display();
        Hook.Password = s.DiscordHookUrl;
        User.Text = s.DiscordUserId;
        Display(s.Delay_LagCompensation, s.Delay_FishCapture, s.Delay_DismissFishCaptureDialogue, s.Delay_Restart);
    }

    void Display(params int[] times)
    {
        bool automatic = Import.IsChecked == true;
        var bindings = GameBindings.Read(settings, automatic);
        ImportHint.Text = automatic ? bindings.Source : "Cliquez sur une commande puis appuyez sur la touche du jeu.";
        int[] shown = automatic ? [bindings.Left, bindings.Right, bindings.Capture] : codes;
        for (int i = 0; i < commands.Length; i++)
        {
            buttons[i].IsHitTestVisible = !automatic;
            buttons[i].Focusable = !automatic;
            buttons[i].Content = new TextBlock { Text = listening == i ? "Appuyez…" :
                $"{commands[i]}\n{KeycodeHelper.KeycodeToString(shown[i])}", TextAlignment = TextAlignment.Center };
        }
        for (int i = 0; i < times.Length; i++) fields[i].Text = times[i].ToString();
    }

    void Defaults(object sender, RoutedEventArgs e)
    {
        Import.IsChecked = true;
        Restart.IsChecked = true;
        codes = [65, 68, 49];
        Display(5000, 3000, 4000, 2000);
    }

    void Save(object sender, RoutedEventArgs e)
    {
        if (fields.Any(f => !int.TryParse(f.Text, out int ms) || ms < 0))
        {
            MessageBox.Show(this, "Chaque délai doit être un nombre entier positif ou nul.");
            return;
        }
        var s = settings;
        s.ImportBindings = Import.IsChecked == true;
        s.AutoRestart = Restart.IsChecked == true;
        s.KeyCode_MoveLeft = codes[0];
        s.KeyCode_MoveRight = codes[1];
        s.KeyCode_FishCapture = codes[2];
        s.Delay_LagCompensation = int.Parse(fields[0].Text);
        s.Delay_FishCapture = int.Parse(fields[1].Text);
        s.Delay_DismissFishCaptureDialogue = int.Parse(fields[2].Text);
        s.Delay_Restart = int.Parse(fields[3].Text);
        s.DiscordHookUrl = Hook.Password.Trim();
        s.DiscordUserId = User.Text.Trim();
        DialogResult = true;
    }
}
