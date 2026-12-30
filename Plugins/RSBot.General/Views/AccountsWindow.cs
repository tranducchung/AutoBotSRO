using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Forms;
using RSBot.Core.Components;
using RSBot.General.Components;
using RSBot.General.Models;
using SDUI.Controls;

namespace RSBot.General.Views;

public partial class AccountsWindow : UIWindowBase
{
    /// <summary>
    ///     Import button, added in code so the generated designer file stays untouched.
    /// </summary>
    private readonly SDUI.Controls.Button btnImport;

    /// <summary>
    ///     Initializes a new instance of the <see cref="AccountsWindow" /> class.
    /// </summary>
    public AccountsWindow()
    {
        InitializeComponent();
        comboBoxChannel.SelectedIndex = 0;
        Text = "Accounts";

        btnImport = new SDUI.Controls.Button
        {
            Anchor = AnchorStyles.Bottom | AnchorStyles.Left,
            Color = System.Drawing.Color.Transparent,
            Location = new Point(92, 12),
            Name = "btnImport",
            Radius = 6,
            ShadowDepth = 4F,
            Size = new Size(96, 21),
            TabIndex = 8,
            Text = "Import JSON",
            UseVisualStyleBackColor = true,
        };
        btnImport.Click += btnImport_Click;
        panel1.Controls.Add(btnImport);
    }

    /// <summary>
    ///     Clear the textboxes
    /// </summary>
    private void ClearTextboxes()
    {
        txtPassword.Text = string.Empty;
        textBoxSecondaryPassword.Text = string.Empty;
        txtUsername.Text = string.Empty;
        txtServername.Text = string.Empty;
        btnSave.Enabled = false;
        btnAdd.Visible = true;
    }

    /// <summary>
    ///     Handles the load event of the form control.
    /// </summary>
    /// <param name="sender">The source of the event.</param>
    /// <param name="e">The <see cref="EventArgs" /> instance containing the event data.</param>
    private void Accounts_Load(object sender, EventArgs e)
    {
        ClearTextboxes();
        listAccounts.BeginUpdate();

        listAccounts.Items.Clear();
        foreach (var account in Accounts.SavedAccounts)
            listAccounts.Items.Add(account);

        listAccounts.EndUpdate();
    }

    /// <summary>
    ///     Handles the Click event of the btnSave control.
    /// </summary>
    /// <param name="sender">The source of the event.</param>
    /// <param name="e">The <see cref="EventArgs" /> instance containing the event data.</param>
    private void btnSave_Click(object sender, EventArgs e)
    {
        if (listAccounts.SelectedIndex == -1)
            return;

        var selectedAccount = listAccounts.SelectedItem as Account;
        if (selectedAccount == null)
            return;

        selectedAccount.Username = txtUsername.Text.ToLowerInvariant();
        selectedAccount.Password = txtPassword.Text;
        selectedAccount.SecondaryPassword = textBoxSecondaryPassword.Text;
        selectedAccount.Servername = txtServername.Text;
        selectedAccount.Channel = (byte)(comboBoxChannel.SelectedIndex + 1);

        /*
         * The listAccounts. Invalidate, Update, Refresh methods not updating the item text
         * with class override tostring method after update the account class.
         * For that i called the method again. No have more idea.
         */

        listAccounts.SelectedIndex = -1;
        Accounts_Load(sender, e);
    }

    /// <summary>
    ///     Handles the SelectedIndexChanged event of the listAccounts control.
    /// </summary>
    /// <param name="sender">The source of the event.</param>
    /// <param name="e">The <see cref="EventArgs" /> instance containing the event data.</param>
    private void listAccounts_SelectedIndexChanged(object sender, EventArgs e)
    {
        if (listAccounts.SelectedIndex == -1)
        {
            ClearTextboxes();
        }
        else
        {
            var selectedAccount = listAccounts.SelectedItem as Account;
            if (selectedAccount == null)
                return;

            txtUsername.Text = selectedAccount.Username;
            txtPassword.Text = selectedAccount.Password;
            textBoxSecondaryPassword.Text = selectedAccount.SecondaryPassword;
            txtServername.Text = selectedAccount.Servername;
            comboBoxChannel.SelectedIndex = selectedAccount.Channel - 1;
            btnSave.Enabled = true;
            btnAdd.Visible = false;
        }
    }

    /// <summary>
    ///     Handles the Click event of the btnOK control.
    /// </summary>
    /// <param name="sender">The source of the event.</param>
    /// <param name="e">The <see cref="EventArgs" /> instance containing the event data.</param>
    private void btnOK_Click(object sender, EventArgs e)
    {
        Accounts.Save();
    }

    /// <summary>
    ///     Handles the Click event of the btnImport control.
    ///     Imports accounts from a JSON array of objects with username, password and servername.
    ///     Existing accounts with the same username are overwritten. Changes are saved when OK is clicked.
    /// </summary>
    /// <param name="sender">The source of the event.</param>
    /// <param name="e">The <see cref="EventArgs" /> instance containing the event data.</param>
    private void btnImport_Click(object sender, EventArgs e)
    {
        using var dialog = new OpenFileDialog
        {
            Filter = "JSON files (*.json)|*.json|All files (*.*)|*.*",
            Title = "Import accounts",
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;

        List<ImportedAccount> imported;
        try
        {
            var json = File.ReadAllText(dialog.FileName);
            imported = JsonSerializer.Deserialize<List<ImportedAccount>>(json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new List<ImportedAccount>();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Cannot read the file: {ex.Message}", "Import accounts", MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return;
        }

        var added = 0;
        var updated = 0;
        var skipped = 0;
        foreach (var entry in imported)
        {
            if (string.IsNullOrWhiteSpace(entry.Username) || string.IsNullOrWhiteSpace(entry.Password))
            {
                skipped++;
                continue;
            }

            var username = entry.Username.Trim().ToLowerInvariant();
            var servername = entry.Servername ?? string.Empty;

            var existing = Accounts.SavedAccounts.FirstOrDefault(p => p.Username == username);
            if (existing != null)
            {
                existing.Password = entry.Password;
                existing.Servername = servername;
                updated++;
                continue;
            }

            Accounts.SavedAccounts.Add(new Account
            {
                Username = username,
                Password = entry.Password,
                SecondaryPassword = string.Empty,
                Servername = servername,
                SelectedCharacter = string.Empty,
                Channel = 1,
                Characters = new List<string>(4),
            });
            added++;
        }

        Accounts_Load(sender, e);

        MessageBox.Show($"Added: {added}\nUpdated: {updated}\nSkipped (missing username/password): {skipped}",
            "Import accounts", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    /// <summary>
    ///     Handles the Click event of the linkLabelPwShowHide control.
    /// </summary>
    /// <param name="sender">The source of the event.</param>
    /// <param name="e">The <see cref="EventArgs" /> instance containing the event data.</param>
    private void linkLabelPwShowHide_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
    {
        if (txtPassword.UseSystemPasswordChar)
        {
            txtPassword.UseSystemPasswordChar = false;
            linkLabelPwShowHide.Text = LanguageManager.GetLang("Hide");
        }
        else
        {
            txtPassword.UseSystemPasswordChar = true;
            linkLabelPwShowHide.Text = LanguageManager.GetLang("Show");
        }
    }

    /// <summary>
    ///     Handles the Click event of the linkLabelSecondaryPassword control.
    /// </summary>
    /// <param name="sender">The source of the event.</param>
    /// <param name="e">The <see cref="EventArgs" /> instance containing the event data.</param>
    private void linkLabelSecondaryPassword_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
    {
        if (textBoxSecondaryPassword.UseSystemPasswordChar)
        {
            textBoxSecondaryPassword.UseSystemPasswordChar = false;
            linkLabelSecondaryPassword.Text = LanguageManager.GetLang("Hide");
        }
        else
        {
            textBoxSecondaryPassword.UseSystemPasswordChar = true;
            linkLabelSecondaryPassword.Text = LanguageManager.GetLang("Show");
        }
    }

    /// <summary>
    ///     Handles the Click event of the btnAdd control.
    /// </summary>
    /// <param name="sender">The source of the event.</param>
    /// <param name="e">The <see cref="EventArgs" /> instance containing the event data.</param>
    private void btnAdd_Click(object sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(txtUsername.Text))
            return;

        if (string.IsNullOrWhiteSpace(txtPassword.Text))
            return;

        if (Accounts.SavedAccounts.Any(p => p.Username == txtUsername.Text))
        {
            var title = LanguageManager.GetLang("MsgBoxAlreadyRegisteredTitle");
            var content = LanguageManager.GetLang("MsgBoxAlreadyRegisteredContent");

            MessageBox.Show(content, title, MessageBoxButtons.OK, MessageBoxIcon.Stop);
            return;
        }

        var account = new Account
        {
            Username = txtUsername.Text.ToLowerInvariant(),
            Password = txtPassword.Text,
            SecondaryPassword = textBoxSecondaryPassword.Text,
            Servername = txtServername.Text,
            SelectedCharacter = string.Empty,
            Channel = (byte)(comboBoxChannel.SelectedIndex + 1),
            Characters = new List<string>(4),
        };

        Accounts.SavedAccounts.Add(account);

        listAccounts.SelectedIndex = listAccounts.Items.Add(account);
    }

    /// <summary>
    ///     Handles the Click event of the buttonRemove control.
    /// </summary>
    /// <param name="sender">The source of the event.</param>
    /// <param name="e">The <see cref="EventArgs" /> instance containing the event data.</param>
    private void buttonRemove_Click(object sender, EventArgs e)
    {
        if (listAccounts.SelectedIndex == -1)
            return;

        var selectedAccount = listAccounts.SelectedItem as Account;
        if (selectedAccount == null)
            return;

        var isSuccess = Accounts.SavedAccounts.Remove(selectedAccount);
        if (isSuccess)
            listAccounts.Items.Remove(selectedAccount);
    }

    /// <summary>
    ///     An account entry read from the imported JSON file.
    /// </summary>
    internal sealed class ImportedAccount
    {
        public string Username { get; set; }

        public string Password { get; set; }

        public string Servername { get; set; }
    }
}
