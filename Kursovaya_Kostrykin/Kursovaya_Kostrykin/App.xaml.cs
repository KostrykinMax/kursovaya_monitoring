using System;
using System.Collections.Generic;
using System.Windows;

namespace Kursovaya_Kostrykin
{
    public partial class App : Application
    {
        public static string CurrentRole { get; set; } = "Оператор";
        public static string CurrentLogin { get; set; } = "";
        public static string CurrentApartmentNumber { get; set; } = "";
        public static bool IsAdmin => CurrentRole == AuthService.AdminRole;
        public static bool IsApartmentScoped =>
            CurrentRole == AuthService.UserRole && !string.IsNullOrEmpty(CurrentApartmentNumber);

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            ShutdownMode = ShutdownMode.OnExplicitShutdown;

            AuthService.EnsureStorage();

            string screenshotDir = null;
            foreach (string arg in e.Args)
            {
                if (arg.StartsWith("--screenshots=", StringComparison.OrdinalIgnoreCase))
                    screenshotDir = arg.Substring("--screenshots=".Length);
            }

            if (!string.IsNullOrEmpty(screenshotDir))
            {
                CurrentRole = AuthService.AdminRole;
                CurrentLogin = "admin";
                CurrentApartmentNumber = "";
                OpenMainWindow(screenshotDir);
                ShutdownMode = ShutdownMode.OnMainWindowClose;
                return;
            }

            if (!ShowLoginDialog())
            {
                Shutdown();
                return;
            }

            OpenMainWindow(null);
            ShutdownMode = ShutdownMode.OnMainWindowClose;
        }

        private static bool ShowLoginDialog()
        {
            var login = new LoginWindow();
            return login.ShowDialog() == true;
        }

        private static void OpenMainWindow(string screenshotDir)
        {
            var window = screenshotDir == null ? new MainWindow() : new MainWindow(screenshotDir);
            Current.MainWindow = window;
            window.Show();
        }

        internal static void RestartSession()
        {
            ClearSession();
            Current.ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown;

            var windows = new List<Window>();
            foreach (Window window in Current.Windows)
                windows.Add(window);
            Current.MainWindow = null;
            foreach (Window window in windows)
                window.Close();

            if (!ShowLoginDialog())
            {
                Current.Shutdown();
                return;
            }

            OpenMainWindow(null);
            Current.ShutdownMode = System.Windows.ShutdownMode.OnMainWindowClose;
        }

        private static void ClearSession()
        {
            CurrentRole = "";
            CurrentLogin = "";
            CurrentApartmentNumber = "";
        }
    }
}
