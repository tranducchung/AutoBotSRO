using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RSBot.Core;
using EventManager = RSBot.Core.Event.EventManager;
using RSBot.Core.Objects.Skill;
using RSBot.Protection.Components.Player;

namespace RSBot.Protection.Views.Modern;

public sealed partial class ProtectionPageViewModel : ObservableObject
{
    private bool _loading;
    private bool _skillSettingsLoaded;
    private bool _statIncreaseRunning;

    public ProtectionPageViewModel()
    {
        PropertyChanged += OnPropertyChanged;
        EventManager.SubscribeEvent("OnLoadCharacter", LoadCharacter);
        EventManager.SubscribeEvent("OnSkillLearned", new Action<SkillInfo>(_ => RefreshSkills()));
        EventManager.SubscribeEvent(
            "OnSkillUpgraded",
            new Action<SkillInfo, SkillInfo>(OnSkillUpgraded)
        );
        EventManager.SubscribeEvent("OnIncreaseStrength", OnIncreaseStat);
        EventManager.SubscribeEvent("OnIncreaseIntelligence", OnIncreaseStat);
    }

    public ObservableCollection<SkillInfo> Skills { get; } = new();

    [ObservableProperty]
    private bool _useHpPotions;

    [ObservableProperty]
    private int _minHpPotionPercent;

    [ObservableProperty]
    private bool _useMpPotions;

    [ObservableProperty]
    private int _minMpPotionPercent;

    [ObservableProperty]
    private bool _useVigorHp;

    [ObservableProperty]
    private int _minPlayerHpVigorPercent;

    [ObservableProperty]
    private bool _useVigorMp;

    [ObservableProperty]
    private int _minPlayerMpVigorPercent;

    [ObservableProperty]
    private bool _useSkillHp;

    [ObservableProperty]
    private int _minSkillHpPercent;

    [ObservableProperty]
    private SkillInfo _hpSkill;

    [ObservableProperty]
    private bool _useSkillMp;

    [ObservableProperty]
    private int _minSkillMpPercent;

    [ObservableProperty]
    private SkillInfo _mpSkill;

    [ObservableProperty]
    private bool _useUniversalPills;

    [ObservableProperty]
    private bool _useBadStatusSkill;

    [ObservableProperty]
    private SkillInfo _badStatusSkill;

    [ObservableProperty]
    private bool _usePetHp;

    [ObservableProperty]
    private int _minPetHpPercent;

    [ObservableProperty]
    private bool _usePetHgp;

    [ObservableProperty]
    private int _minPetHgpPercent;

    [ObservableProperty]
    private bool _autoSummonAttackPet;

    [ObservableProperty]
    private bool _autoReviveAttackPet;

    [ObservableProperty]
    private bool _useAbnormalStatePotion;

    [ObservableProperty]
    private bool _checkDead;

    [ObservableProperty]
    private int _deadTimeoutSeconds;

    [ObservableProperty]
    private bool _checkDurability;

    [ObservableProperty]
    private bool _checkInventoryFull;

    [ObservableProperty]
    private bool _checkNoArrows;

    [ObservableProperty]
    private bool _checkNoHpPotions;

    [ObservableProperty]
    private int _minHpPotionsLeft;

    [ObservableProperty]
    private bool _checkNoMpPotions;

    [ObservableProperty]
    private int _minMpPotionsLeft;

    [ObservableProperty]
    private bool _checkLevelUp;

    [ObservableProperty]
    private bool _returnOnFullPetInventory;

    [ObservableProperty]
    private bool _stopBotOnReturnToTown;

    [ObservableProperty]
    private bool _checkShardFatigue;

    [ObservableProperty]
    private int _shardFatigueMinToDc;

    [ObservableProperty]
    private bool _increaseWhenBotStopped;

    [ObservableProperty]
    private bool _autoIncreaseStr;

    [ObservableProperty]
    private bool _autoIncreaseInt;

    [ObservableProperty]
    private int _pointsToStr;

    [ObservableProperty]
    private int _pointsToInt;

    [ObservableProperty]
    private string _runStatIncreaseText = "Chạy";

    [RelayCommand]
    private void ToggleStatIncrease()
    {
        if (_statIncreaseRunning)
        {
            _statIncreaseRunning = false;
            RunStatIncreaseText = "Chạy";
            StatPointsHandler.CancellationRequested = true;
            return;
        }

        var step = PointsToInt + PointsToStr;
        if (step == 0 || Game.Player == null || Game.Player.StatPoints < step)
            return;

        StatPointsHandler.CancellationRequested = false;
        var steps = (int)Math.Max(1, Game.Player.StatPoints / step);
        Task.Run(() => StatPointsHandler.IncreaseStatPoints(steps));
        _statIncreaseRunning = true;
        RunStatIncreaseText = "Huỷ";
    }

    private void LoadCharacter()
    {
        Dispatch(() =>
        {
            _loading = true;
            try
            {
                var config = PlayerConfig.Profile.Protection;
                UseHpPotions = config.UseHpPotions;
                MinHpPotionPercent = config.MinHpPotionPercent;
                UseMpPotions = config.UseMpPotions;
                MinMpPotionPercent = config.MinMpPotionPercent;
                UseVigorHp = config.UseVigorHp;
                MinPlayerHpVigorPercent = config.MinPlayerHpVigorPercent;
                UseVigorMp = config.UseVigorMp;
                MinPlayerMpVigorPercent = config.MinPlayerMpVigorPercent;
                UseSkillHp = config.UseSkillHp;
                MinSkillHpPercent = config.MinSkillHpPercent;
                UseSkillMp = config.UseSkillMp;
                MinSkillMpPercent = config.MinSkillMpPercent;
                UseUniversalPills = config.UseUniversalPills;
                UseBadStatusSkill = config.UseBadStatusSkill;
                UsePetHp = config.UsePetHp;
                MinPetHpPercent = config.MinPetHpPercent;
                UsePetHgp = config.UsePetHgp;
                MinPetHgpPercent = config.MinPetHgpPercent;
                AutoSummonAttackPet = config.AutoSummonAttackPet;
                AutoReviveAttackPet = config.AutoReviveAttackPet;
                UseAbnormalStatePotion = config.UseAbnormalStatePotion;
                CheckDead = config.CheckDead;
                DeadTimeoutSeconds = config.DeadTimeoutSeconds;
                CheckDurability = config.CheckDurability;
                CheckInventoryFull = config.CheckInventoryFull;
                CheckNoArrows = config.CheckNoArrows;
                CheckNoHpPotions = config.CheckNoHpPotions;
                MinHpPotionsLeft = config.MinHpPotionsLeft;
                CheckNoMpPotions = config.CheckNoMpPotions;
                MinMpPotionsLeft = config.MinMpPotionsLeft;
                CheckLevelUp = config.CheckLevelUp;
                ReturnOnFullPetInventory = config.ReturnOnFullPetInventory;
                StopBotOnReturnToTown = config.StopBotOnReturnToTown;
                CheckShardFatigue = config.CheckShardFatigue;
                ShardFatigueMinToDc = config.ShardFatigueMinToDc;
                IncreaseWhenBotStopped = config.IncreaseWhenBotStopped;
                AutoIncreaseStr = config.AutoIncreaseStr;
                AutoIncreaseInt = config.AutoIncreaseInt;
                PointsToInt = Math.Clamp(config.PointsToInt, 0, 3);
                PointsToStr = Math.Clamp(config.PointsToStr, 0, 3 - PointsToInt);
                RefreshSkills();
            }
            finally
            {
                _loading = false;
            }
        });
    }

    private void RefreshSkills()
    {
        Dispatch(() =>
        {
            _skillSettingsLoaded = false;
            Skills.Clear();

            foreach (
                var skill in Game.Player?.Skills?.KnownSkills
                    .Where(skill => skill.Enabled)
                    .Where(skill => !skill.IsPassive)
                    .Where(skill => !skill.Record.Target_Required || skill.Record.TargetGroup_Self)
                    ?? []
            )
                Skills.Add(skill);

            var config = PlayerConfig.Profile.Protection;
            HpSkill = Skills.FirstOrDefault(skill => skill.Id == config.HpSkillId);
            MpSkill = Skills.FirstOrDefault(skill => skill.Id == config.MpSkillId);
            BadStatusSkill = Skills.FirstOrDefault(skill => skill.Id == config.BadStatusSkillId);
            _skillSettingsLoaded = true;
        });
    }

    private void OnSkillUpgraded(SkillInfo oldSkill, SkillInfo newSkill)
    {
        var config = PlayerConfig.Profile.Protection;
        var changed = false;

        if (config.HpSkillId == oldSkill.Id)
        {
            config.HpSkillId = newSkill.Id;
            changed = true;
        }
        if (config.MpSkillId == oldSkill.Id)
        {
            config.MpSkillId = newSkill.Id;
            changed = true;
        }
        if (config.BadStatusSkillId == oldSkill.Id)
        {
            config.BadStatusSkillId = newSkill.Id;
            changed = true;
        }

        if (changed)
            PlayerConfig.Save();
        RefreshSkills();
    }

    private void OnIncreaseStat()
    {
        if (_statIncreaseRunning && Game.Player != null && Game.Player.StatPoints < PointsToInt + PointsToStr)
            Dispatch(() =>
            {
                _statIncreaseRunning = false;
                RunStatIncreaseText = "Chạy";
            });
    }

    private void OnPropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        if (_loading)
            return;

        if (e.PropertyName == nameof(PointsToInt))
        {
            if (PointsToStr > MaxPointsToStr)
                PointsToStr = MaxPointsToStr;
            OnPropertyChanged(nameof(MaxPointsToStr));
        }
        else if (e.PropertyName == nameof(PointsToStr))
        {
            if (PointsToInt > MaxPointsToInt)
                PointsToInt = MaxPointsToInt;
            OnPropertyChanged(nameof(MaxPointsToInt));
        }

        if (e.PropertyName != nameof(RunStatIncreaseText))
            ApplySettings();
    }

    public int MaxPointsToStr => 3 - PointsToInt;

    public int MaxPointsToInt => 3 - PointsToStr;

    private void ApplySettings()
    {
        var config = PlayerConfig.Profile.Protection;
        config.UseHpPotions = UseHpPotions;
        config.MinHpPotionPercent = MinHpPotionPercent;
        config.UseMpPotions = UseMpPotions;
        config.MinMpPotionPercent = MinMpPotionPercent;
        config.UseVigorHp = UseVigorHp;
        config.MinPlayerHpVigorPercent = MinPlayerHpVigorPercent;
        config.UseVigorMp = UseVigorMp;
        config.MinPlayerMpVigorPercent = MinPlayerMpVigorPercent;
        config.UseSkillHp = UseSkillHp;
        config.MinSkillHpPercent = MinSkillHpPercent;
        config.UseSkillMp = UseSkillMp;
        config.MinSkillMpPercent = MinSkillMpPercent;
        config.UseUniversalPills = UseUniversalPills;
        config.UseBadStatusSkill = UseBadStatusSkill;
        config.UsePetHp = UsePetHp;
        config.MinPetHpPercent = MinPetHpPercent;
        config.UsePetHgp = UsePetHgp;
        config.MinPetHgpPercent = MinPetHgpPercent;
        config.AutoSummonAttackPet = AutoSummonAttackPet;
        config.AutoReviveAttackPet = AutoReviveAttackPet;
        config.UseAbnormalStatePotion = UseAbnormalStatePotion;
        config.CheckDead = CheckDead;
        config.DeadTimeoutSeconds = DeadTimeoutSeconds;
        config.CheckDurability = CheckDurability;
        config.CheckInventoryFull = CheckInventoryFull;
        config.CheckNoArrows = CheckNoArrows;
        config.CheckNoHpPotions = CheckNoHpPotions;
        config.MinHpPotionsLeft = MinHpPotionsLeft;
        config.CheckNoMpPotions = CheckNoMpPotions;
        config.MinMpPotionsLeft = MinMpPotionsLeft;
        config.CheckLevelUp = CheckLevelUp;
        config.ReturnOnFullPetInventory = ReturnOnFullPetInventory;
        config.StopBotOnReturnToTown = StopBotOnReturnToTown;
        config.CheckShardFatigue = CheckShardFatigue;
        config.ShardFatigueMinToDc = ShardFatigueMinToDc;
        config.IncreaseWhenBotStopped = IncreaseWhenBotStopped;
        config.AutoIncreaseStr = AutoIncreaseStr;
        config.AutoIncreaseInt = AutoIncreaseInt;
        config.PointsToStr = PointsToStr;
        config.PointsToInt = PointsToInt;

        if (_skillSettingsLoaded)
        {
            config.HpSkillId = HpSkill?.Id ?? 0;
            config.MpSkillId = MpSkill?.Id ?? 0;
            config.BadStatusSkillId = BadStatusSkill?.Id ?? 0;
        }

        PlayerConfig.Save();
    }

    private static void Dispatch(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher == null || dispatcher.CheckAccess())
            action();
        else
            dispatcher.BeginInvoke(action);
    }
}
