using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using RSBot.Core;

namespace RSBot.Manager;

internal sealed class GroupDialog : DialogBase
{
    private readonly TextBox _name = new();
    private readonly TextBox _clientPath = new();
    private readonly ComboBox _clientType = new() { DropDownStyle = ComboBoxStyle.DropDownList };

    /// <param name="group">The group to edit, or <c>null</c> for a new one.</param>
    public GroupDialog(ServerGroup group)
        : base(group == null ? "Tạo nhóm" : "Sửa nhóm", 230)
    {
        AddLabel("Tên server:", 12);
        _name.Location = new Point(12, 34);
        _name.Width = 396;
        _name.Text = group?.Name;

        AddLabel("Đường dẫn sro_client.exe:", 68);
        _clientPath.Location = new Point(12, 90);
        _clientPath.Width = 306;
        _clientPath.Text = group?.ClientPath;

        var browse = CreateButton("Chọn...", new Point(324, 88));
        browse.Click += Browse_Click;

        AddLabel("Loại client:", 124);
        _clientType.Location = new Point(12, 146);
        _clientType.Width = 200;
        _clientType.Items.AddRange(Enum.GetNames<GameClientType>());
        _clientType.SelectedItem = group?.ClientType ?? nameof(GameClientType.Vietnam);

        Controls.AddRange([_name, _clientPath, browse, _clientType]);
        ActiveControl = _name;
    }

    public ServerGroup Group =>
        new()
        {
            Name = _name.Text.Trim(),
            ClientPath = _clientPath.Text.Trim().Trim('"'),
            ClientType = (string)_clientType.SelectedItem,
        };

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);

        if (DialogResult != DialogResult.OK)
            return;

        var error = FindError(Group);
        if (error == null)
            return;

        MessageBox.Show(this, error, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        e.Cancel = true;
    }

    private static string FindError(ServerGroup group)
    {
        if (group.Name.Length == 0)
            return "Hãy nhập tên server.";

        if (!Path.IsPathFullyQualified(group.ClientPath) || !File.Exists(group.ClientPath))
            return "Không tìm thấy sro_client.exe.";

        // The bot reads the game data next to the client.
        if (!File.Exists(Path.Combine(Path.GetDirectoryName(group.ClientPath)!, "media.pk2")))
            return "Thư mục của client không có media.pk2.";

        return group.ClientType == null ? "Hãy chọn loại client." : null;
    }

    private void Browse_Click(object sender, EventArgs e)
    {
        using var dialog = new OpenFileDialog { Filter = "Executable (*.exe)|*.exe", FileName = "sro_client.exe" };
        if (dialog.ShowDialog(this) == DialogResult.OK)
            _clientPath.Text = dialog.FileName;
    }
}
