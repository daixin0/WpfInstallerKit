using InstallProgramWPF.Helpers;
using InstallProgramWPF.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace InstallProgramWPF.Config
{
    public class SystemConfig
    {
        /// <summary>
        /// Information for the Windows Control Panel entry
        /// </summary>
        public static RegeditInfoModel RegeditInfo { get; set; }

        /// <summary>
        /// Machine identifier used in the registry key name
        /// </summary>
        public static string UniqueIdentification { get; set; }

    }
}
