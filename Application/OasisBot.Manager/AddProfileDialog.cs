using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace RSBot.Manager;

internal sealed class AddProfileDialog : DialogBase
{
    private readonly ComboBox _profile = new();

    public AddProfileDialog(string groupName, string[] existingProfiles)
        : base($"Thêm profile vào nhóm {groupName}", 140)
    {
        AddLabel("Nhập tên mới hoặc chọn profile đã có:", 12);

        _profile.Location = new Point(12, 40);
        _profile.Width = 396;
        _profile.Items.AddRange(existingProfiles.Cast<object>().ToArray());

        AddLabel("Profile sẽ dùng sro_client của nhóm này.", 70);
        Controls.Add(_profile);
        ActiveControl = _profile;
    }

    public string ProfileName => _profile.Text.Trim();
}
