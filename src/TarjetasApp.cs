// Tarjetas Inglés / Dev
// Dos tarjetas semitransparentes "pegadas" al escritorio que rotan contenido para memorizar.
// Compilar con build.ps1 (usa el compilador de C# que trae Windows, no requiere instalar nada).

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Microsoft.Win32;
using WinForms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace Tarjetas
{
    public class Card
    {
        public string Front;
        public string Back;
        public string Extra;
    }

    public class Deck
    {
        readonly string folder;
        readonly Random rng;
        List<Card> cards = new List<Card>();
        int pos;

        public Deck(string folder, Random rng)
        {
            this.folder = folder;
            this.rng = rng;
            Load();
        }

        public int Count { get { return cards.Count; } }
        public int Position { get { return pos; } }
        public string Folder { get { return folder; } }

        public void Load()
        {
            var list = new List<Card>();
            if (Directory.Exists(folder))
            {
                foreach (var file in Directory.GetFiles(folder, "*.txt").OrderBy(f => f))
                {
                    foreach (var raw in File.ReadAllLines(file, Encoding.UTF8))
                    {
                        var line = raw.Trim();
                        if (line.Length == 0 || line.StartsWith("#")) continue;
                        var parts = line.Split(new[] { '|' }, 3);
                        if (parts.Length < 2) continue;
                        var c = new Card
                        {
                            Front = parts[0].Trim(),
                            Back = parts[1].Trim(),
                            Extra = parts.Length > 2 ? parts[2].Trim() : ""
                        };
                        if (c.Front.Length > 0) list.Add(c);
                    }
                }
            }
            cards = list;
            Shuffle();
        }

        void Shuffle()
        {
            Card last = (pos > 0 && pos <= cards.Count) ? cards[pos - 1] : null;
            for (int i = cards.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                var t = cards[i]; cards[i] = cards[j]; cards[j] = t;
            }
            // Evitar repetir la misma tarjeta justo al rearmar el mazo
            if (last != null && cards.Count > 1 && cards[0] == last)
            {
                var t = cards[0]; cards[0] = cards[cards.Count - 1]; cards[cards.Count - 1] = t;
            }
            pos = 0;
        }

        public Card Next()
        {
            if (cards.Count == 0) return null;
            if (pos >= cards.Count) Shuffle();
            return cards[pos++];
        }
    }

    public class Config
    {
        readonly string path;
        readonly Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public readonly bool Existed;

        public Config(string path)
        {
            this.path = path;
            Existed = File.Exists(path);
            if (!Existed) return;
            foreach (var raw in File.ReadAllLines(path, Encoding.UTF8))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
                int i = line.IndexOf('=');
                if (i <= 0) continue;
                d[line.Substring(0, i).Trim()] = line.Substring(i + 1).Trim();
            }
        }

        public double GetDouble(string key, double def)
        {
            string v; double r;
            if (d.TryGetValue(key, out v) &&
                double.TryParse(v.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out r))
                return r;
            return def;
        }

        public bool GetBool(string key, bool def)
        {
            string v;
            if (!d.TryGetValue(key, out v)) return def;
            v = v.ToLowerInvariant();
            return v == "true" || v == "1" || v == "si" || v == "sí" || v == "yes";
        }

        public void Set(string key, object value)
        {
            d[key] = Convert.ToString(value, CultureInfo.InvariantCulture).ToLowerInvariant() == "true" ? "true" :
                     Convert.ToString(value, CultureInfo.InvariantCulture).ToLowerInvariant() == "false" ? "false" :
                     Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        public void SetDefault(string key, object value)
        {
            if (!d.ContainsKey(key)) Set(key, value);
        }

        public void Save()
        {
            var sb = new StringBuilder();
            sb.AppendLine("# Configuración de Tarjetas Inglés / Dev");
            sb.AppendLine("# Después de editar, hacé clic derecho en el ícono de la bandeja > Reiniciar.");
            sb.AppendLine("#");
            sb.AppendLine("# intervalSeconds   : cada cuántos segundos cambian las tarjetas");
            sb.AppendLine("# revealSeconds     : segundos hasta mostrar la respuesta (0 = mostrarla de entrada)");
            sb.AppendLine("# backgroundOpacity : opacidad del fondo de las tarjetas (0 = transparente, 1 = sólido)");
            sb.AppendLine("# cardWidth         : ancho de cada tarjeta");
            sb.AppendLine("# fontScale         : tamaño de letra (1 = normal, 1.2 = 20% más grande)");
            sb.AppendLine("# locked            : true = no se pueden arrastrar");
            sb.AppendLine("# *.left / *.top    : posición de cada tarjeta (se guarda sola al arrastrarlas)");
            sb.AppendLine();
            foreach (var kv in d.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
                sb.AppendLine(kv.Key + " = " + kv.Value);
            try { File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true)); } catch { }
        }
    }

    static class Native
    {
        public const int GWL_EXSTYLE = -20;
        public const int GWLP_HWNDPARENT = -8;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_NOACTIVATE = 0x08000000;
        public const int WM_WINDOWPOSCHANGING = 0x0046;
        public const int WM_MOUSEACTIVATE = 0x0021;
        public const int MA_NOACTIVATE = 3;
        public const uint SWP_NOSIZE = 0x0001;
        public const uint SWP_NOMOVE = 0x0002;
        public const uint SWP_NOZORDER = 0x0004;
        public const uint SWP_NOACTIVATE = 0x0010;
        public static readonly IntPtr HWND_BOTTOM = new IntPtr(1);

        [StructLayout(LayoutKind.Sequential)]
        public struct WINDOWPOS
        {
            public IntPtr hwnd;
            public IntPtr hwndInsertAfter;
            public int x, y, cx, cy;
            public uint flags;
        }

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr FindWindow(string cls, string name);

        [DllImport("user32.dll")]
        public static extern int GetWindowLong(IntPtr hwnd, int index);

        [DllImport("user32.dll")]
        public static extern int SetWindowLong(IntPtr hwnd, int index, int value);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
        static extern IntPtr SetWindowLongPtr64(IntPtr hwnd, int index, IntPtr value);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
        static extern IntPtr SetWindowLong32(IntPtr hwnd, int index, IntPtr value);

        public static void SetOwner(IntPtr hwnd, IntPtr owner)
        {
            if (IntPtr.Size == 8) SetWindowLongPtr64(hwnd, GWLP_HWNDPARENT, owner);
            else SetWindowLong32(hwnd, GWLP_HWNDPARENT, owner);
        }

        [DllImport("user32.dll")]
        public static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    }

    public class CardWindow : Window
    {
        readonly Deck deck;
        readonly AppMain app;
        readonly string key;
        readonly string label;
        readonly TextBlock header, front, back, extra;
        readonly DispatcherTimer revealTimer;
        IntPtr hwnd;

        public string Key { get { return key; } }

        public CardWindow(string label, Color accent, Deck deck, AppMain app, string key)
        {
            this.label = label;
            this.deck = deck;
            this.app = app;
            this.key = key;

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = false;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.Manual;
            SizeToContent = SizeToContent.Height;
            Width = app.Cfg.GetDouble("cardWidth", 520);
            Title = "Tarjeta " + label;

            double fs = app.Cfg.GetDouble("fontScale", 1.0);
            double op = Math.Max(0, Math.Min(1, app.Cfg.GetDouble("backgroundOpacity", 0.55)));

            var border = new Border
            {
                CornerRadius = new CornerRadius(14),
                Background = new SolidColorBrush(Color.FromArgb((byte)Math.Round(255 * op), 10, 12, 18)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(70, accent.R, accent.G, accent.B)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(22, 14, 22, 18)
            };

            var stack = new StackPanel();
            stack.Effect = new DropShadowEffect { BlurRadius = 6, ShadowDepth = 0, Opacity = 0.85, Color = Colors.Black };

            var font = new FontFamily("Segoe UI");

            header = new TextBlock
            {
                FontFamily = font,
                FontSize = 11 * fs,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromArgb(200, accent.R, accent.G, accent.B)),
                Margin = new Thickness(0, 0, 0, 6)
            };
            front = new TextBlock
            {
                FontFamily = font,
                FontSize = 27 * fs,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromArgb(245, 255, 255, 255)),
                TextWrapping = TextWrapping.Wrap
            };
            back = new TextBlock
            {
                FontFamily = font,
                FontSize = 19 * fs,
                Foreground = new SolidColorBrush(Color.FromArgb(235,
                    (byte)((accent.R + 255 * 2) / 3), (byte)((accent.G + 255 * 2) / 3), (byte)((accent.B + 255 * 2) / 3))),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 6, 0, 0)
            };
            extra = new TextBlock
            {
                FontFamily = font,
                FontSize = 14 * fs,
                FontStyle = FontStyles.Italic,
                Foreground = new SolidColorBrush(Color.FromArgb(190, 210, 214, 222)),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 8, 0, 0)
            };

            stack.Children.Add(header);
            stack.Children.Add(front);
            stack.Children.Add(back);
            stack.Children.Add(extra);
            border.Child = stack;
            Content = border;

            revealTimer = new DispatcherTimer();
            revealTimer.Tick += (s, e) => { revealTimer.Stop(); Reveal(); };

            MouseLeftButtonDown += OnLeftDown;
            MouseRightButtonUp += (s, e) => Reveal();
            SourceInitialized += OnSourceInitialized;
            SizeChanged += (s, e) => PushToBottom();
        }

        void OnSourceInitialized(object sender, EventArgs e)
        {
            hwnd = new WindowInteropHelper(this).Handle;
            int ex = Native.GetWindowLong(hwnd, Native.GWL_EXSTYLE);
            Native.SetWindowLong(hwnd, Native.GWL_EXSTYLE, ex | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE);

            // Hacer que la ventana "pertenezca" al escritorio: queda debajo de todas las ventanas
            // normales y sobrevive a "Mostrar escritorio" (Win+D).
            IntPtr progman = Native.FindWindow("Progman", null);
            if (progman != IntPtr.Zero) Native.SetOwner(hwnd, progman);

            HwndSource.FromHwnd(hwnd).AddHook(WndProc);
            PushToBottom();
        }

        void PushToBottom()
        {
            if (hwnd == IntPtr.Zero) return;
            Native.SetWindowPos(hwnd, Native.HWND_BOTTOM, 0, 0, 0, 0,
                Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
        }

        IntPtr WndProc(IntPtr h, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == Native.WM_WINDOWPOSCHANGING)
            {
                // Cada vez que Windows intente cambiar el orden, forzamos que quede al fondo.
                var wp = (Native.WINDOWPOS)Marshal.PtrToStructure(lParam, typeof(Native.WINDOWPOS));
                wp.hwndInsertAfter = Native.HWND_BOTTOM;
                wp.flags &= ~Native.SWP_NOZORDER;
                Marshal.StructureToPtr(wp, lParam, false);
            }
            else if (msg == Native.WM_MOUSEACTIVATE)
            {
                handled = true;
                return new IntPtr(Native.MA_NOACTIVATE);
            }
            return IntPtr.Zero;
        }

        void OnLeftDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2)
            {
                ShowNext();
                return;
            }
            if (app.Locked) return;
            try { DragMove(); } catch { }
            app.SavePosition(key, Left, Top);
            PushToBottom();
        }

        static void SetOpacityNow(UIElement el, double v)
        {
            el.BeginAnimation(UIElement.OpacityProperty, null);
            el.Opacity = v;
        }

        static void Fade(UIElement el, double from, double to, int ms)
        {
            var a = new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(ms));
            a.EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut };
            el.BeginAnimation(UIElement.OpacityProperty, a);
        }

        public void Reveal()
        {
            revealTimer.Stop();
            if (back.Opacity < 1) Fade(back, back.Opacity, 1, 500);
            if (extra.Opacity < 1) Fade(extra, extra.Opacity, 1, 700);
        }

        public void ShowNext()
        {
            revealTimer.Stop();
            var c = deck.Next();
            if (c == null)
            {
                header.Text = label;
                front.Text = "Sin tarjetas";
                back.Text = "Agregá archivos .txt en " + deck.Folder;
                extra.Text = "";
                SetOpacityNow(back, 1);
                return;
            }

            header.Text = label + "   ·   " + deck.Position + " / " + deck.Count;
            front.Text = c.Front;
            back.Text = c.Back;
            extra.Text = c.Extra;
            extra.Visibility = string.IsNullOrEmpty(c.Extra) ? Visibility.Collapsed : Visibility.Visible;

            Fade(front, 0, 1, 450);
            double reveal = app.Cfg.GetDouble("revealSeconds", 8);
            if (reveal <= 0)
            {
                Fade(back, 0, 1, 450);
                Fade(extra, 0, 1, 450);
            }
            else
            {
                SetOpacityNow(back, 0);
                SetOpacityNow(extra, 0);
                revealTimer.Interval = TimeSpan.FromSeconds(reveal);
                revealTimer.Start();
            }
        }

        public void ReloadDeck()
        {
            deck.Load();
            ShowNext();
        }
    }

    public class AppMain : Application
    {
        const string AppName = "TarjetasInglesDev";
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        static Mutex mutex;

        public Config Cfg;
        public bool Locked;
        bool paused;
        string baseDir;
        CardWindow wEn, wDev;
        DispatcherTimer timer;
        WinForms.NotifyIcon tray;
        WinForms.ToolStripMenuItem miPause, miLock, miAuto;

        [STAThread]
        public static void Main()
        {
            bool created;
            mutex = new Mutex(true, AppName + "_SingleInstance", out created);
            if (!created) return;
            var app = new AppMain();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            app.Run();
        }

        static string ExePath
        {
            get { return System.Reflection.Assembly.GetExecutingAssembly().Location; }
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            baseDir = AppDomain.CurrentDomain.BaseDirectory;
            Cfg = new Config(Path.Combine(baseDir, "config.ini"));
            Cfg.SetDefault("intervalSeconds", 60);
            Cfg.SetDefault("revealSeconds", 8);
            Cfg.SetDefault("backgroundOpacity", 0.55);
            Cfg.SetDefault("cardWidth", 520);
            Cfg.SetDefault("fontScale", 1.0);
            Cfg.SetDefault("locked", false);
            Locked = Cfg.GetBool("locked", false);

            var rng = new Random();
            var en = new Deck(Path.Combine(baseDir, "tarjetas", "ingles"), rng);
            var dv = new Deck(Path.Combine(baseDir, "tarjetas", "dev"), rng);

            wEn = new CardWindow("ENGLISH", Color.FromRgb(0x86, 0xB9, 0xFF), en, this, "english");
            wDev = new CardWindow("DEV", Color.FromRgb(0x8C, 0xE0, 0xB0), dv, this, "dev");

            PlaceWindows();
            wEn.Show();
            wDev.Show();
            wEn.ShowNext();
            wDev.ShowNext();

            timer = new DispatcherTimer();
            timer.Interval = TimeSpan.FromSeconds(Math.Max(5, Cfg.GetDouble("intervalSeconds", 60)));
            timer.Tick += (s, ev) => { if (!paused) { wEn.ShowNext(); wDev.ShowNext(); } };
            timer.Start();

            BuildTray();

            if (!Cfg.Existed) SetAutostart(true);
            Cfg.Save();
        }

        static double SystemScale()
        {
            using (var g = Drawing.Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX / 96.0;
        }

        void PlaceWindows()
        {
            double scale = SystemScale();
            var screens = WinForms.Screen.AllScreens;
            var target = screens.FirstOrDefault(s => !s.Primary) ?? WinForms.Screen.PrimaryScreen;
            var wa = target.WorkingArea;
            double x = wa.X / scale, y = wa.Y / scale, w = wa.Width / scale, h = wa.Height / scale;
            double left = x + (w - wEn.Width) / 2;
            double top1 = y + h * 0.40;
            double top2 = top1 + 280;
            Place(wEn, left, top1, scale);
            Place(wDev, left, top2, scale);
        }

        void Place(CardWindow win, double defLeft, double defTop, double scale)
        {
            double l = Cfg.GetDouble(win.Key + ".left", double.NaN);
            double t = Cfg.GetDouble(win.Key + ".top", double.NaN);
            if (double.IsNaN(l) || double.IsNaN(t) || !OnAnyScreen(l, t, scale))
            {
                l = defLeft;
                t = defTop;
            }
            win.Left = l;
            win.Top = t;
        }

        static bool OnAnyScreen(double l, double t, double scale)
        {
            var p = new Drawing.Point((int)((l + 30) * scale), (int)((t + 30) * scale));
            return WinForms.Screen.AllScreens.Any(s => s.Bounds.Contains(p));
        }

        public void SavePosition(string key, double left, double top)
        {
            Cfg.Set(key + ".left", Math.Round(left, 1));
            Cfg.Set(key + ".top", Math.Round(top, 1));
            Cfg.Save();
        }

        static Drawing.Icon MakeIcon()
        {
            // Ícono embebido (src\app.ico), en el tamaño que usa la bandeja según la escala de pantalla
            try
            {
                using (var s = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico"))
                    if (s != null) return new Drawing.Icon(s, WinForms.SystemInformation.SmallIconSize);
            }
            catch { }

            var bmp = new Drawing.Bitmap(32, 32);
            using (var g = Drawing.Graphics.FromImage(bmp))
            {
                g.SmoothingMode = Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.Clear(Drawing.Color.Transparent);
                using (var b1 = new Drawing.SolidBrush(Drawing.Color.FromArgb(255, 0x86, 0xB9, 0xFF)))
                using (var b2 = new Drawing.SolidBrush(Drawing.Color.FromArgb(255, 0x8C, 0xE0, 0xB0)))
                using (var pen = new Drawing.Pen(Drawing.Color.FromArgb(255, 20, 24, 32), 2))
                {
                    g.FillRectangle(b1, 2, 4, 20, 15);
                    g.FillRectangle(b2, 10, 13, 20, 15);
                    g.DrawRectangle(pen, 10, 13, 20, 15);
                }
            }
            return Drawing.Icon.FromHandle(bmp.GetHicon());
        }

        void BuildTray()
        {
            var menu = new WinForms.ContextMenuStrip();

            menu.Items.Add("Siguiente tarjeta", null, (s, e) =>
            {
                wEn.ShowNext(); wDev.ShowNext();
                timer.Stop(); timer.Start();
            });
            menu.Items.Add("Mostrar respuestas", null, (s, e) => { wEn.Reveal(); wDev.Reveal(); });

            miPause = new WinForms.ToolStripMenuItem("Pausar rotación");
            miPause.CheckOnClick = true;
            miPause.Click += (s, e) => { paused = miPause.Checked; };
            menu.Items.Add(miPause);

            miLock = new WinForms.ToolStripMenuItem("Bloquear posición");
            miLock.CheckOnClick = true;
            miLock.Checked = Locked;
            miLock.Click += (s, e) => { Locked = miLock.Checked; Cfg.Set("locked", Locked); Cfg.Save(); };
            menu.Items.Add(miLock);

            menu.Items.Add(new WinForms.ToolStripSeparator());
            menu.Items.Add("Abrir carpeta de tarjetas", null, (s, e) =>
                Process.Start("explorer.exe", "\"" + Path.Combine(baseDir, "tarjetas") + "\""));
            menu.Items.Add("Recargar tarjetas", null, (s, e) => { wEn.ReloadDeck(); wDev.ReloadDeck(); });
            menu.Items.Add("Editar configuración", null, (s, e) =>
                Process.Start("notepad.exe", "\"" + Path.Combine(baseDir, "config.ini") + "\""));

            miAuto = new WinForms.ToolStripMenuItem("Iniciar con Windows");
            miAuto.Checked = IsAutostart();
            miAuto.Click += (s, e) => { SetAutostart(!IsAutostart()); miAuto.Checked = IsAutostart(); };
            menu.Items.Add(miAuto);

            menu.Items.Add(new WinForms.ToolStripSeparator());
            menu.Items.Add("Reiniciar", null, (s, e) => Restart());
            menu.Items.Add("Salir", null, (s, e) => Quit());

            tray = new WinForms.NotifyIcon
            {
                Icon = MakeIcon(),
                Text = "Tarjetas Inglés / Dev",
                ContextMenuStrip = menu,
                Visible = true
            };
            tray.DoubleClick += (s, e) => { wEn.ShowNext(); wDev.ShowNext(); timer.Stop(); timer.Start(); };
        }

        static bool IsAutostart()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
            {
                var v = k == null ? null : k.GetValue(AppName) as string;
                return v != null && v.IndexOf(ExePath, StringComparison.OrdinalIgnoreCase) >= 0;
            }
        }

        static void SetAutostart(bool on)
        {
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (on) k.SetValue(AppName, "\"" + ExePath + "\"");
                    else if (k.GetValue(AppName) != null) k.DeleteValue(AppName);
                }
            }
            catch { }
        }

        void Restart()
        {
            CleanupTray();
            try { mutex.ReleaseMutex(); } catch { }
            Process.Start(ExePath);
            Shutdown();
        }

        void Quit()
        {
            CleanupTray();
            Shutdown();
        }

        void CleanupTray()
        {
            if (tray != null) { tray.Visible = false; tray.Dispose(); tray = null; }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            CleanupTray();
            base.OnExit(e);
        }
    }
}
