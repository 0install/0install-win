// Copyright Bastian Eicher et al.
// Licensed under the GNU Lesser Public License

using System.Diagnostics;

namespace ZeroInstall.Commands.WinForms;

/// <summary>
/// Helpers for running 0install-win commands.
/// </summary>
public static class CommandUtils
{
    /// <summary>
    /// Starts a 0install-win command and does not wait for it to complete.
    /// </summary>
    /// <param name="args">Command name with arguments to execute.</param>
    public static void Start(params string?[] args)
    {
        try
        {
            GetStartInfo(args).Start();
        }
        #region Error handling
        catch (OperationCanceledException)
        {}
        catch (Exception ex) when (ex is IOException or NotAdminException)
        {
            Msg.Inform(null, ex.Message, MsgSeverity.Error);
        }
        #endregion
    }

    /// <summary>
    /// Runs a 0install-win command elevated as administrator and waits for it to complete.
    /// </summary>
    /// <param name="args">Command name with arguments to execute.</param>
    /// <returns>The command's exit code.</returns>
    public static async Task<ExitCode> RunAsAdminAsync(params string?[] args)
    {
        try
        {
            return (ExitCode)await GetStartInfo(args).AsAdmin().RunAsync();
        }
        #region Error handling
        catch (OperationCanceledException)
        {
            return ExitCode.UserCanceled;
        }
        catch (Exception ex) when (ex is PlatformNotSupportedException or IOException or NotAdminException or NotAdminException)
        {
            Msg.Inform(null, ex.Message, MsgSeverity.Error);
            return (ExitCode)(-1);
        }
        #endregion
    }

    private static ProcessStartInfo GetStartInfo(string?[] args)
        => ProcessUtils.Assembly("0install-win", args.WhereNotNull().ToArray());
}
