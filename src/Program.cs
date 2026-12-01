// newapp.txt — заготовка приложения dev.txt™: окно в общем виде и связь с хабом с первого дня.
// Ключи для проверки:
//   --demo              выдуманное состояние; хаб, диск и сеть не трогаются
//   --shot файл.png     нарисовать окно в файл и выйти (обычно вместе с --demo)
//   --selftest          проверить настройки, их описание для хаба и работу без хаба; код выхода 0 — всё в порядке
//   --headless          запуститься без окна: только связь с хабом (для проверок протокола)
//   --record папка      записать короткую сцену (4–6 с) в кадры PNG 0001.png, 0002.png… (25 в секунду) для гифки и выйти;
//                       сам включает --demo, на экран ничего не выходит: окно записи — за краем экрана, без фокуса.
//                       Прежние кадры вида 0001.png в папке удаляются. --scene hero|hub (по умолчанию hero):
//                       hero — щелчок по переключателю и наведение на кнопку core.txt; hub — связь с core.txt
//                       появляется, и настройка меняется из core.txt. Незнакомая сцена — код выхода 2. Сцены — в Recorder.cs
//   --icon файл.png     нарисовать значок приложения (Sprite) в PNG 256×256 с прозрачным фоном и выйти
// Для проверок же: NEWAPP_HUB_PORT — хаб на другом порту, NEWAPP_DATA — другая папка для настроек.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;

namespace DevTxt.NewApp
{
    static class Program
    {
        // Имя в хабе, в каталоге core.txt и в папке настроек — строчными латинскими; Name — имя файла и процесса
        public const string Id = "newapp", Name = "NewApp";

        public static string VersionText
        {
            get { Version v = typeof(Program).Assembly.GetName().Version; return v.Major + "." + v.Minor + "." + v.Build; }
        }

        [STAThread]
        static int Main(string[] args)
        {
            bool demo = Array.IndexOf(args, "--demo") >= 0, headless = Array.IndexOf(args, "--headless") >= 0;
            string shot = Arg(args, "--shot"), record = Arg(args, "--record"), icon = Arg(args, "--icon");
            if (Array.IndexOf(args, "--selftest") >= 0) return SelfTest.Run();
            if (icon != null) { MainWindow.SaveIcon(icon); return 0; }
            // Запись сцены (Recorder.cs) — только выдуманное, как --demo и --shot
            if (record != null) demo = true;

            bool created = true;
            Mutex mutex = null;
            if (shot == null && !demo) mutex = new Mutex(true, "devtxt_" + Id + "_single_instance", out created);
            if (!created)
            {
                // Уже запущено: просим показать окно и выходим
                try { EventWaitHandle.OpenExisting("devtxt_" + Id + "_show").Set(); } catch { }
                return 0;
            }

            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            if (demo) Prefs.Persist = false; else Prefs.Load();
            if (record != null) return Recorder.Run(app, record, Arg(args, "--scene"));
            var w = new MainWindow(demo);
            if (shot != null) { w.Shot(shot); return 0; }

            if (!demo)
            {
                AppHub.Show = w.ShowWindow;
                AppHub.Start(w.Dispatcher);
                var show = new EventWaitHandle(false, EventResetMode.AutoReset, "devtxt_" + Id + "_show");
                new Thread(delegate() { while (true) { show.WaitOne(); w.Dispatcher.BeginInvoke(new Action(w.ShowWindow)); } }) { IsBackground = true }.Start();
            }
            w.Closed += delegate { AppHub.Stop(); app.Shutdown(); };
            if (!headless) w.Show();
            app.Run();
            GC.KeepAlive(mutex);
            return 0;
        }

        // Значение ключа: «--shot файл» → «файл»; ключа нет — null
        static string Arg(string[] args, string key)
        {
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == key) return args[i + 1];
            return null;
        }
    }

    // Настройки приложения. Здесь одна — для примера; свои добавляются рядом по тому же образцу.
    static class Prefs
    {
        public static bool OnTop;            // окно поверх остальных
        public static bool Persist = true;   // false — ничего не писать на диск (--demo)
        public static event Action Changed;  // вызывается в потоке окна

        public static string Dir
        {
            get
            {
                string test = Environment.GetEnvironmentVariable("NEWAPP_DATA");
                if (!string.IsNullOrEmpty(test)) return test;
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "dev.txt", Program.Id);
            }
        }
        static string FilePath { get { return Path.Combine(Dir, "settings.json"); } }

        public static void Load()
        {
            try
            {
                var d = new JavaScriptSerializer().DeserializeObject(File.ReadAllText(FilePath)) as Dictionary<string, object>;
                object v;
                if (d != null && d.TryGetValue("onTop", out v) && v is bool) OnTop = (bool)v;
            }
            catch { }   // файла ещё нет или он испорчен — остаются значения по умолчанию
        }

        public static void Save()
        {
            if (!Persist) return;
            try
            {
                Directory.CreateDirectory(Dir);
                File.WriteAllText(FilePath, new JavaScriptSerializer().Serialize(new Dictionary<string, object> { { "onTop", OnTop } }));
            }
            catch { }
        }

        // true — значение действительно поменялось
        public static bool SetOnTop(bool on)
        {
            if (OnTop == on) return false;
            OnTop = on;
            Save();
            if (Changed != null) Changed();
            return true;
        }
    }

    static class SelfTest
    {
        static int failed;
        static void Check(bool ok, string what) { if (!ok) { failed++; Console.Error.WriteLine("FAIL  " + what); } }

        static bool Throws(Action a) { try { a(); return false; } catch { return true; } }
        static bool Near(double a, double b) { return Math.Abs(a - b) < 0.001; }

        static Dictionary<string, object> FirstItem(Dictionary<string, object> settings)
        {
            var groups = settings["groups"] as object[];
            var items = ((Dictionary<string, object>)groups[0])["items"] as object[];
            return (Dictionary<string, object>)items[0];
        }

        public static int Run()
        {
            Prefs.Persist = false;
            Prefs.OnTop = false;

            Check(System.Text.RegularExpressions.Regex.IsMatch(Program.Id, "^[a-z][a-z0-9-]{0,31}$") && Program.Id != "hub", "app id fits the hub rule");
            foreach (string row in MainWindow.Sprite) Check(row.Length == MainWindow.Sprite[0].Length, "sprite rows are of equal length");

            // Описание настроек — в том виде, в каком его ждёт core.txt
            var item = FirstItem(AppHub.Settings());
            Check((string)item["key"] == "onTop" && (string)item["type"] == "switch" && item["value"] is bool && !(bool)item["value"], "settings describe the switch, off by default");
            Check(!string.IsNullOrEmpty(item["label"] as string), "the switch has a label");
            string json = new JavaScriptSerializer().Serialize(HubLink.Msg("type", "state", "topic", AppHub.Topic, "data", AppHub.Settings()));
            var back = new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>;
            Check(back != null && (string)back["topic"] == Program.Id + ".settings" && FirstItem((Dictionary<string, object>)back["data"])["value"] is bool, "settings survive JSON");

            // settings.set: значение меняется, о нём сообщают один раз, чужой ключ и не то значение отклоняются
            int fired = 0;
            Action count = delegate { fired++; };
            Prefs.Changed += count;
            AppHub.Apply("onTop", true);
            Check(Prefs.OnTop && (bool)FirstItem(AppHub.Settings())["value"], "settings.set changes the value");
            AppHub.Apply("onTop", true);
            Check(fired == 1, "an unchanged value is not announced again, announced " + fired);
            Check(Throws(delegate { AppHub.Apply("noSuchKey", true); }), "unknown key is refused");
            Check(Throws(delegate { AppHub.Apply("onTop", "yes"); }), "a value of the wrong kind is refused");
            Check(Throws(delegate { AppHub.Apply(null, null); }), "empty arguments are refused");
            Check(Prefs.OnTop, "refused commands change nothing");
            Prefs.Changed -= count;

            // hub.theme: «Меньше движения» читается только из настоящего «да»
            Check(AppHub.ReadReduced(HubLink.Msg("mode", "dark", "accent", null, "reducedMotion", true)), "reducedMotion: true is read");
            Check(!AppHub.ReadReduced(HubLink.Msg("mode", "dark", "reducedMotion", false)) && !AppHub.ReadReduced(HubLink.Msg("reducedMotion", "yes")) && !AppHub.ReadReduced(null) && !AppHub.ReadReduced("x"), "anything else is not reduced motion");

            // Настройки переживают запись и чтение
            string dir = Path.Combine(Path.GetTempPath(), Program.Id + "-test-" + System.Diagnostics.Process.GetCurrentProcess().Id);
            Environment.SetEnvironmentVariable("NEWAPP_DATA", dir);
            try
            {
                Prefs.Persist = true;
                Prefs.OnTop = true;
                Prefs.Save();
                Prefs.OnTop = false;
                Prefs.Load();
                Check(Prefs.OnTop, "settings survive saving and loading");
                File.WriteAllText(Path.Combine(dir, "settings.json"), "{ not json");
                Prefs.OnTop = false;
                Prefs.Load();
                Check(!Prefs.OnTop, "a broken settings file is ignored");
            }
            finally
            {
                Prefs.Persist = false;
                try { Directory.Delete(dir, true); } catch { }
            }

            // Без хаба: клиент ничего не бросает и остаётся «не на связи». Порт 9 никто не слушает.
            var link = new HubLink(Program.Id, Program.Name, Program.VersionText, 9);
            Check(!Throws(delegate { link.Start(); link.State(AppHub.Topic, AppHub.Settings()); link.Command("core", "show", null); Thread.Sleep(300); link.Stop(); }), "no hub — nothing throws");
            Check(!link.Online, "no hub — the app is simply offline");

            // --record: сцена по имени, без имени — hero, незнакомая — нет; путь курсора идёт от точки к точке
            Check(Recorder.SceneName(null) == "hero" && Recorder.SceneName("hero") == "hero" && Recorder.SceneName("hub") == "hub" && Recorder.SceneName("dock") == null, "record scene names");
            Point rp = Recorder.Track(50, 0, 0, 0, 100, 10, 20), rs = Recorder.Track(-5, 0, 0, 0, 100, 10, 20), re = Recorder.Track(500, 0, 0, 0, 100, 10, 20);
            Check(Near(rp.X, 5) && Near(rp.Y, 10) && Near(rs.X, 0) && Near(rs.Y, 0) && Near(re.X, 10) && Near(re.Y, 20), "record cursor track");
            // Каждая сцена строится без окна на экране и без хаба и доигрывается до конца: настройка в итоге включена
            // (в hero — щелчком, в hub — командой settings.set). Диск не трогается: Persist выключен.
            foreach (string name in Recorder.Scenes)
            {
                string scene = name;
                Check(!Throws(delegate
                {
                    RecScene sc = Recorder.Build(scene);
                    Check(sc.Root != null && sc.W > 0 && sc.H > 0 && sc.Ms > 0 && !Prefs.OnTop, "record " + scene + ": the scene is built, the setting starts off");
                    sc.Root.Measure(new Size(sc.W, sc.H));
                    sc.Root.Arrange(new Rect(0, 0, sc.W, sc.H));
                    sc.Root.UpdateLayout();
                    for (long t = 0; t <= sc.Ms; t += Recorder.FrameMs) sc.Run(t);
                    Check(Prefs.OnTop, "record " + scene + ": the setting ends on");
                }), "record " + scene + " plays without a window and a hub");
            }
            Check(!AppHub.Online, "recording does not connect to the hub");

            Console.WriteLine(failed == 0 ? "all passed" : failed + " failed");
            return failed == 0 ? 0 : 1;
        }
    }
}
