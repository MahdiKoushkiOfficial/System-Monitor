// =====================================================================
//  SYSTEM MONITOR
//  Target: WPF, .NET Framework 4.5, C# 5 (Visual Studio Express 2012)
//  No XAML, no external libraries. Needs a reference to System.Management.
//
//  Program.cs - application entry point
// =====================================================================
using System;
using System.Windows;
using System.Windows.Threading;

namespace SystemMonitor
{
    internal static class Program
    {
        private static bool errorShown;

        [STAThread]
        public static void Main()
        {
            try
            {
                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnMainWindowClose;
                app.DispatcherUnhandledException += delegate(object sender, DispatcherUnhandledExceptionEventArgs e)
                {
                    if (!errorShown)
                    {
                        errorShown = true;
                        MessageBox.Show(e.Exception.ToString(), "System Monitor - error");
                    }
                    e.Handled = true;
                };
                app.Run(new MainWindow());
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.ToString(), "System Monitor - startup error");
            }
        }
    }
}
