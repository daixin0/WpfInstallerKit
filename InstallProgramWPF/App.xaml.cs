using InstallProgramWPF.Config;
using InstallProgramWPF.Helpers;
using InstallProgramWPF.Models;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Resources;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace InstallProgramWPF
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        /// Sets the visibility of a window created by another thread.
        /// </summary>
        /// <param name="hWnd">Window handle.</param>
        /// <param name="cmdShow">Window display mode. See ShowWindow for supported values.</param>
        /// <returns>Nonzero if the window was previously visible, or zero if it was hidden.</returns>
        [DllImport("User32.dll")]
        private static extern bool ShowWindowAsync(IntPtr hWnd, int cmdShow);
        /// <summary>
        ///  Brings the thread that created the window to the foreground, activates the window, and directs keyboard input to it.
        ///  Windows gives the foreground thread a slightly higher priority.
        /// </summary>
        /// <param name="hWnd">Handle of the window to activate and bring to the foreground.</param>
        /// <returns>Nonzero if the window was brought to the foreground.</returns>
        [DllImport("User32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);
        private const int SW_SHOWNOMAL = 1;
        private static void HandleRunningInstance(Process instance)
        {
            ShowWindowAsync(instance.MainWindowHandle, SW_SHOWNOMAL);//Show the window
            SetForegroundWindow(instance.MainWindowHandle);//Bring the window to the foreground
        }
        private static Process RuningInstance()
        {
            Process currentProcess = Process.GetCurrentProcess();
            Process[] Processes = Process.GetProcessesByName(currentProcess.ProcessName);
            foreach (Process process in Processes)
            {
                if (process.Id != currentProcess.Id)
                {
                    if (Assembly.GetExecutingAssembly().Location.Replace("/", "\\") == currentProcess.MainModule.FileName)
                    {
                        return process;
                    }
                }
            }
            return null;
        }
        private void Application_Startup(object sender, StartupEventArgs e)
        {
            Process process = RuningInstance();
            if (process != null)
            {
                MessageBox.Show("The installer is already running.", "Installer");
                Environment.Exit(-1);
            }
            AppDomain.CurrentDomain.UnhandledException -= CurrentDomain_UnhandledException;
            AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;
            TaskScheduler.UnobservedTaskException -= TaskScheduler_UnobservedTaskException;
            TaskScheduler.UnobservedTaskException += TaskScheduler_UnobservedTaskException;
            bool createdNew;
            string mutexName = "InstallProgramWPF";
            Mutex singleInstanceWatcher = new Mutex(false, mutexName, out createdNew);
            if (!createdNew)
            {
                MessageBox.Show("The installer is already running.");
                Environment.Exit(-1);
            }
            Assembly assm = Assembly.GetExecutingAssembly();
            using Stream istr = assm.GetManifestResourceStream("InstallProgramWPF.ProductConfiguration")
                ?? throw new InvalidDataException("The installer is missing its embedded product configuration.");
            using var sr = new System.IO.StreamReader(istr);
            string json = sr.ReadToEnd();
            SystemConfig.RegeditInfo = JsonHelper.Deserialize<RegeditInfoModel>(json);
            
            if (string.IsNullOrWhiteSpace(SystemConfig.RegeditInfo.RegistryTag))
            {
                SystemConfig.UniqueIdentification = "{" + HardwareEnvironmentalTesting.UUID() + "+" + HardwareEnvironmentalTesting.GetBIOSSerialNumber() + "}";
            }
            else
            {
                SystemConfig.UniqueIdentification = "{" + HardwareEnvironmentalTesting.UUID() + "+" + SystemConfig.RegeditInfo.RegistryTag + "-" + HardwareEnvironmentalTesting.GetBIOSSerialNumber() + "}";
            }
            if (!string.IsNullOrWhiteSpace(SystemConfig.RegeditInfo.StartExe))
            {
                System.Diagnostics.Process[] p1 = System.Diagnostics.Process.GetProcessesByName(Path.GetFileNameWithoutExtension(SystemConfig.RegeditInfo.StartExe));
                if (p1 != null && p1.Count() > 0)
                {
                    MessageBox.Show("Please close " + SystemConfig.RegeditInfo.DisplayName + " before continuing.");
                    Environment.Exit(0);
                }
            }
            
            System.Diagnostics.Process[] p2 = System.Diagnostics.Process.GetProcessesByName(SystemConfig.RegeditInfo.MainProgram);
            if (p2 != null && p2.Count() > 0)
            {
                MessageBox.Show("Please close " + SystemConfig.RegeditInfo.MainProgram + " before continuing.");
                Environment.Exit(0);
            }
        }

        private void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            try
            {
                var exception = e.ExceptionObject as Exception;
                if (exception != null)
                {
                    System.Windows.MessageBox.Show(exception.Message + ":" + exception.StackTrace, "CurrentDomain_UnhandledException");
                }
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show(ex.StackTrace, "CurrentDomain_UnhandledException");
            }
        }

        private void Application_DispatcherUnhandledException(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
        {
            MessageBox.Show(e.Exception + ":" + e.Exception.StackTrace, "Application_DispatcherUnhandledException");
        }

        private void TaskScheduler_UnobservedTaskException(object sender, UnobservedTaskExceptionEventArgs e)
        {
            try
            {
                var exception = e.Exception as Exception;
                if (exception != null)
                {
                    System.Windows.MessageBox.Show(exception.StackTrace, exception.Message);
                }
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show(ex.StackTrace, ex.Message);
            }
            finally
            {
                e.SetObserved();
            }

        }
    }
}
