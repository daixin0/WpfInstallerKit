using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace InstallProgramWPF.Models
{
    public class RegeditInfoModel
    {
        /// <summary>
        /// Application icon (startup executable icon)
        /// </summary>
        public string AppIco { get; set; }
        /// <summary>
        /// Application display name in Control Panel
        /// </summary>
        public string ControlPanelDisplayName { get; set; }
        /// <summary>
        /// Version number
        /// </summary>
        public string Version { get; set; }
        /// <summary>
        /// Publisher
        /// </summary>
        public string Publisher { get; set; }
        /// <summary>
        /// Default installation path
        /// </summary>
        public string DefaultInstallPath { get; set; }
        /// <summary>
        /// Start menu folder name
        /// </summary>
        public string StartMenuGroupName { get; set; }
        /// <summary>
        /// Uninstaller EXE filename without a path
        /// </summary>
        public string UninstallExe { get; set; }
        /// <summary>
        /// Uninstall shortcut name
        /// </summary>
        public string UninstallShortcutName { get; set; }
        /// <summary>
        /// Startup EXE filename without a path
        /// </summary>
        public string StartExe { get; set; }
        /// <summary>
        /// Application shortcut name
        /// </summary>
        public string DisplayName { get; set; }
        /// <summary>
        /// Unique installation identifier
        /// </summary>
        public string InstallGuid { get; set; }
        /// <summary>
        /// Registry subkey containing information such as the user name and token
        /// </summary>
        public string RegistryKey { get; set; }

        /// <summary>
        /// Main application name
        /// </summary>
        public string MainProgram { get; set; }
        /// <summary>
        /// Environment variable for the application directory
        /// </summary>
        public string ProgramEnvironmentVariable { get; set; }
        /// <summary>
        /// Registry tag
        /// </summary>
        public string RegistryTag { get; set; }

    }
}
