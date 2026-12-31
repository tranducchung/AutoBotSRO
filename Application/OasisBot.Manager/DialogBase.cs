using System.Drawing;
using System.Windows.Forms;
using SDUI;

namespace RSBot.Manager;

internal abstract class DialogBase : Form
{
    protected DialogBase(string title, int height)
    {
        Text = title;
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(420, height);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = ColorScheme.BackColor;
        ForeColor = ColorScheme.ForeColor;

        var confirm = CreateButton("OK", new Point(234, height - 40));
        confirm.DialogResult = DialogResult.OK;
        var cancel = CreateButton("Hủy", new Point(324, height - 40));
        cancel.DialogResult = DialogResult.Cancel;
        AcceptButton = confirm;
        CancelButton = cancel;
        Controls.AddRange([confirm, cancel]);
    }

    protected void AddLabel(string text, int top) =>
        Controls.Add(
            new Label
            {
                Text = text,
                AutoSize = true,
                Location = new Point(12, top),
            }
        );

    protected static Button CreateButton(string text, Point location) =>
        new()
        {
            Text = text,
            Location = location,
            Size = new Size(84, 28),
            FlatStyle = FlatStyle.System,
        };
}
