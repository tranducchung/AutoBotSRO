using System;
using System.Windows;
using RSBot.Core;
using EventManager = RSBot.Core.Event.EventManager;
using RSBot.Views.Controls;
using RSBot.Views.Controls.Cos;
using Forms = System.Windows.Forms;

namespace RSBot.Shell;

public partial class ShellWindow
{
    private readonly Forms.Panel _sidebarRoot = new()
    {
        Dock = Forms.DockStyle.Fill,
        AutoScroll = true,
    };

    private readonly Forms.Panel _sidebarCustom = new()
    {
        Dock = Forms.DockStyle.Fill,
        AutoScroll = true,
        Padding = new Forms.Padding(0, 8, 0, 0),
    };

    private void InitializeSidebar()
    {
        var cos = new CosController { Dock = Forms.DockStyle.Top };
        var entity = new Entity
        {
            Dock = Forms.DockStyle.Top,
            MinimumSize = new System.Drawing.Size(300, 95),
            Size = new System.Drawing.Size(300, 104),
        };

        _sidebarRoot.Controls.Add(_sidebarCustom);
        _sidebarRoot.Controls.Add(entity);
        _sidebarRoot.Controls.Add(cos);
        SidebarHost.Child = _sidebarRoot;
        ApplyViewTheme(_sidebarRoot);
    }

    private void RegisterSidebarEvents()
    {
        EventManager.SubscribeEvent(
            "OnAddSidebarElement",
            new Action<Forms.Control>(
                control =>
                    Dispatch(() =>
                    {
                        control.Dock = Forms.DockStyle.Top;
                        control.Width = 300;
                        _sidebarCustom.Controls.Add(control);
                        ApplyViewTheme(control);
                    })
            )
        );
        EventManager.SubscribeEvent("OnLoadCharacterStats", RefreshCharacterCard);
        EventManager.SubscribeEvent("OnUpdateHPMP", RefreshCharacterCard);
        EventManager.SubscribeEvent("OnLevelUp", new Action<byte>(_ => RefreshCharacterCard()));
        EventManager.SubscribeEvent("OnExpSpUpdate", RefreshCharacterCard);
        EventManager.SubscribeEvent("OnUpdateGold", RefreshCharacterCard);
        EventManager.SubscribeEvent("OnUpdateSP", RefreshCharacterCard);
    }

    private void RefreshCharacterCard()
    {
        if (Game.Player == null)
            return;

        Dispatch(() =>
        {
            var player = Game.Player;
            if (player == null)
                return;

            PlayerNameText.Text = player.Name;
            LevelText.Text = $"Lv. {player.Level}";
            StrengthText.Text = player.Strength.ToString();
            IntelligenceText.Text = player.Intelligence.ToString();
            GoldText.Text = player.Gold.ToString("#,#0");
            SkillPointsText.Text = player.SkillPoints.ToString("#,#0");

            SetBar(HpBar, HpText, player.Health, player.MaximumHealth);
            SetBar(MpBar, MpText, player.Mana, player.MaximumMana);

            var level = Game.ReferenceManager.GetRefLevel(player.Level);
            var experienceMaximum = level?.Exp_C ?? 1;
            ExpBar.Maximum = Math.Max(1, experienceMaximum);
            ExpBar.Value = Math.Clamp((double)player.Experience, 0, ExpBar.Maximum);
            ExpText.Text = $"{player.Experience / (double)Math.Max(1, experienceMaximum):P2}";
        });
    }

    private static void SetBar(
        System.Windows.Controls.ProgressBar bar,
        System.Windows.Controls.TextBlock text,
        long value,
        long maximum
    )
    {
        bar.Maximum = Math.Max(1, maximum);
        bar.Value = Math.Clamp((double)value, 0, bar.Maximum);
        text.Text = $"{value:#,#0} / {maximum:#,#0}";
    }

    private void ResetCharacterCard()
    {
        PlayerNameText.Text = "Chưa vào game";
        LevelText.Text = "Lv. 0";
        StrengthText.Text = "0";
        IntelligenceText.Text = "0";
        GoldText.Text = "0";
        SkillPointsText.Text = "0";
        HpBar.Maximum = 1;
        HpBar.Value = 0;
        MpBar.Maximum = 1;
        MpBar.Value = 0;
        ExpBar.Maximum = 1;
        ExpBar.Value = 0;
        HpText.Text = "0 / 0";
        MpText.Text = "0 / 0";
        ExpText.Text = "0%";
    }
}
