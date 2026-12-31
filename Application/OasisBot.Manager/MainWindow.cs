using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Windows.Forms.VisualStyles;
using SDUI;
using SDUI.Controls;
using SDUI.Helpers;
using Button = SDUI.Controls.Button;
using ComboBox = System.Windows.Forms.ComboBox;
using ContentAlignment = System.Drawing.ContentAlignment;
using ContextMenuStrip = System.Windows.Forms.ContextMenuStrip;
using FlowLayoutPanel = System.Windows.Forms.FlowLayoutPanel;
using Label = SDUI.Controls.Label;

namespace RSBot.Manager;

internal sealed class MainWindow : UIWindow
{
    private const string VisibleColumn = "Visible";
    private const string GroupColumn = "Group";
    private const string ProfileColumn = "Profile";
    private const string AutoRestartColumn = "AutoRestart";
    private const string StateColumn = "State";
    private const string ProcessIdColumn = "ProcessId";
    private const string NoteColumn = "Note";

    private const string OpenAppItem = "Bật app bot";
    private const string OpenClientItem = "Bật client (app + game)";
    private const string CloseItem = "Đóng app";
    private const string ShowClientItem = "Hiện client";
    private const string HideClientItem = "Ẩn client";
    private const string RemoveItem = "Xóa profile";

    private readonly string _botPath;
    private readonly string _userDirectory;
    private readonly string _settingsPath;
    private readonly ManagerSettings _settings;
    private readonly BotSupervisor _supervisor;
    private readonly DataGridView _grid = new();
    private readonly ComboBox _groups = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 180 };

    // The SDUI label clips the first letter of docked text.
    private readonly System.Windows.Forms.Label _status = new();
    private readonly Timer _timer = new() { Interval = 1000 };

    private ContextMenuStrip _menu;

    public MainWindow()
    {
        var buildDirectory = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, ".."));
        _botPath = Path.Combine(buildDirectory, "OasisBot.exe");
        _userDirectory = Path.Combine(buildDirectory, "User");

        // Stored below Build\User because a clean build only keeps that folder.
        _settingsPath = Path.Combine(_userDirectory, "_Manager", "settings.json");
        _settings = ManagerSettings.Load(_settingsPath);
        _supervisor = new BotSupervisor(_settings, _botPath, _userDirectory, SaveSettings);

        ColorScheme.BackColor = WindowsHelper.IsDark() ? Color.FromArgb(32, 32, 32) : Color.White;
        BackColor = ColorScheme.BackColor;

        Text = "OasisBot Manager";
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(900, 440);
        MinimumSize = new Size(700, 300);
        StartPosition = FormStartPosition.CenterScreen;

        BuildLayout();
        RefreshGroups(null);

        _timer.Tick += (_, _) => RefreshBots();
        Load += (_, _) =>
        {
            RefreshBots();
            SortRows();
            _timer.Start();
        };
        // The grid selects its first row when it becomes visible.
        Shown += (_, _) => BeginInvoke(_grid.ClearSelection);
    }

    private void BuildLayout()
    {
        InitializeGrid();

        var toolbar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            Padding = new Padding(6),
            BackColor = Color.Transparent,
        };

        var groupLabel = new Label
        {
            Text = "Nhóm (server)",
            AutoSize = true,
            Margin = new Padding(3, 9, 3, 0),
        };
        _groups.Margin = new Padding(3, 6, 9, 0);

        toolbar.Controls.Add(groupLabel);
        toolbar.Controls.Add(_groups);
        toolbar.Controls.Add(CreateButton("Tạo nhóm", CreateGroup));
        toolbar.Controls.Add(CreateButton("Sửa nhóm", EditGroup));
        toolbar.Controls.Add(CreateButton("Xóa nhóm", RemoveGroup));
        var addButton = CreateButton("Thêm profile", AddProfile);
        toolbar.Controls.Add(addButton);
        toolbar.SetFlowBreak(addButton, true);

        AddNumber(toolbar, "Mở cách nhau (giây)", _settings.LaunchDelaySeconds, 0, 120, value =>
            _settings.LaunchDelaySeconds = value
        );
        AddNumber(toolbar, "Mở lại tối đa", _settings.MaxRestarts, 0, 20, value => _settings.MaxRestarts = value);

        _status.Dock = DockStyle.Bottom;
        _status.AutoSize = false;
        _status.Height = 24;
        _status.TextAlign = ContentAlignment.MiddleLeft;
        _status.Padding = new Padding(6, 0, 0, 0);
        _status.ForeColor = ColorScheme.ForeColor;
        _status.BackColor = ColorScheme.BackColor;

        // The fill control has to be added first to be docked last.
        Controls.Add(_grid);
        Controls.Add(toolbar);
        Controls.Add(_status);
    }

    private void InitializeGrid()
    {
        _grid.Dock = DockStyle.Fill;
        _grid.AllowUserToAddRows = false;
        _grid.AllowUserToDeleteRows = false;
        _grid.AllowUserToResizeRows = false;
        _grid.RowHeadersVisible = false;
        _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _grid.MultiSelect = true;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _grid.BorderStyle = BorderStyle.None;
        _grid.EditMode = DataGridViewEditMode.EditOnEnter;
        _grid.BackgroundColor = ColorScheme.BackColor;
        _grid.DefaultCellStyle.BackColor = ColorScheme.BackColor;
        _grid.DefaultCellStyle.ForeColor = ColorScheme.ForeColor;
        _grid.ColumnHeadersDefaultCellStyle.BackColor = ColorScheme.BackColor;
        _grid.ColumnHeadersDefaultCellStyle.ForeColor = ColorScheme.ForeColor;
        _grid.EnableHeadersVisualStyles = false;

        // Selected rows are highlighted, the context menu acts on them.
        foreach (var style in new[] { _grid.DefaultCellStyle, _grid.ColumnHeadersDefaultCellStyle })
        {
            style.SelectionBackColor = SystemColors.Highlight;
            style.SelectionForeColor = SystemColors.HighlightText;
        }

        _grid.Columns.Add(
            new DataGridViewCheckBoxColumn
            {
                Name = VisibleColumn,
                HeaderText = "Hiện bot",
                FillWeight = 55,
                ReadOnly = true,
            }
        );
        AddTextColumn(GroupColumn, "Nhóm", 90);
        AddTextColumn(ProfileColumn, "Profile (nhấp đúp để đổi tên)", 130);
        _grid.Columns.Add(
            new DataGridViewCheckBoxColumn
            {
                Name = AutoRestartColumn,
                HeaderText = "Tự mở lại",
                FillWeight = 50,
            }
        );
        AddTextColumn(StateColumn, "Trạng thái", 70);
        AddTextColumn(ProcessIdColumn, "PID", 45);
        AddTextColumn(NoteColumn, "Ghi chú", 250);

        _grid.CurrentCellDirtyStateChanged += (_, _) =>
        {
            if (_grid.CurrentCell is DataGridViewCheckBoxCell)
                _grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        _grid.CellValueChanged += Grid_CellValueChanged;
        _grid.CellContentClick += Grid_CellContentClick;
        _grid.CellPainting += Grid_CellPainting;
        _grid.CellMouseDown += Grid_CellMouseDown;
        _grid.MouseDown += Grid_MouseDown;
        _grid.CellDoubleClick += Grid_CellDoubleClick;
    }

    private void Grid_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || _grid.Columns[e.ColumnIndex].Name != ProfileColumn)
            return;

        var bot = (BotInstance)_grid.Rows[e.RowIndex].Tag;
        using var dialog = new RenameProfileDialog(bot.Profile);
        if (dialog.ShowDialog(this) != DialogResult.OK || dialog.ProfileName == bot.Profile)
            return;

        var error = _supervisor.Rename(bot, dialog.ProfileName);
        if (error != null)
        {
            ShowWarning(error);
            return;
        }

        RefreshBots();
    }

    private void AddTextColumn(string name, string header, float fillWeight)
    {
        _grid.Columns.Add(
            new DataGridViewTextBoxColumn
            {
                Name = name,
                HeaderText = header,
                FillWeight = fillWeight,
                ReadOnly = true,
            }
        );
    }

    private static Button CreateButton(string text, Action onClick)
    {
        var button = new Button { Text = text, Size = new Size(120, 28) };
        button.Click += (_, _) => onClick();

        return button;
    }

    private void AddNumber(Control parent, string text, int value, int minimum, int maximum, Action<int> apply)
    {
        var label = new Label
        {
            Text = text,
            AutoSize = true,
            Margin = new Padding(12, 9, 3, 0),
        };
        var input = new NumericUpDown
        {
            Minimum = minimum,
            Maximum = maximum,
            Value = Math.Clamp(value, minimum, maximum),
            Width = 55,
            Margin = new Padding(3, 6, 3, 0),
        };
        input.ValueChanged += (_, _) =>
        {
            apply((int)input.Value);
            SaveSettings();
        };

        parent.Controls.Add(label);
        parent.Controls.Add(input);
    }

    private void RefreshBots()
    {
        _supervisor.Tick();
        SynchronizeRows();

        if (!File.Exists(_botPath))
            _status.Text = $"Không tìm thấy {_botPath}";
        else if (_settings.Groups.Count == 0)
            _status.Text = "Chưa có nhóm nào. Bấm Tạo nhóm để bắt đầu.";
        else if (_supervisor.Bots.Count == 0)
            _status.Text = "Chưa có profile nào. Chọn nhóm rồi bấm Thêm profile.";
        else if (_status.Text.Length == 0)
            _status.Text = "Chuột phải vào profile để mở, đóng, ẩn/hiện client hoặc xóa.";
    }

    private void RefreshGroups(string selected)
    {
        _groups.Items.Clear();
        _groups.Items.AddRange(_settings.Groups.Select(group => (object)group.Name).ToArray());
        _groups.SelectedItem = selected ?? _settings.Groups.FirstOrDefault()?.Name;
    }

    private ServerGroup SelectedGroup()
    {
        var group = _settings.FindGroup(_groups.SelectedItem as string);
        if (group == null)
            ShowWarning("Hãy tạo nhóm trước.");

        return group;
    }

    private void CreateGroup()
    {
        using var dialog = new GroupDialog(null);
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;

        var group = dialog.Group;
        if (!_supervisor.AddGroup(group))
        {
            ShowWarning($"Đã có nhóm {group.Name}.");
            return;
        }

        _status.Text = string.Empty;
        RefreshGroups(group.Name);
        RefreshBots();
    }

    private void EditGroup()
    {
        var group = SelectedGroup();
        if (group == null)
            return;

        using var dialog = new GroupDialog(group);
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;

        var changes = dialog.Group;
        if (!_supervisor.UpdateGroup(group, changes))
        {
            ShowWarning($"Đã có nhóm {changes.Name}.");
            return;
        }

        RefreshGroups(group.Name);
        RefreshBots();
        SortRows();
    }

    private void RemoveGroup()
    {
        var group = SelectedGroup();
        if (group == null)
            return;

        if (_supervisor.Bots.Any(bot => _settings.FindGroup(bot.Settings.Group) == group))
        {
            ShowWarning($"Hãy xóa hết profile trong nhóm {group.Name} trước.");
            return;
        }

        if (Confirm($"Xóa nhóm {group.Name}?") && _supervisor.RemoveGroup(group))
        {
            _status.Text = string.Empty;
            RefreshGroups(null);
            RefreshBots();
        }
    }

    private void AddProfile()
    {
        var group = SelectedGroup();
        if (group == null)
            return;

        var available = (ProfileCatalog.ReadProfiles(_userDirectory) ?? [])
            .Where(profile => !_settings.Bots.ContainsKey(profile))
            .ToArray();

        using var dialog = new AddProfileDialog(group.Name, available);
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;

        // Keep the bot's spelling when an existing profile is typed in another case.
        var name = available.FirstOrDefault(p => p.Equals(dialog.ProfileName, StringComparison.OrdinalIgnoreCase))
            ?? dialog.ProfileName;

        if (!ProfileCatalog.IsValidName(name))
        {
            ShowWarning("Tên profile không hợp lệ.");
            return;
        }

        var bot = _supervisor.Add(name, group);
        if (bot == null)
        {
            ShowWarning($"Profile {name} đã có trong danh sách.");
            return;
        }

        _status.Text = string.Empty;
        RefreshBots();
        SortRows();
    }

    private bool Confirm(string text) =>
        System.Windows.Forms.MessageBox.Show(this, text, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning)
        == DialogResult.Yes;

    private void ShowWarning(string text) =>
        System.Windows.Forms.MessageBox.Show(this, text, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);

    private void SynchronizeRows()
    {
        var rows = _grid.Rows.Cast<DataGridViewRow>().ToDictionary(row => (BotInstance)row.Tag);
        foreach (var (bot, row) in rows)
        {
            if (!_supervisor.Bots.Contains(bot))
                _grid.Rows.Remove(row);
        }

        var botWindows = WindowControl.FindBotWindows(
            _supervisor.Bots.Where(bot => bot.Process != null).Select(bot => bot.Process.Id).ToHashSet()
        );

        foreach (var bot in _supervisor.Bots)
        {
            var row = rows.GetValueOrDefault(bot) ?? AddRow(bot);

            SetValue(row, GroupColumn, bot.Settings.Group ?? string.Empty);
            SetValue(row, ProfileColumn, bot.Profile);
            SetValue(row, StateColumn, Describe(bot.State));
            SetValue(row, ProcessIdColumn, bot.Process?.Id.ToString() ?? string.Empty);
            SetValue(row, NoteColumn, bot.Note);
            UpdateWindowState(
                row,
                bot,
                bot.Process == null ? IntPtr.Zero : botWindows.GetValueOrDefault(bot.Process.Id)
            );
        }
    }

    private void SortRows()
    {
        _grid.Sort(_grid.Columns[GroupColumn], ListSortDirection.Ascending);
        _grid.ClearSelection();
    }

    private DataGridViewRow AddRow(BotInstance bot)
    {
        var index = _grid.Rows.Add(false, bot.Settings.Group, bot.Profile, bot.Settings.AutoRestart);

        var row = _grid.Rows[index];
        row.Tag = bot;

        return row;
    }

    private void UpdateWindowState(DataGridViewRow row, BotInstance bot, IntPtr window)
    {
        var cell = row.Cells[VisibleColumn];

        var hasWindow = window != IntPtr.Zero;
        if (!Equals(cell.Tag, hasWindow))
        {
            cell.Tag = hasWindow;
            _grid.InvalidateCell(cell);
        }

        var isShown = hasWindow && WindowControl.IsShown(window);
        if (!Equals(cell.Value, isShown))
            cell.Value = isShown;

        // Rows of bots that are not running stand out.
        var isOff = bot.Process == null;
        var backColor = isOff ? OffBackColor : ColorScheme.BackColor;
        if (row.DefaultCellStyle.BackColor == backColor)
            return;

        row.DefaultCellStyle.BackColor = backColor;
        row.DefaultCellStyle.ForeColor = isOff ? Color.Gray : ColorScheme.ForeColor;
    }

    private static Color OffBackColor =>
        ColorScheme.BackColor.GetBrightness() < 0.5f ? Color.FromArgb(62, 62, 62) : Color.FromArgb(225, 225, 225);

    // Unchanged cells are left alone to avoid flicker.
    private static void SetValue(DataGridViewRow row, string column, string value)
    {
        if (!Equals(row.Cells[column].Value, value))
            row.Cells[column].Value = value;
    }

    private static string Describe(BotState state) =>
        state switch
        {
            BotState.Queued => "Chờ mở",
            BotState.Running => "Đang chạy",
            BotState.Closing => "Đang đóng",
            BotState.Failed => "Lỗi",
            _ => "Đã tắt",
        };

    private void Grid_CellValueChanged(object sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || _grid.Columns[e.ColumnIndex].Name != AutoRestartColumn)
            return;

        var row = _grid.Rows[e.RowIndex];
        if (row.Tag is not BotInstance bot)
            return;

        bot.Settings.AutoRestart = (bool)row.Cells[e.ColumnIndex].Value;
        SaveSettings();
    }

    // The check box mirrors the real window, so a click acts on the window and not on the value.
    private void Grid_CellContentClick(object sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || _grid.Columns[e.ColumnIndex].Name != VisibleColumn)
            return;

        var row = _grid.Rows[e.RowIndex];
        var bot = (BotInstance)row.Tag;
        var window = bot.Process == null ? IntPtr.Zero : WindowControl.FindBotWindow(bot.Process.Id);
        if (window == IntPtr.Zero)
            return;

        var show = !WindowControl.IsShown(window);
        if (show)
            WindowControl.ShowWindow(window);
        else
            WindowControl.HideBot(window);

        // The window changes asynchronously, the next refresh confirms the value.
        row.Cells[VisibleColumn].Value = show;
    }

    private void Grid_CellPainting(object sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex < 0 || _grid.Columns[e.ColumnIndex].Name != VisibleColumn)
            return;

        if (_grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Tag is true)
            return;

        const CheckBoxState state = CheckBoxState.UncheckedDisabled;
        var size = CheckBoxRenderer.GetGlyphSize(e.Graphics, state);

        e.PaintBackground(e.CellBounds, false);
        CheckBoxRenderer.DrawCheckBox(
            e.Graphics,
            new Point(
                e.CellBounds.X + (e.CellBounds.Width - size.Width) / 2,
                e.CellBounds.Y + (e.CellBounds.Height - size.Height) / 2
            ),
            state
        );
        e.Handled = true;
    }

    private void Grid_CellMouseDown(object sender, DataGridViewCellMouseEventArgs e)
    {
        if (e.Button != MouseButtons.Right || e.RowIndex < 0)
            return;

        var clicked = _grid.Rows[e.RowIndex];
        if (!clicked.Selected)
        {
            _grid.ClearSelection();
            clicked.Selected = true;
        }

        _menu?.Dispose();
        var bots = _grid
            .SelectedRows.Cast<DataGridViewRow>()
            .OrderBy(row => row.Index)
            .Select(row => (BotInstance)row.Tag)
            .ToList();
        _menu = CreateProfileMenu(bots);
        _menu.Show(Cursor.Position);
    }

    private void Grid_MouseDown(object sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left && _grid.HitTest(e.X, e.Y).Type == DataGridViewHitTestType.None)
            _grid.ClearSelection();
    }

    private ContextMenuStrip CreateProfileMenu(List<BotInstance> bots)
    {
        // Each lookup takes a snapshot of all processes, so do it once per bot.
        var clients = bots.ToDictionary(bot => bot, _supervisor.FindClientWindow);
        var clientWindows = clients.Values.Where(window => window != IntPtr.Zero).ToLookup(WindowControl.IsShown);
        var hiddenClients = clientWindows[false].ToList();
        var shownClients = clientWindows[true].ToList();
        var canStartClient = bots.Any(bot =>
            bot.IsOff || bot.State == BotState.Queued || bot.State == BotState.Running && clients[bot] == IntPtr.Zero
        );

        var menu = new ContextMenuStrip();
        var title = bots.Count == 1 ? bots[0].Profile : $"{bots.Count} profile đã chọn";
        menu.Items.Add(new ToolStripMenuItem(title) { Enabled = false });
        menu.Items.Add(new ToolStripSeparator());
        // The supervisor ignores bots an action does not apply to.
        AddMenuItem(menu, OpenAppItem, bots.Any(bot => bot.IsOff), () =>
            bots.ForEach(bot => _supervisor.Start(bot, launchClient: false))
        );
        AddMenuItem(
            menu,
            OpenClientItem,
            canStartClient,
            // Not awaited so the window stays responsive, the timer shows the result.
            () => bots.ForEach(bot => _ = _supervisor.StartClientAsync(bot))
        );
        AddMenuItem(menu, CloseItem, bots.Any(bot => !bot.IsOff), () => bots.ForEach(_supervisor.Close));
        menu.Items.Add(new ToolStripSeparator());
        AddMenuItem(menu, ShowClientItem, hiddenClients.Count > 0, () =>
            hiddenClients.ForEach(WindowControl.ShowWindow)
        );
        AddMenuItem(menu, HideClientItem, shownClients.Count > 0, () => shownClients.ForEach(WindowControl.HideClient));
        menu.Items.Add(new ToolStripSeparator());
        AddMenuItem(menu, RemoveItem, bots.All(bot => bot.IsOff), () => RemoveProfiles(bots));

        return menu;
    }

    private void AddMenuItem(ContextMenuStrip menu, string text, bool enabled, Action onClick)
    {
        var item = new ToolStripMenuItem(text) { Enabled = enabled };
        item.Click += (_, _) =>
        {
            _status.Text = string.Empty;
            onClick();
            RefreshBots();
        };
        menu.Items.Add(item);
    }

    private void RemoveProfiles(List<BotInstance> bots)
    {
        var names = string.Join(", ", bots.Select(bot => bot.Profile));
        if (Confirm($"Xóa {names} khỏi danh sách? Dữ liệu profile của bot vẫn được giữ."))
            bots.ForEach(bot => _supervisor.Remove(bot));
    }

    private void SaveSettings()
    {
        try
        {
            _settings.Save(_settingsPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _status.Text = $"Không lưu được cấu hình: {ex.Message}";
        }
    }
}
