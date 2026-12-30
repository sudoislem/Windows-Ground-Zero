using System;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace GroundZero
{
    public static class MainWindowFactory
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        public static Window Create()
        {
            Window window;
            using (Stream s = PageFactory.OpenResource("GroundZero.MainWindow.xaml"))
            {
                window = (Window)XamlReader.Load(s);
            }

            MainViewModel vm = new MainViewModel();
            window.DataContext = vm;

            // Window icon from the executable's embedded icon.
            try
            {
                System.Drawing.Icon icon = System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
                if (icon != null)
                {
                    window.Icon = Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                }
            }
            catch { }

            Border root = window.FindName("RootShell") as Border;
            Button btnMin = window.FindName("BtnMinimize") as Button;
            Button btnMax = window.FindName("BtnMaximize") as Button;
            Button btnClose = window.FindName("BtnClose") as Button;

            if (btnMin != null) btnMin.Click += delegate { window.WindowState = WindowState.Minimized; };
            if (btnMax != null) btnMax.Click += delegate
            {
                window.WindowState = window.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            };
            if (btnClose != null) btnClose.Click += delegate { window.Close(); };

            Action updateChrome = delegate
            {
                bool max = window.WindowState == WindowState.Maximized;
                if (root != null) root.Margin = max ? new Thickness(7) : new Thickness(0);
                if (btnMax != null) btnMax.Content = max ? "\uE923" : "\uE922";
                if (btnMax != null) btnMax.ToolTip = max ? "Restore down" : "Maximize";
            };
            window.StateChanged += delegate { updateChrome(); };
            updateChrome();

            window.SourceInitialized += delegate
            {
                try
                {
                    // Rounded corners on Windows 11 (ignored on Windows 10).
                    IntPtr hwnd = new WindowInteropHelper(window).Handle;
                    int pref = 2; // DWMWCP_ROUND
                    DwmSetWindowAttribute(hwnd, 33, ref pref, sizeof(int));
                }
                catch { }
            };

            window.Closing += delegate(object sender, CancelEventArgs e)
            {
                if (vm.HasActiveWork)
                {
                    e.Cancel = true;
                    vm.ShowRunningWarning();
                }
            };

            window.PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (!vm.IsDialogOpen) return;
                if (e.Key == Key.Escape)
                {
                    vm.CancelDialog();
                    e.Handled = true;
                }
                else if (e.Key == Key.Enter)
                {
                    vm.ConfirmDialog();
                    e.Handled = true;
                }
            };

            // Auto-scroll the activity log as new entries arrive.
            vm.Logs.CollectionChanged += delegate(object sender, NotifyCollectionChangedEventArgs e)
            {
                if (vm.Logs.Count == 0) return;
                window.Dispatcher.BeginInvoke(new Action(delegate
                {
                    UserControl page = vm.CurrentPage;
                    if (page == null) return;
                    ListBox list = page.FindName("LogList") as ListBox;
                    if (list != null && list.Items.Count > 0)
                    {
                        list.ScrollIntoView(list.Items[list.Items.Count - 1]);
                    }
                }), DispatcherPriority.Background);
            };

            return window;
        }
    }
}
