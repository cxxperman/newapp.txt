// newapp.txt. Recorder.cs — короткие сцены окна в кадры PNG для гифок в README (ключ --record папка [--scene имя]).
// Данные только выдуманные (как у --demo и --shot). Окно приложения на экран не выходит: его содержимое стоит в кадре
// одного невидимого окна далеко за краем экрана, которое не берёт фокус и не попадает в Alt+Tab и на панель задач.
// Движение настоящее: идут те же анимации, что на экране (Ui.cs, Motion), а курсор выдуманный — элементы под ним
// получают те же MouseEnter, MouseLeave и нажатие, что от настоящей мыши. Кадр снимается RenderTargetBitmap 25 раз
// в секунду по часам: если снимок кадра не успел, следующий номер повторяет его, и запись идёт с той же скоростью,
// что и на экране. Хаб, реестр, сеть и диск (кроме папки с кадрами) не трогаются.
//
// Файл из двух частей. Первая — движок записи (RecScene, RecPointer, DemoLook, Recorder): он общий для семьи dev.txt,
// пришёл из dock.txt, и в новом приложении его не трогают. Вторая — сцены самого приложения (в конце файла, partial
// class MainWindow): их пишут свои, по одной на гифку в README, и добавляют имя в Recorder.Scenes.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;

namespace DevTxt.NewApp
{
    // ═════════ Движок записи: общий для семьи dev.txt, в новом приложении не меняется ═════════

    // Сцена: что в кадре, его размер, сколько длится и что происходит в момент t (мс от начала)
    class RecScene
    {
        public Grid Root;
        public double W, H, Scale = 2;
        public int Ms;
        public Action<long> Step;
        public readonly RecPointer Pointer = new RecPointer();
        readonly List<KeyValuePair<long, Action>> events = new List<KeyValuePair<long, Action>>();
        int fired;
        FrameworkElement hot;   // элемент под выдуманным курсором

        // Разовое событие: щелчок, появление окна, буква в поиске. События идут по времени, каждое — один раз.
        public void At(long ms, Action a)
        {
            int i = events.Count;
            while (i > 0 && events[i - 1].Key > ms) i--;
            events.Insert(i, new KeyValuePair<long, Action>(ms, a));
        }

        public void Run(long t)
        {
            while (fired < events.Count && events[fired].Key <= t) events[fired++].Value();
            if (Step != null) Step(t);
        }

        // Курсор — поверх всего кадра
        public void AddPointer()
        {
            Panel.SetZIndex(Pointer.Root, 1000);
            Root.Children.Add(Pointer.Root);
        }

        // Где элемент в кадре (после раскладки)
        public Rect Bounds(FrameworkElement e)
        {
            return e.TransformToAncestor(Root).TransformBounds(new Rect(0, 0, e.ActualWidth, e.ActualHeight));
        }

        public Point Centre(FrameworkElement e)
        {
            Rect r = Bounds(e);
            return new Point(r.X + r.Width / 2, r.Y + r.Height / 2);
        }

        // Наведение: курсор в p — элемент из targets под ним получает MouseEnter, прежний — MouseLeave, как от мыши
        public void Hover(Point p, params FrameworkElement[] targets)
        {
            FrameworkElement now = null;
            foreach (FrameworkElement e in targets) if (e.IsVisible && Bounds(e).Contains(p)) now = e;
            if (now == hot) return;
            if (hot != null) hot.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, Environment.TickCount) { RoutedEvent = UIElement.MouseLeaveEvent });
            hot = now;
            if (hot != null) hot.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, Environment.TickCount) { RoutedEvent = UIElement.MouseEnterEvent });
        }

        // Нажатие и отпускание левой кнопки над элементом — те же события, что от мыши; стрелка при нажатии сжимается
        public void Press(FrameworkElement e, bool down)
        {
            Pointer.Press(down);
            if (e == null) return;
            e.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
            {
                RoutedEvent = down ? UIElement.MouseLeftButtonDownEvent : UIElement.MouseLeftButtonUpEvent
            });
        }
    }

    // Нарисованный курсор: обычная стрелка Windows, при нажатии чуть сжимается
    class RecPointer
    {
        public readonly Canvas Root = new Canvas { IsHitTestVisible = false, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Width = 0, Height = 0 };
        readonly TranslateTransform at = new TranslateTransform();
        readonly ScaleTransform press = new ScaleTransform(1, 1);

        public RecPointer()
        {
            var arrow = new Path
            {
                Data = Geometry.Parse("M0,0 L0,17 L4.1,13.1 L7,19.6 L9.8,18.4 L6.9,12 L12.4,12 Z"), Fill = Brushes.White, Stroke = Brushes.Black, StrokeThickness = 1.1,
                StrokeLineJoin = PenLineJoin.Round, RenderTransform = press,
                Effect = new DropShadowEffect { BlurRadius = 4, ShadowDepth = 1.5, Direction = 270, Opacity = 0.45, Color = Colors.Black }
            };
            Root.Children.Add(arrow);
            Root.RenderTransform = at;
        }

        public void Move(Point p) { at.X = p.X; at.Y = p.Y; }
        public void Press(bool down) { press.ScaleX = press.ScaleY = down ? 0.86 : 1; }
        public bool Visible { set { Root.Visibility = value ? Visibility.Visible : Visibility.Hidden; } }
    }

    // Общий вид выдуманного рабочего стола: одни и те же обои под гифками всей семьи dev.txt
    static class DemoLook
    {
        // Тень окна на рабочем столе — как у окон Windows 11 (в токенах теней нет: они только здесь, в записи)
        const double ShadowBlur = 36, ShadowDepth = 10, ShadowOpacity = 0.5;

        // Выдуманные обои: тёмная основа, по ней сине-фиолетовый градиент и розоватое свечение снизу справа
        public static Grid Wallpaper()
        {
            var g = new Grid { Background = new SolidColorBrush(Tokens.Dark.Surface), IsHitTestVisible = false };
            g.Children.Add(new Border { Background = new LinearGradientBrush(Ui.Alpha(Tokens.Palette.Blue, 0.62), Ui.Alpha(Tokens.Palette.Purple, 0.62), 20) });
            var glow = new RadialGradientBrush(Ui.Alpha(Tokens.Palette.Pink, 0.38), Ui.Alpha(Tokens.Palette.Pink, 0)) { Center = new Point(0.82, 1.05), GradientOrigin = new Point(0.82, 1.05), RadiusX = 0.55, RadiusY = 0.9 };
            g.Children.Add(new Border { Background = glow });
            return g;
        }

        // Окно на рабочем столе: содержимое w×h со скруглёнными углами окна Windows 11, тонкой кромкой и тенью
        public static Grid Window(FrameworkElement content, double w, double h)
        {
            double r = Tokens.Radius.Block;
            var frame = new Grid { Width = w, Height = h, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
            frame.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(r), Background = Ui.Bg,
                Effect = new DropShadowEffect { BlurRadius = ShadowBlur, ShadowDepth = ShadowDepth, Direction = 270, Opacity = ShadowOpacity, Color = Colors.Black }
            });
            var body = new Grid { Clip = new RectangleGeometry(new Rect(0, 0, w, h), r, r) };
            content.Width = w; content.Height = h;
            content.HorizontalAlignment = HorizontalAlignment.Left; content.VerticalAlignment = VerticalAlignment.Top;
            body.Children.Add(content);
            frame.Children.Add(body);
            frame.Children.Add(new Border { CornerRadius = new CornerRadius(r), BorderBrush = Ui.Rim, BorderThickness = new Thickness(1), IsHitTestVisible = false });
            return frame;
        }
    }

    static class Recorder
    {
        // Сцены приложения: первая — та, что без --scene (hero, главная гифка README)
        public static readonly string[] Scenes = { "hero", "hub" };
        public const int FrameMs = 40;   // 25 кадров в секунду

        // Имя сцены из --scene: без него — hero; незнакомое — null
        public static string SceneName(string name)
        {
            if (string.IsNullOrEmpty(name)) return Scenes[0];
            return Array.IndexOf(Scenes, name) >= 0 ? name : null;
        }

        // Путь курсора по опорным точкам: t, x, y, t, x, y… Между точками — плавно разгоняется и тормозит.
        public static Point Track(double t, params double[] k)
        {
            if (t <= k[0]) return new Point(k[1], k[2]);
            for (int i = 0; i + 5 < k.Length; i += 3)
            {
                if (t > k[i + 3]) continue;
                double u = Smooth((t - k[i]) / Math.Max(1, k[i + 3] - k[i]));
                return new Point(k[i + 1] + (k[i + 4] - k[i + 1]) * u, k[i + 2] + (k[i + 5] - k[i + 2]) * u);
            }
            return new Point(k[k.Length - 2], k[k.Length - 1]);
        }

        public static double Smooth(double u)
        {
            u = Math.Max(0, Math.Min(1, u));
            return u * u * (3 - 2 * u);
        }

        // Записывает сцену в папку: 0001.png, 0002.png… Код выхода 0 — всё записано; 2 — незнакомая сцена; 1 — не вышло.
        public static int Run(Application app, string folder, string name)
        {
            string scene = SceneName(name);
            if (scene == null) { Console.Error.WriteLine("нет такой сцены: " + name + " (есть " + string.Join(", ", Scenes) + ")"); return 2; }
            Directory.CreateDirectory(folder);
            // Прежние кадры этой папки (только 0001.png и т. п.) убираются, чтобы короткая запись не смешалась с длинной
            foreach (string f in Directory.GetFiles(folder, "*.png"))
                if (Regex.IsMatch(System.IO.Path.GetFileName(f), @"^\d{4}\.png$")) File.Delete(f);

            RecScene s = Build(scene);
            TextElement.SetFontFamily(s.Root, Ui.TextFont);
            TextOptions.SetTextFormattingMode(s.Root, TextFormattingMode.Ideal);
            s.AddPointer();

            // Невидимое окно: далеко за краем любого монитора, без фокуса, без Alt+Tab и панели задач
            var host = new Window
            {
                Title = Program.Id + ".txt — запись", WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, ShowActivated = false, Topmost = false,
                WindowStartupLocation = WindowStartupLocation.Manual, Left = -32000, Top = -32000, Width = s.W, Height = s.H, Background = Ui.Bg, Content = s.Root,
                FontFamily = Ui.TextFont
            };
            host.SourceInitialized += delegate { Unseen(new WindowInteropHelper(host).Handle); };

            int pw = (int)Math.Round(s.W * s.Scale), ph = (int)Math.Round(s.H * s.Scale), total = s.Ms / FrameMs, written = 0, result = 1;
            var rtb = new RenderTargetBitmap(pw, ph, 96 * s.Scale, 96 * s.Scale, PixelFormats.Pbgra32);
            // Сжатие в PNG — в фоне, в несколько потоков: снимок кадра на главном потоке не ждёт диска
            var queue = new BlockingCollection<KeyValuePair<byte[], int[]>>(24);
            var workers = new List<Thread>();
            Exception failure = null;
            for (int i = 0; i < Math.Max(2, Math.Min(4, Environment.ProcessorCount - 1)); i++)
            {
                var th = new Thread(delegate()
                {
                    foreach (var job in queue.GetConsumingEnumerable())
                    {
                        try
                        {
                            BitmapSource bmp = BitmapSource.Create(pw, ph, 96 * s.Scale, 96 * s.Scale, PixelFormats.Pbgra32, null, job.Key, pw * 4);
                            var enc = new PngBitmapEncoder();
                            enc.Frames.Add(BitmapFrame.Create(bmp));
                            byte[] png;
                            using (var ms = new MemoryStream()) { enc.Save(ms); png = ms.ToArray(); }
                            foreach (int n in job.Value) File.WriteAllBytes(System.IO.Path.Combine(folder, n.ToString("0000") + ".png"), png);
                        }
                        catch (Exception e) { failure = e; }
                    }
                });
                th.IsBackground = true;
                th.Start();
                workers.Add(th);
            }

            var clock = Stopwatch.StartNew();
            long start = -1;
            EventHandler frame = null;
            Action finish = delegate
            {
                CompositionTarget.Rendering -= frame;
                queue.CompleteAdding();
                foreach (Thread th in workers) th.Join();
                result = failure == null ? 0 : 1;
                if (failure != null) Console.Error.WriteLine(failure);
                try { host.Close(); } catch { }
                app.Shutdown();
            };
            frame = delegate
            {
                if (start < 0) start = clock.ElapsedMilliseconds;
                long t = clock.ElapsedMilliseconds - start;
                s.Run(t);
                int due = Math.Min(total, (int)(t / FrameMs) + 1);
                if (due <= written) return;
                s.Root.UpdateLayout();
                rtb.Clear();
                rtb.Render(s.Root);
                var px = new byte[pw * ph * 4];
                rtb.CopyPixels(px, pw * 4, 0);
                var numbers = new int[due - written];
                for (int i = 0; i < numbers.Length; i++) numbers[i] = written + 1 + i;
                written = due;
                queue.Add(new KeyValuePair<byte[], int[]>(px, numbers));
                if (written >= total) finish();
            };
            host.ContentRendered += delegate { CompositionTarget.Rendering += frame; };
            // Что-то пошло не так и кадры не идут — не висим вечно
            var guard = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(s.Ms + 30000) };
            guard.Tick += delegate { guard.Stop(); Console.Error.WriteLine("запись не закончилась вовремя"); result = 1; app.Shutdown(); };
            guard.Start();
            host.Show();
            app.Run();
            return result;
        }

        // Сцена приложения: окно с выдуманными данными (как у --demo), но на экран оно не выходит
        internal static RecScene Build(string scene)
        {
            return new MainWindow(true).Record(scene);
        }

        // Окно записи не берёт фокус и не попадает в Alt+Tab: WS_EX_NOACTIVATE и WS_EX_TOOLWINDOW
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);
        const int GWL_EXSTYLE = -20;
        const long WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;

        static void Unseen(IntPtr hwnd)
        {
            long ex = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
            SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(ex | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW));
        }
    }

    // ═════════ Сцены приложения: замените своими ═════════
    // Каждая сцена — одна гифка в README: hero — главная под шапкой, остальные — в «Что умеет». Сцена берёт настоящее
    // окно с выдуманными данными, ставит его на обои (DemoLook) и по времени (At, Step) двигает курсор и меняет
    // состояние теми же путями, что и в жизни. Новая сцена: метод здесь, ветка в Record и имя в Recorder.Scenes.
    partial class MainWindow
    {
        const double RecMargin = 24;   // поле обоев вокруг окна: небольшое — гифка шириной 720

        // Содержимое окна вынимается из него (как в Shot) и раскладывается в размер окна
        FrameworkElement RecContent()
        {
            var root = (FrameworkElement)Content;
            Content = null;
            root.Measure(new Size(W, H));
            root.Arrange(new Rect(0, 0, W, H));
            root.UpdateLayout();
            return root;
        }

        // Кадр w×h: обои во весь кадр, на них окно со сдвигом (x, y)
        static Grid RecFrame(FrameworkElement window, double w, double h, double x, double y)
        {
            var root = new Grid { Width = w, Height = h, ClipToBounds = true };
            root.Children.Add(DemoLook.Wallpaper());
            var win = DemoLook.Window(window, W, H);
            win.Margin = new Thickness(x, y, 0, 0);
            root.Children.Add(win);
            return root;
        }

        internal RecScene Record(string scene)
        {
            // В записи всё выдуманное, как у --demo (core.txt будто бы стоит); настройка сначала выключена
            Prefs.OnTop = false;
            onTop.Value = false;
            if (scene == "hub") return RecordHub();
            return RecordHero();
        }

        // Герой: курсор входит, щёлкает «Поверх остальных окон» — переключатель переезжает; потом наводится на кнопку
        // core.txt — она подсвечивается — и уходит
        RecScene RecordHero()
        {
            fakeOnline = true;
            Render();
            var sc = new RecScene { Ms = 5600, W = W + 2 * RecMargin, H = H + 2 * RecMargin };
            sc.Root = RecFrame(RecContent(), sc.W, sc.H, RecMargin, RecMargin);
            FrameworkElement sw = onTop.Root, btn = coreBtn.Root;
            double[] path = null;
            sc.Step = delegate(long t)
            {
                if (path == null)
                {
                    // Цели — по раскладке кадра: она есть, когда окно записи уже нарисовано
                    Point s = sc.Centre(sw), b = sc.Centre(btn);
                    path = new double[] { 0, sc.W + 10, sc.H * 0.78, 250, sc.W + 10, sc.H * 0.78, 1300, s.X, s.Y, 1800, s.X, s.Y, 2900, b.X, b.Y, 4200, b.X, b.Y, 5100, b.X + 150, b.Y + 170 };
                }
                Point p = Recorder.Track(t, path);
                sc.Pointer.Move(p);
                sc.Hover(p, sw, btn);
            };
            // Щелчок: переключатель меняется по нажатию, как от мыши, и меняет настройку (Prefs.SetOnTop)
            sc.At(1400, delegate { sc.Press(sw, true); });
            sc.At(1520, delegate { sc.Press(sw, false); });
            return sc;
        }

        // Хаб: core.txt не запущен — приложение работает само; связь появилась — строка меняется; потом настройку
        // меняют на странице core.txt (settings.set) — переключатель в окне переезжает сам, без курсора
        RecScene RecordHub()
        {
            fakeOnline = false;
            Render();
            FrameworkElement content = RecContent();
            // Кадр крупнее: только правая часть окна — заголовок и блок; левая панель и пустой низ за краем кадра
            double cut = NavShell.PaneW, bottom = block.TranslatePoint(new Point(0, block.ActualHeight), content).Y;
            var sc = new RecScene { Ms = 4800, W = W - cut + RecMargin, H = RecMargin + bottom + 2 * RecMargin };
            sc.Root = RecFrame(content, sc.W, sc.H, -cut, RecMargin);
            sc.Pointer.Visible = false;   // курсор тут ни при чём: всё приходит из хаба
            // Связь появилась (AppHub.StatusChanged → Render)
            sc.At(1300, delegate { fakeOnline = true; Render(); });
            // core.txt прислал settings.set — тот же путь, что у настоящей команды из хаба
            sc.At(2900, delegate { AppHub.Apply("onTop", true); });
            return sc;
        }
    }
}
