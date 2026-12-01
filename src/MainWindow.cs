// newapp.txt. MainWindow.cs — окно: шапка со значком и названием, один стеклянный блок, строка состояния.
// Всё собрано из общих элементов (Ui.cs) и токенов (Tokens.cs): своих цветов, радиусов и длительностей здесь нет.
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DevTxt.NewApp
{
    partial class MainWindow : Window
    {
        const double W = 880, H = 560;
        // Значок-заготовка. Нарисуйте свой: строки из «.» (пусто), «#» (тело) и «E» (глаз) — см. README, «Значок».
        internal static readonly string[] Sprite = { "..######..", ".########.", "##########", "##E####E##", "##E####E##", "##########", "##########", ".########.", "..######.." };

        readonly bool demo;
        readonly Switch onTop;
        readonly Status status = new Status();
        readonly Btn coreBtn = new Btn();
        Border block;          // стеклянный блок с настройкой и связью
        bool? fakeOnline;      // запись (--record): выдуманная связь с core.txt вместо настоящей

        public MainWindow(bool demo)
        {
            this.demo = demo;
            Title = Program.Id + ".txt";
            Width = W; Height = H;
            // Родное окно Windows 11: системная рамка и тень, Mica, тема Windows, прилипание к краям экрана
            Ui.ThemeFollows = !demo;
            Ui.Native(this, false);
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = Ui.Bg;
            FontFamily = Ui.TextFont;
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);

            if (demo) Prefs.OnTop = true;   // выдуманное состояние для снимков
            onTop = new Switch(Prefs.OnTop, delegate(bool v) { Prefs.SetOnTop(v); });
            Topmost = Prefs.OnTop && !demo;
            Content = Build();
            Render();

            // Настройку могут поменять и здесь, и из core.txt — окно в любом случае показывает то, что есть
            Prefs.Changed += delegate { onTop.Value = Prefs.OnTop; Topmost = Prefs.OnTop && !demo; };
            AppHub.StatusChanged += Render;

        }

        // ───────── Разметка ─────────
        FrameworkElement Build()
        {
            // Общий каркас dev.txt: слева значок, имя и разделы, справа заголовок, страница и нижняя строка.
            // У нового приложения раздел пока один — добавляйте свои через shell.Add.
            var shell = new NavShell(this, Sprite, Program.Id, "версия " + Program.VersionText, Close);
            shell.Add("Главное", Ui.Glyph(""));
            shell.Selected = 0;
            shell.Title("Главное", "Заготовка приложения dev.txt: настройка и связь с core.txt");
            var footer = Ui.T("dev.txt™", Tokens.Size.Caption, Ui.Label3, FontWeights.Normal);
            footer.VerticalAlignment = VerticalAlignment.Center;
            shell.Bottom.Children.Add(footer);

            // Блок: настройка с переключателем, под ней — связь с core.txt и кнопка
            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
            text.Children.Add(Ui.T("Поверх остальных окон", Tokens.Size.Body, Ui.Label, FontWeights.Normal));
            var hint = Ui.T("Окно приложения не прячется за другими. Та же настройка есть в core.txt", Tokens.Size.Micro, Ui.Label3, FontWeights.Normal);
            hint.TextWrapping = TextWrapping.Wrap; hint.Margin = new Thickness(0, 1, 0, 0);
            text.Children.Add(hint);
            var setting = new DockPanel { LastChildFill = true, MinHeight = 30 };
            onTop.Root.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(onTop.Root, Dock.Right);
            setting.Children.Add(onTop.Root);
            setting.Children.Add(text);

            var line = new Border { Height = 1, Background = Ui.Separator, Margin = new Thickness(0, 16, 0, 16) };

            var link = new DockPanel { LastChildFill = true };
            coreBtn.Root.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(coreBtn.Root, Dock.Right);
            link.Children.Add(coreBtn.Root);
            status.Root.VerticalAlignment = VerticalAlignment.Center;
            status.Root.Margin = new Thickness(0, 0, 16, 0);
            link.Children.Add(status.Root);

            block = Ui.Block(new StackPanel { Children = { setting, line, link } }, true);
            block.Margin = new Thickness(32, 0, 32, 0);
            block.VerticalAlignment = VerticalAlignment.Top;
            shell.Body.Children.Add(block);
            return shell.Root;
        }

        // Приводит строку связи в соответствие с тем, что есть
        void Render()
        {
            // В --demo и в записи всё выдуманное: связь — по сцене (fakeOnline), core.txt будто бы стоит,
            // и снимок с гифками не зависят от того, что есть на этой машине
            bool online = fakeOnline.HasValue ? fakeOnline.Value : demo || AppHub.Online;
            bool installed = demo || CoreApp.Installed;
            if (online) status.Set("Связь с core.txt есть", Status.Kind.Ok);
            else if (installed) status.Set("core.txt не запущен — всё работает и без него", Status.Kind.None);
            else status.Set(CoreApp.Pitch, Status.Kind.None);
            // Дорога к core.txt: открыть, а если его нет — скачать (правило dev.txt: она есть в каждом приложении)
            coreBtn.Set(CoreApp.Label(online || installed), online || installed ? (Color?)null : Tokens.Palette.Brand, true, delegate { if (!demo) CoreApp.Go(AppHub.Online, AppHub.ShowCore); });
        }

        public void ShowWindow()
        {
            Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
        }

        // Рисует окно в файл PNG, не показывая его на экране
        public void Shot(string file)
        {
            var root = (FrameworkElement)Content;
            Content = null;
            root.Measure(new Size(W, H));
            root.Arrange(new Rect(0, 0, W, H));
            root.UpdateLayout();
            var bmp = new RenderTargetBitmap((int)(W * 1.5), (int)(H * 1.5), 144, 144, PixelFormats.Pbgra32);
            bmp.Render(root);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using (var f = System.IO.File.Create(file)) enc.Save(f);
        }

        // Значок приложения (Sprite) в PNG 256×256 с прозрачным фоном — так же, как он нарисован в шапке окна (Ui.Sprite).
        // Клетка — целое число точек, и значок стоит по целым точкам: края пикселей остаются чёткими.
        public static void SaveIcon(string file)
        {
            const int size = 256;
            int cols = Sprite[0].Length, rows = Sprite.Length, cell = size / Math.Max(cols, rows);
            var mark = Ui.Sprite(Sprite, cell * Math.Max(cols, rows));
            mark.Width = cell * cols; mark.Height = cell * rows;
            var canvas = new Canvas { Width = size, Height = size, Background = Brushes.Transparent };
            Canvas.SetLeft(mark, (size - cell * cols) / 2);
            Canvas.SetTop(mark, (size - cell * rows) / 2);
            canvas.Children.Add(mark);
            canvas.Measure(new Size(size, size));
            canvas.Arrange(new Rect(0, 0, size, size));
            canvas.UpdateLayout();
            var bmp = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(canvas);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using (var f = System.IO.File.Create(file)) enc.Save(f);
        }
    }
}
