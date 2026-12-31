using System.Drawing;
using System.Windows.Forms;

namespace RSBot.Manager;

internal sealed class RenameProfileDialog : DialogBase
{
    private readonly TextBox _name = new();

    public RenameProfileDialog(string currentName)
        : base($"Đổi tên profile {currentName}", 120)
    {
        AddLabel("Tên mới:", 12);

        _name.Location = new Point(12, 40);
        _name.Width = 396;
        _name.Text = currentName;

        Controls.Add(_name);
        ActiveControl = _name;
    }

    public string ProfileName => _name.Text.Trim();
}
