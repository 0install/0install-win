// Copyright Bastian Eicher et al.
// Licensed under the GNU Lesser Public License

using NanoByte.Common.Native;
using NanoByte.Common.Threading;

namespace ZeroInstall.Commands.WinForms;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        ProgramUtils.Init();
        WindowsUtils.SetCurrentProcessAppID(ZeroInstallInstance.IsIntegrated ? "ZeroInstall" : "ZeroInstall.NotIntegrated");

        EtoHost.Run(new Eto.WinForms.Platform().ApplyNanoByte(), app =>
        {
            ErrorReportForm.SetupMonitoring(new("https://0install.de/error-report/"), app);

            using var handler = new WindowsGuiCommandHandler();
            return (int)ProgramUtils.Run("0install-win", args, handler);
        });
    }
}
