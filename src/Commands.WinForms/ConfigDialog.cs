// Copyright Bastian Eicher et al.
// Licensed under the GNU Lesser Public License

using System.Diagnostics;
using NanoByte.Common.Native;
using NanoByte.Common.Values;
using ZeroInstall.Model.Trust;
using ZeroInstall.Services;
using ZeroInstall.Services.Feeds;
using ZeroInstall.Store.Configuration;
using ZeroInstall.Store.Implementations;
using ZeroInstall.Store.Trust;
using ZeroInstall.Store.ViewModel;

namespace ZeroInstall.Commands.WinForms;

public sealed partial class ConfigDialog : OKCancelDialog
{
    #region Global
    // Don't use WinForms designer for this, since it doesn't understand generics
    // ReSharper disable once InconsistentNaming
    private readonly FilteredTreeView<TrustNode> treeViewTrustedKeys = new() {CheckBoxes = true, Dock = DockStyle.Fill};

    public ConfigDialog(Config config)
    {
        InitializeComponent();
        Font = DefaultFonts.Modern;
        this.PreventPinningIfNotIntegrated();

        if (Locations.IsPortable) Text += @" - " + Resources.PortableMode;

        _config = config;
        ConfigToControls();

        var allImplDirs = ImplementationStores.GetDirectories().ToList();
        listBoxImplDirs.Items.AddRange(allImplDirs.ToArray<object>());
        _lockedImplDirs = allImplDirs.Except(ImplementationStores.GetUserDirectories()).ToList();

        LoadCatalogSources();

        LoadTrust();
        panelTrustedKeys.Controls.Add(treeViewTrustedKeys);
        treeViewTrustedKeys.CheckedEntriesChanged += treeViewTrustedKeys_CheckedEntriesChanged;

        if (WindowsUtils.IsWindows) LoadLanguages();
        else tabPageLanguage.Hide();

        switch (config.InitialTab)
        {
            case ConfigTab.Updates:
                tabOptions.SelectTab(tabPageUpdates);
                break;
            case ConfigTab.Storage:
                tabOptions.SelectTab(tabPageStorage);
                break;
            case ConfigTab.Catalog:
                tabOptions.SelectTab(tabPageCatalog);
                break;
            case ConfigTab.Trust:
                tabOptions.SelectTab(tabPageTrust);
                break;
            case ConfigTab.Sync:
                tabOptions.SelectTab(tabPageSync);
                break;
            case ConfigTab.Language:
                tabOptions.SelectTab(tabPageLanguage);
                break;
            case ConfigTab.Advanced:
                tabOptions.SelectTab(tabPageAdvanced);
                break;
        }
    }

    private void buttonOK_Click(object sender, EventArgs e)
    {
        try
        {
            _config.SyncServer = ParseSyncServer();
        }
        #region Error handling
        catch (UriFormatException ex)
        {
            tabOptions.SelectTab(tabPageSync);
            textBoxSyncServer.Focus();
            Msg.Inform(this, ex.Message, MsgSeverity.Warn);
            DialogResult = DialogResult.None; // Prevent "OK" button from closing dialog
            return;
        }
        #endregion

        try
        {
            SaveImplementationDirs();
            SaveCatalogSources();
            SaveTrust();
            SaveLanguage();
        }
        #region Error handling
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error("Error saving options", ex);
            Msg.Inform(this, ex.Message, MsgSeverity.Error);
            DialogResult = DialogResult.None; // Prevent "OK" button from closing dialog
        }
        #endregion
    }
    #endregion

    #region General
    private readonly Config _config;

    private void ConfigToControls()
    {
        (_config.NetworkUse switch
        {
            NetworkLevel.Full => radioNetworkUseFull,
            NetworkLevel.Minimal => radioNetworkUseMinimal,
            NetworkLevel.Offline => radioNetworkUseOffline,
            _ => radioNetworkUseFull
        }).Checked = true;
        radioNetworkUseFull.Enabled = radioNetworkUseMinimal.Enabled = radioNetworkUseOffline.Enabled = !Config.IsOptionLocked("network_use");
        timespanFreshness.Value = _config.Freshness;
        timespanFreshness.Enabled = !Config.IsOptionLocked("freshness");
        checkBoxHelpWithTesting.Checked = _config.HelpWithTesting;
        checkBoxHelpWithTesting.Enabled = !Config.IsOptionLocked("help_with_testing");
        checkBoxAutoApproveKeys.Checked = _config.AutoApproveKeys;
        checkBoxAutoApproveKeys.Enabled = !Config.IsOptionLocked("auto_approve_keys");

        textBoxSyncServer.Uri = _config.SyncServer;
        textBoxSyncServer.Enabled = !Config.IsOptionLocked("sync_server");
        textBoxSyncUsername.Text = _config.SyncServerUsername;
        textBoxSyncUsername.Enabled = !Config.IsOptionLocked("sync_server_user");
        textBoxSyncPassword.Text = _config.SyncServerPassword;
        textBoxSyncPassword.Enabled = !Config.IsOptionLocked("sync_server_pw");
        textBoxSyncCryptoKey.Text = _config.SyncCryptoKey;
        textBoxSyncCryptoKey.Enabled = !Config.IsOptionLocked("sync_crypto_key");

        propertyGridAdvanced.SelectedObject = _config;
    }

    private void radioNetworkUse_CheckedChanged(object sender, EventArgs e)
    {
        if (radioNetworkUseFull.Checked) _config.NetworkUse = NetworkLevel.Full;
        else if (radioNetworkUseMinimal.Checked) _config.NetworkUse = NetworkLevel.Minimal;
        else if (radioNetworkUseOffline.Checked) _config.NetworkUse = NetworkLevel.Offline;
        propertyGridAdvanced.Refresh();
    }

    private void timespanFreshness_Validated(object sender, EventArgs e)
    {
        _config.Freshness = timespanFreshness.Value;
        propertyGridAdvanced.Refresh();
    }

    private void checkBoxHelpWithTesting_CheckedChanged(object sender, EventArgs e)
    {
        _config.HelpWithTesting = checkBoxHelpWithTesting.Checked;
        propertyGridAdvanced.Refresh();
    }
    #endregion

    #region Storage
    private readonly List<string> _lockedImplDirs;

    private void SaveImplementationDirs()
    {
        var allImplDirs = listBoxImplDirs.Items.Cast<string>();
        var userImplDirs = allImplDirs.Except(_lockedImplDirs);
        ImplementationStores.SetUserDirectories(userImplDirs);
    }

    private void listBoxImplDirs_SelectedIndexChanged(object sender, EventArgs e)
    {
        buttonGoToImplDir.Enabled = (listBoxImplDirs.SelectedItems.Count == 1);

        buttonRemoveImplDir.Enabled =
            (listBoxImplDirs.SelectedItems.Count >= 1) &&
            !listBoxImplDirs.SelectedItems.Cast<string>().ToList().ContainsAny(_lockedImplDirs);
    }

    private void buttonGoToImplDir_Click(object sender, EventArgs e)
    {
        try
        {
            Process.Start((string)listBoxImplDirs.SelectedItem);
        }
        #region Error handling
        catch (Exception ex)
        {
            Msg.Inform(this, ex.Message, MsgSeverity.Error);
        }
        #endregion
    }

    private void buttonAddImplDir_Click(object sender, EventArgs e)
    {
        if (implDirBrowserDialog.ShowDialog(this) != DialogResult.OK) return;

        listBoxImplDirs.Items.Insert(Math.Min(1, listBoxImplDirs.Items.Count), implDirBrowserDialog.SelectedPath);
    }

    private void buttonRemoveImplDir_Click(object sender, EventArgs e)
    {
        var toRemove = listBoxImplDirs.SelectedItems.Cast<string>().ToList();

        if (Msg.YesNo(this, string.Format(Resources.RemoveSelectedEntries, toRemove.Count), MsgSeverity.Warn))
        {
            foreach (string store in toRemove)
                listBoxImplDirs.Items.Remove(store);
        }
    }
    #endregion

    #region Catalog
    private void LoadCatalogSources()
    {
        listBoxCatalogSources.Items.Clear();
        listBoxCatalogSources.Items.AddRange(CatalogManager.GetSources(preferMachineWide: false).ToArray<object>());
    }

    private void SaveCatalogSources() => CatalogManager.SetSources(
        listBoxCatalogSources.Items.OfType<FeedUri>());

    private void listBoxCatalogSources_SelectedIndexChanged(object sender, EventArgs e)
    {
        buttonGoToCatalogSource.Enabled = (listBoxCatalogSources.SelectedItems.Count == 1);
        buttonRemoveCatalogSource.Enabled = (listBoxCatalogSources.SelectedItems.Count >= 1);
    }

    private void buttonResetCatalogSources_Click(object sender, EventArgs e)
    {
        if (Msg.YesNo(this, Resources.ResetList, MsgSeverity.Warn))
        {
            listBoxCatalogSources.Items.Clear();
            listBoxCatalogSources.Items.Add(CatalogManager.DefaultSource);
        }
    }

    private void buttonGoToCatalogSource_Click(object sender, EventArgs e)
    {
        if (listBoxCatalogSources.SelectedItem != null)
        {
            try
            {
                Process.Start(listBoxCatalogSources.SelectedItem.ToString());
            }
            #region Error handling
            catch (Exception ex)
            {
                Msg.Inform(this, ex.Message, MsgSeverity.Error);
            }
            #endregion
        }
    }

    private void buttonAddCatalogSource_Click(object sender, EventArgs e)
    {
        string input = InputBox.Show(this, groupCatalogSources.Text.Replace("&", ""),Resources.EnterCatalogUrl);
        if (!string.IsNullOrEmpty(input)) AddCatalogSource(input);
    }

    private void AddCatalogSource(string input)
    {
        try
        {
            var uri = new FeedUri(input);
            if (listBoxCatalogSources.Items.Contains(uri)) return;

            var previouslyTrusted = TrustDB.LoadSafe().ToNodes();
            using (var handler = new DialogTaskHandler(this))
            {
                var services = new ServiceProvider(handler);
                services.CatalogManager.DownloadCatalog(uri);
            }
            listBoxCatalogSources.Items.Add(uri);

            AddNewlyTrusted(previouslyTrusted);
        }
        #region Error handling
        catch (OperationCanceledException)
        {}
        catch (Exception ex) when (ex is ArgumentException or UriFormatException or WebException or SignatureException or IOException or NotSupportedException or InvalidDataException)
        {
            Msg.Inform(this, ex.Message, MsgSeverity.Error);
        }
        #endregion
    }

    private void buttonRemoveCatalogSource_Click(object sender, EventArgs e)
    {
        if (Msg.YesNo(this, string.Format(Resources.RemoveSelectedEntries, listBoxCatalogSources.SelectedItems.Count), MsgSeverity.Warn))
        {
            foreach (var item in listBoxCatalogSources.SelectedItems.Cast<object>().ToList())
                listBoxCatalogSources.Items.Remove(item);
        }
    }
    #endregion

    #region Trust
    private void LoadTrust()
        => treeViewTrustedKeys.Nodes = TrustDB.LoadSafe().ToNodes();

    /// <summary>
    /// Shows keys that were added to the <see cref="TrustDB"/> on disk as a side-effect of another operation, while preserving any unsaved removals.
    /// </summary>
    /// <param name="previouslyTrusted">The keys that were in the <see cref="TrustDB"/> on disk before the operation.</param>
    private void AddNewlyTrusted(NamedCollection<TrustNode> previouslyTrusted)
    {
        var nodes = treeViewTrustedKeys.Nodes!;
        foreach (var node in TrustDB.LoadSafe().ToNodes())
        {
            if (!previouslyTrusted.Contains(node.Name) && !nodes.Contains(node.Name))
                nodes.Add(node);
        }
    }

    private void SaveTrust()
        => treeViewTrustedKeys.Nodes!.ToTrustDB().Save();

    private void treeViewTrustedKeys_CheckedEntriesChanged(object sender, EventArgs e)
        => buttonRemoveTrustedKey.Enabled = (treeViewTrustedKeys.CheckedEntries.Count != 0);

    private void buttonRemoveTrustedKey_Click(object sender, EventArgs e)
    {
        var checkedNodes = treeViewTrustedKeys.CheckedEntries.ToList();

        if (Msg.YesNo(this, string.Format(Resources.RemoveCheckedKeys, checkedNodes.Count), MsgSeverity.Warn))
        {
            foreach (var node in checkedNodes)
                treeViewTrustedKeys.Nodes!.Remove(node);
        }
    }

    private void checkBoxAutoApproveKeys_CheckedChanged(object sender, EventArgs e)
    {
        _config.AutoApproveKeys = checkBoxAutoApproveKeys.Checked;
        propertyGridAdvanced.Refresh();
    }
    #endregion

    #region Sync
    private void linkSyncAccount_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
    {
        string syncServer = textBoxSyncServer.Text;
        if (!syncServer.EndsWith("/")) syncServer += "/"; // Ensure the server URI references a directory
        try
        {
            Process.Start(syncServer + "account");
        }
        #region Error handling
        catch (Exception ex)
        {
            Msg.Inform(this, ex.Message, MsgSeverity.Error);
        }
        #endregion
    }

    private void buttonSyncCryptoKey_Click(object sender, EventArgs e)
        => Msg.Inform(this, Resources.SyncCryptoKeyDescription, MsgSeverity.Info);

    private void textBoxSyncServer_TextChanged(object sender, EventArgs e)
    {
        try
        {
            _config.SyncServer = ParseSyncServer();
        }
        #region Error handling
        catch (UriFormatException)
        {
            textBoxSyncServer.ForeColor = Color.Red;
            return;
        }
        #endregion

        propertyGridAdvanced.Refresh();
    }

    /// <summary>
    /// Parses the sync server entered by the user, using the default server if the text box is empty.
    /// </summary>
    /// <exception cref="UriFormatException">The user entered something other than an HTTP(S) URL or an absolute local path.</exception>
    private FeedUri ParseSyncServer()
        => new(string.IsNullOrEmpty(textBoxSyncServer.Text) ? Config.DefaultSyncServer : textBoxSyncServer.Text);

    private void textBoxSyncUsername_TextChanged(object sender, EventArgs e)
    {
        _config.SyncServerUsername = textBoxSyncUsername.Text;
        propertyGridAdvanced.Refresh();
    }

    private void textBoxSyncPassword_TextChanged(object sender, EventArgs e)
    {
        _config.SyncServerPassword = textBoxSyncPassword.Text;
        propertyGridAdvanced.Refresh();
    }

    private void textBoxSyncCryptoKey_TextChanged(object sender, EventArgs e)
    {
        _config.SyncCryptoKey = textBoxSyncCryptoKey.Text;
        propertyGridAdvanced.Refresh();
    }
    #endregion

    #region Advanced
    private void buttonAdvancedShow_Click(object sender, EventArgs e)
    {
        labelAdvancedWarning.Hide();
        buttonAdvancedShow.Hide();
        propertyGridAdvanced.Show();
    }

    private void propertyGridAdvanced_PropertyValueChanged(object s, PropertyValueChangedEventArgs e) => ConfigToControls();
    #endregion

    #region Language
    private sealed record LanguageWrapper(CultureInfo Culture)
    {
        public override string ToString() => Culture.DisplayName;
    }

    private void LoadLanguages()
    {
        comboBoxLanguage.Items.Add(Resources.UseSystemLanguage);
        comboBoxLanguage.Items.AddRange(Languages.AllKnown.Select(x => new LanguageWrapper(x)).ToArray<object>());
        if (ProgramUtils.UILanguage == null) comboBoxLanguage.SelectedIndex = 0;
        else comboBoxLanguage.SelectedItem = new LanguageWrapper(ProgramUtils.UILanguage);
    }

    private void SaveLanguage()
    {
        var lang = comboBoxLanguage.SelectedItem as LanguageWrapper;
        ProgramUtils.UILanguage = lang?.Culture;
    }
    #endregion
}
