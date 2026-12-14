// Copyright Bastian Eicher et al.
// Licensed under the GNU Lesser Public License

using NanoByte.Common.Native;
using ZeroInstall.Commands;
using ZeroInstall.Commands.EtoForms;

namespace ZeroInstall.Central.WinForms;

/// <summary>
/// The main GUI for Zero Install, for discovering and installing new applications, managing and launching installed applications, etc.
/// </summary>
public static class Program
{
    /// <summary>
    /// The main entry point for the application.
    /// </summary>
    [STAThread]
    private static int Main(string[] args)
    {
        ProgramUtils.Init();
        WindowsUtils.SetCurrentProcessAppID(ZeroInstallInstance.IsIntegrated ? "ZeroInstall" : "ZeroInstall.NotIntegrated");

        // Central only offers the GUI; 0install-win runs the commands it starts
        CommandUtils.ExecutableName = "0install-win";

        using var app = new Application(new Eto.WinForms.Platform().ApplyNanoByte());
        ErrorReportForm.SetupMonitoring(new("https://0install.de/error-report/"), app);

        try
        {
            var form = args.Except(["--restart"]).ToArray() switch
            {
                [] => WindowMessageHook.Attach(new MainForm(machineWide: false)),
                ["-m"] or ["--machine"] => WindowMessageHook.Attach(new MainForm(machineWide: true)),
                [var uri] => (Form)new SelectCommandDialog(new(uri)),
                _ => throw new FormatException("Unknown command-line arguments.")
            };
            app.Run(form);
        }
        #region Error handling
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or FormatException)
        {
            Log.Error("Central startup failed", ex);
            Msg.Inform(null, ex.GetMessageWithInner(), MsgSeverity.Error);
            return -1;
        }
        #endregion

        return 0;
    }
}
