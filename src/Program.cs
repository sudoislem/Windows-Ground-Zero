using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Threading;

namespace GroundZero
{
    /// <summary>Loads embedded, uncompiled XAML at runtime.</summary>
    public static class PageFactory
    {
        public static Stream OpenResource(string fullName)
        {
            Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(fullName);
            if (s == null) throw new InvalidOperationException("Embedded UI resource not found: " + fullName);
            return s;
        }

        public static UserControl LoadPage(string pageName)
        {
            UserControl page;
            using (Stream s = OpenResource("GroundZero.Pages." + pageName + ".xaml"))
            {
                page = (UserControl)XamlReader.Load(s);
            }
            // Keep freshly opened pages at the top of their scroll area.
            ScrollViewer scroller = page.FindName("TweakScroll") as ScrollViewer;
            if (scroller != null)
            {
                scroller.Loaded += delegate
                {
                    scroller.ScrollToTop();
                    scroller.Dispatcher.BeginInvoke(new Action(delegate { scroller.ScrollToTop(); }), DispatcherPriority.ApplicationIdle);
                };
            }
            return page;
        }
    }

    /// <summary>Swaps the color dictionary between the light (default) and dark palettes.</summary>
    public static class ThemeManager
    {
        public static bool IsDark { get; private set; }

        private static string SettingsPath
        {
            get
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GroundZero");
                return Path.Combine(dir, "settings.txt");
            }
        }

        public static void Initialize()
        {
            bool dark = false;
            try
            {
                if (File.Exists(SettingsPath))
                    dark = File.ReadAllText(SettingsPath).Trim().Equals("dark", StringComparison.OrdinalIgnoreCase);
            }
            catch { }
            Apply(dark);
        }

        public static void Apply(bool dark)
        {
            Application app = Application.Current;
            if (app == null) return;
            ResourceDictionary colors;
            using (Stream s = PageFactory.OpenResource(dark ? "GroundZero.ColorsDark.xaml" : "GroundZero.ColorsLight.xaml"))
            {
                colors = (ResourceDictionary)XamlReader.Load(s);
            }
            int index = -1;
            for (int i = 0; i < app.Resources.MergedDictionaries.Count; i++)
            {
                if (app.Resources.MergedDictionaries[i].Contains("BgBrush")) { index = i; break; }
            }
            if (index >= 0) app.Resources.MergedDictionaries[index] = colors;
            else app.Resources.MergedDictionaries.Add(colors);
            IsDark = dark;
        }

        public static void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath));
                File.WriteAllText(SettingsPath, IsDark ? "dark" : "light");
            }
            catch { }
        }
    }

    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            // Block unsupported Windows versions before any window or change is made.
            if (!WindowsSupport.IsCurrentSupported)
            {
                MessageBox.Show(WindowsSupport.UnsupportedMessage(WindowsSupport.GetBuildNumber(), WindowsSupport.GetProductName()),
                    "Ground Zero — unsupported Windows version", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            Application app = new Application();
            app.ShutdownMode = ShutdownMode.OnMainWindowClose;

            try
            {
                using (Stream s = PageFactory.OpenResource("GroundZero.Theme.xaml"))
                {
                    ResourceDictionary theme = (ResourceDictionary)XamlReader.Load(s);
                    app.Resources.MergedDictionaries.Add(theme);
                }
                ThemeManager.Initialize();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ground Zero could not load its interface theme.\n\n" + ex.Message, "Ground Zero", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            app.DispatcherUnhandledException += delegate(object sender, DispatcherUnhandledExceptionEventArgs e)
            {
                try
                {
                    string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GroundZero");
                    Directory.CreateDirectory(dir);
                    File.AppendAllText(Path.Combine(dir, "crash.log"),
                        "[" + DateTime.Now.ToString("o") + "] " + e.Exception + Environment.NewLine + Environment.NewLine);
                }
                catch { }
                MessageBox.Show("Something unexpected went wrong in the interface:\n\n" + e.Exception.Message +
                    "\n\nNo further changes are being made. Details were written to %LOCALAPPDATA%\\GroundZero\\crash.log.",
                    "Ground Zero — unexpected error", MessageBoxButton.OK, MessageBoxImage.Error);
                e.Handled = true;
                app.Shutdown(1);
            };

            Window window = MainWindowFactory.Create();
            app.MainWindow = window;
            app.Run(window);
        }
    }
}
