using Microsoft.Win32;
using System;
using ProgramConfiguration;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Management;
using System.Text;
using System.Threading.Tasks;
using System.Windows;

namespace UpdateProgramWPF
{
    public class LocalUpdateTesting
    {
        public static UpdaterOptions Configuration { get; } =
            ConfigurationJson.Load<UpdaterOptions>(Path.Combine(App.InstallDirectory, "UpdaterConfig.json"));
        private static string _sFingerPrint;

        /// <summary>
        /// Unique machine identifier
        /// </summary>
        public static string sFingerPrint
        {
            get
            {
                if (string.IsNullOrEmpty(_sFingerPrint))
                {
                    _sFingerPrint = Configuration.GetRegistryKeyName(UUID(), GetBIOSSerialNumber());
                }
                return _sFingerPrint;
            }
        }
        /// <summary>
        /// Get the machine UUID
        /// </summary>
        /// <returns></returns>
        public static string UUID()
        {
            string code = null;
            SelectQuery query = new SelectQuery("select * from Win32_ComputerSystemProduct");
            using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(query))
            {
                foreach (var item in searcher.Get())
                {
                    using (item)
                        code = item["UUID"].ToString();
                }
            }
            return code;
        }
        public static string GetBIOSSerialNumber()
        {
            try
            {
                ManagementObjectSearcher searcher = new ManagementObjectSearcher("Select * From Win32_BIOS");
                string sBIOSSerialNumber = "";
                foreach (ManagementObject mo in searcher.Get())
                {
                    sBIOSSerialNumber = mo["SerialNumber"].ToString().Trim();
                }
                return sBIOSSerialNumber;
            }
            catch
            {
                return "";
            }
        }
        public static bool Is64Bit()
        {
            if (Environment.Is64BitOperatingSystem)
            {
                return true;
            }
            else
            {
                return false;
            }
        }
        public static string Version { get; set; }
        public static string UpdateDate { get; set; }
        public static string InstallPath { get; set; }
        public static string InstallGuid { get; set; }
        public static void SelectRegedit()
        {
            try
            {
                RegistryKey key = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
                if (!Is64Bit())
                {
                    key = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32);
                }
                RegistryKey registryKey = key.OpenSubKey("SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Uninstall", true);
                RegistryKey uninstallKey = registryKey.OpenSubKey(sFingerPrint, true);
                if (uninstallKey == null)
                {
                    key.Close();
                    throw new InvalidOperationException("Installation information was not found. Install the application first.");
                }
                Version = uninstallKey.GetValue("DisplayVersion").ToString();
                InstallPath = uninstallKey.GetValue("InstallLocation").ToString();
                if (string.IsNullOrWhiteSpace(InstallPath))
                {
                    throw new InvalidOperationException("The product installation directory is empty.");
                }
                if (!Path.TrimEndingDirectorySeparator(Path.GetFullPath(InstallPath)).Equals(
                        Path.TrimEndingDirectorySeparator(App.InstallDirectory), StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("The updater directory does not match the registered installation directory.");
                InstallGuid = uninstallKey.GetValue("InstallGuid").ToString();
                UpdateDate = uninstallKey.GetValue("InstallDateTime").ToString();
                uninstallKey.Close();
                registryKey.Close();
                key.Close();
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException("Could not read installation information: " + ex.Message, ex);
            }
        }
        public static void RecordVersion(string version)
        {
            using var hive = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,
                Is64Bit() ? RegistryView.Registry64 : RegistryView.Registry32);
            using var entry = hive.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\" + sFingerPrint, true)
                ?? throw new InvalidOperationException("Installation information was not found.");
            entry.SetValue("DisplayVersion", version);
        }
    }
}
