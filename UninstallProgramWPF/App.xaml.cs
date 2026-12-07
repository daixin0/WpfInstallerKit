using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace UninstallProgramWPF
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        private void Application_Startup(object sender, StartupEventArgs e)
        {
            try { _ = LocalUnInstallTesting.Configuration; }
            catch (Exception exception)
            {
                MessageBox.Show(exception.GetBaseException().Message, "Uninstaller configuration error");
                Shutdown(1);
                return;
            }
            bool createdNew;
            string mutexName = "UninstallProgramWPF-" + LocalUnInstallTesting.RegistryTag;
            Mutex singleInstanceWatcher = new Mutex(false, mutexName, out createdNew);
            if (!createdNew)
            {
                Environment.Exit(-1);
            }

            System.Diagnostics.Process[] p = System.Diagnostics.Process.GetProcessesByName(LocalUnInstallTesting.MainProgram);
            if (p != null && p.Count() > 0)
            {
                MessageBox.Show("Please close " + LocalUnInstallTesting.DisplayName + " before uninstalling.");
                Environment.Exit(0);
            }
        }
    }
}
