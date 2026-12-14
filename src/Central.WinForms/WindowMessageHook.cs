// Copyright Bastian Eicher et al.
// Licensed under the GNU Lesser Public License

using ZeroInstall.Commands.Desktop;
using ZeroInstall.DesktopIntegration;
using NativeForm = System.Windows.Forms.Form;
using NativeWindow = System.Windows.Forms.NativeWindow;
using WindowMessage = System.Windows.Forms.Message;

namespace ZeroInstall.Central.WinForms;

/// <summary>
/// Forwards the window messages other Zero Install processes broadcast to notify GUIs about changes to <see cref="MainForm"/>.
/// </summary>
internal sealed class WindowMessageHook : NativeWindow
{
    private readonly MainForm _form;

    private WindowMessageHook(MainForm form)
    {
        _form = form;
    }

    /// <summary>
    /// Starts forwarding window messages to a <see cref="MainForm"/>.
    /// </summary>
    /// <returns>The <paramref name="form"/>.</returns>
    public static MainForm Attach(MainForm form)
    {
        var hook = new WindowMessageHook(form);
        var nativeForm = (NativeForm)form.ControlObject;
        if (nativeForm.IsHandleCreated) hook.AssignHandle(nativeForm.Handle);
        nativeForm.HandleCreated += delegate { hook.AssignHandle(nativeForm.Handle); };
        nativeForm.HandleDestroyed += delegate { hook.ReleaseHandle(); };
        return form;
    }

    /// <inheritdoc/>
    protected override void WndProc(ref WindowMessage m)
    {
        if (m.Msg == IntegrationManager.ChangedWindowMessageID) _form.OnAppListChanged();
        else if (m.Msg == AddApp.AddedNonCatalogAppWindowMessageID) _form.OnAddedNonCatalogApp();

        base.WndProc(ref m);
    }
}
