// Copyright Bastian Eicher et al.
// Licensed under the GNU Lesser Public License

using NanoByte.Common.Native;
using ZeroInstall.Commands.Basic;
using ZeroInstall.Services;
using ZeroInstall.Store.Feeds;
using ZeroInstall.Store.Implementations;
using ZeroInstall.Store.ViewModel;

namespace ZeroInstall.Commands.WinForms;

/// <summary>
/// Displays the content of caches (<see cref="IFeedCache"/> and <see cref="IImplementationStore"/>) in a combined tree view.
/// </summary>
public sealed partial class StoreManageForm : Form
{
    // Don't use WinForms designer for this, since it doesn't understand generics
    private readonly FilteredTreeView<CacheNodeWithContextMenu> _treeView = new() {CheckBoxes = true, Dock = DockStyle.Fill};

    internal ServiceProvider Services { get; }

    /// <summary>
    /// Creates a new store management window.
    /// </summary>
    /// <param name="nodes">The initial nodes to show.</param>
    /// <exception cref="IOException">There was a problem accessing a configuration file or one of the stores.</exception>
    /// <exception cref="UnauthorizedAccessException">Access to a configuration file or one of the stores was not permitted.</exception>
    public StoreManageForm(IReadOnlyList<CacheNode> nodes)
    {
        InitializeComponent();
        Font = DefaultFonts.Modern;
        this.PreventPinningIfNotIntegrated();

        if (Locations.IsPortable) Text += @" - " + Resources.PortableMode;

        Shown += delegate { RefreshList(nodes); };

        _treeView.SelectedEntryChanged += OnSelectedEntryChanged;
        _treeView.CheckedEntriesChanged += OnCheckedEntriesChanged;
        splitContainer.Panel1.Controls.Add(_treeView);

        var handler = new DialogTaskHandler(this);
        FormClosed += delegate { handler.Dispose(); };
        Services = new ServiceProvider(handler);
    }

    /// <summary>
    /// Fills the <see cref="_treeView"/> with entries.
    /// </summary>
    internal void RefreshList(IReadOnlyList<CacheNode>? nodes = null)
    {
        labelLoading.Show();

        try
        {
            nodes ??= new CacheNodeBuilder(Services.Handler, Services.FeedCache, Services.ImplementationStore).Build();
            _treeView.Nodes = new NamedCollection<CacheNodeWithContextMenu>(nodes.Select(x => new CacheNodeWithContextMenu(this, x)));
            textTotalSize.Text = nodes.Sum(x => x.Size).FormatBytes(CultureInfo.CurrentCulture);

            OnCheckedEntriesChanged(null, EventArgs.Empty);
        }
        #region Error handling
        catch (OperationCanceledException) {}
        catch (Exception ex) when (ex is ImplementationNotFoundException or IOException or UnauthorizedAccessException)
        {
            Msg.Inform(this, ex.Message, MsgSeverity.Error);
        }
        #endregion

        labelLoading.Hide();
    }

    private void OnSelectedEntryChanged(object? sender, EventArgs e)
    {
        var node = _treeView.SelectedEntry?.InnerNode;
        propertyGrid.SelectedObject = node;
        textCurrentSize.Text = node?.Size.FormatBytes(CultureInfo.CurrentCulture) ?? "-";
    }

    private void OnCheckedEntriesChanged(object? sender, EventArgs e)
    {
        buttonVerify.RemoveShieldIcon();
        buttonRemove.RemoveShieldIcon();

        if (_treeView.CheckedEntries.Count == 0)
        {
            buttonVerify.Enabled = buttonRemove.Enabled = false;
            textCheckedSize.Text = @"-";
        }
        else
        {
            buttonVerify.Enabled = buttonRemove.Enabled = true;
            if (_treeView.CheckedEntries.Any(x => IsInReadOnlyStore(x.InnerNode)))
            {
                buttonVerify.AddShieldIcon();
                buttonRemove.AddShieldIcon();
            }
            textCheckedSize.Text = _treeView.CheckedEntries
                                            .Select(x => x.InnerNode)
                                            .Sum(x => x.Size)
                                            .FormatBytes(CultureInfo.CurrentCulture);
        }
    }

    /// <summary>
    /// Determines whether a node is an implementation located in a read-only implementation store, so removing or verifying it requires elevation.
    /// </summary>
    private bool IsInReadOnlyStore(CacheNode node)
    {
        if (node is not ImplementationNode) return false;

        var stores = Services.ImplementationStore is CompositeImplementationStore composite ? composite.Stores : [Services.ImplementationStore];
        return Path.GetDirectoryName(Path.GetFullPath(node.Path)) is {} storePath
            && stores.Any(x => x.Kind == ImplementationStoreKind.ReadOnly && x.Path != null && Paths.AreEqual(Path.GetFullPath(x.Path), storePath));
    }

    private async void buttonRemove_Click(object? sender, EventArgs e)
    {
        if (!Msg.YesNo(this, string.Format(Resources.DeleteCheckedEntries, _treeView.CheckedEntries.Count), MsgSeverity.Warn)) return;

        await ProcessCheckedEntriesAsync(StoreMan.Remove.Name, x => x.Remove());
        RefreshList();
    }

    private async void buttonVerify_Click(object? sender, EventArgs e)
    {
        if (await ProcessCheckedEntriesAsync(StoreMan.Verify.Name, x => x.Verify()))
            RefreshList(); // Elevated process may have removed damaged implementations
    }

    /// <summary>
    /// Applies an action to all checked entries. Hands implementations in read-only stores to an elevated <c>store</c> sub-command instead, if possible.
    /// </summary>
    /// <param name="subCommand">The name of the <see cref="StoreMan"/> sub-command to run elevated. Must accept one or more digests.</param>
    /// <param name="action">The action to apply directly.</param>
    /// <returns><c>true</c> if an elevated process ran; <c>false</c> otherwise.</returns>
    private async Task<bool> ProcessCheckedEntriesAsync(string subCommand, Action<CacheNodeWithContextMenu> action)
    {
        var nodes = _treeView.CheckedEntries.ToList();
        var elevatedNodes = (!WindowsUtils.IsAdministrator && WindowsUtils.HasUac)
            ? nodes.Where(x => IsInReadOnlyStore(x.InnerNode)).ToList()
            : [];

        // Run actions that don't require elevation first
        try
        {
            foreach (var node in nodes.Except(elevatedNodes))
                action(node);
        }
        catch (OperationCanceledException)
        {
            return false;
        }

        if (elevatedNodes.Count == 0) return false;

        // Disable buttons while elevated actions are running in child process
        buttonVerify.Enabled = buttonRemove.Enabled = buttonRefresh.Enabled = false;

        try
        {
            var exitCode = await CommandUtils.RunAsAdminAsync([
                StoreMan.Name, subCommand,
                ..elevatedNodes.Select(x => ((ImplementationNode)x.InnerNode).Digest)
            ]);
            return exitCode != ExitCode.UserCanceled;
        }
        finally
        {
        	// Reactivate buttons after the elevated process closes
            buttonVerify.Enabled = buttonRemove.Enabled = buttonRefresh.Enabled = true;
        }
    }

    private void buttonRefresh_Click(object sender, EventArgs e)
        => RefreshList();

    private void buttonClose_Click(object sender, EventArgs e)
        => Close();
}
