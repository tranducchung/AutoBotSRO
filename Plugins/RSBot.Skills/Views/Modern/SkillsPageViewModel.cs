using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using RSBot.Core;
using RSBot.Core.Event;
using RSBot.Core.Objects.Skill;
using RSBot.Core.PlayerConfigProfile;
using EventManager = RSBot.Core.Event.EventManager;

namespace RSBot.Skills.Views.Modern;

public sealed class SkillsPageViewModel : INotifyPropertyChanged
{
    private bool _loading;

    public SkillsPageViewModel()
    {
        Load();
        EventManager.SubscribeEvent("OnLoadCharacter", Load);
        EventManager.SubscribeEvent("OnSkillLearned", new Action<SkillInfo>(_ => RefreshSkills()));
        EventManager.SubscribeEvent("OnSkillUpgraded", new Action<SkillInfo, SkillInfo>((_, _) => RefreshSkills()));
    }

    public event PropertyChangedEventHandler PropertyChanged;

    public ObservableCollection<SkillInfo> Skills { get; } = new();

    private void Notify(string name) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    private void Load()
    {
        Dispatch(() =>
        {
            _loading = true;
            var config = PlayerConfig.Profile.Skills;
            UseSkillsInOrder = config.UseSkillsInOrder;
            UseDefaultAttack = config.UseDefaultAttack;
            CastBuffsBetweenAttacks = config.CastBuffsBetweenAttacks;
            CastBuffsDuringWalkBack = config.CastBuffsDuringWalkBack;
            CastBuffsInTowns = config.CastBuffsInTowns;
            UseTeleportSkill = config.UseTeleportSkill;
            WarlockMode = config.WarlockMode;
            DoNotAttack = config.DoNotAttack;
            AcceptResurrection = config.AcceptResurrection;
            ResurrectPartyMembers = config.ResurrectPartyMembers;
            ResDelaySeconds = config.ResDelaySeconds ?? SkillConfig.DefaultResDelaySeconds;
            ResRadius = config.ResRadius ?? SkillConfig.DefaultResRadius;
            AutoLearnMastery = config.AutoLearnMastery;
            LearnMasteryWhenBotStopped = config.LearnMasteryWhenBotStopped;
            MasteryGap = config.MasteryGap;
            ShowAttacks = config.ShowAttacks;
            ShowBuffs = config.ShowBuffs;
            HideLowerLevelSkills = config.HideLowerLevelSkills;
            RefreshSkills();
            _loading = false;
        });
    }

    private void RefreshSkills()
    {
        Dispatch(() =>
        {
            Skills.Clear();
            if (Game.Player?.Skills?.KnownSkills != null)
            {
                foreach (var skill in Game.Player.Skills.KnownSkills.Where(s => s.Enabled))
                    Skills.Add(skill);
            }

            var config = PlayerConfig.Profile.Skills;
            ImbueSkill = Skills.FirstOrDefault(s => s.Id == config.ImbueSkillId);
            TeleportSkill = Skills.FirstOrDefault(s => s.Id == config.TeleportSkillId);
            ResurrectionSkill = Skills.FirstOrDefault(s => s.Id == config.ResurrectionSkillId);
        });
    }

    private SkillInfo _imbueSkill;
    public SkillInfo ImbueSkill
    {
        get => _imbueSkill;
        set
        {
            _imbueSkill = value;
            Notify(nameof(ImbueSkill));
            if (!_loading)
            {
                PlayerConfig.Profile.Skills.ImbueSkillId = value?.Id ?? 0;
                Save();
            }
        }
    }

    private SkillInfo _teleportSkill;
    public SkillInfo TeleportSkill
    {
        get => _teleportSkill;
        set
        {
            _teleportSkill = value;
            Notify(nameof(TeleportSkill));
            if (!_loading)
            {
                PlayerConfig.Profile.Skills.TeleportSkillId = value?.Id ?? 0;
                Save();
            }
        }
    }

    private SkillInfo _resurrectionSkill;
    public SkillInfo ResurrectionSkill
    {
        get => _resurrectionSkill;
        set
        {
            _resurrectionSkill = value;
            Notify(nameof(ResurrectionSkill));
            if (!_loading)
            {
                PlayerConfig.Profile.Skills.ResurrectionSkillId = value?.Id ?? 0;
                Save();
            }
        }
    }

    private bool _useSkillsInOrder;
    public bool UseSkillsInOrder
    {
        get => _useSkillsInOrder;
        set { Set(ref _useSkillsInOrder, value, nameof(UseSkillsInOrder), c => c.UseSkillsInOrder = value); }
    }

    private bool _useDefaultAttack;
    public bool UseDefaultAttack
    {
        get => _useDefaultAttack;
        set { Set(ref _useDefaultAttack, value, nameof(UseDefaultAttack), c => c.UseDefaultAttack = value); }
    }

    private bool _castBuffsBetweenAttacks;
    public bool CastBuffsBetweenAttacks
    {
        get => _castBuffsBetweenAttacks;
        set { Set(ref _castBuffsBetweenAttacks, value, nameof(CastBuffsBetweenAttacks), c => c.CastBuffsBetweenAttacks = value); }
    }

    private bool _castBuffsDuringWalkBack;
    public bool CastBuffsDuringWalkBack
    {
        get => _castBuffsDuringWalkBack;
        set { Set(ref _castBuffsDuringWalkBack, value, nameof(CastBuffsDuringWalkBack), c => c.CastBuffsDuringWalkBack = value); }
    }

    private bool _castBuffsInTowns;
    public bool CastBuffsInTowns
    {
        get => _castBuffsInTowns;
        set { Set(ref _castBuffsInTowns, value, nameof(CastBuffsInTowns), c => c.CastBuffsInTowns = value); }
    }

    private bool _useTeleportSkill;
    public bool UseTeleportSkill
    {
        get => _useTeleportSkill;
        set { Set(ref _useTeleportSkill, value, nameof(UseTeleportSkill), c => c.UseTeleportSkill = value); }
    }

    private bool _warlockMode;
    public bool WarlockMode
    {
        get => _warlockMode;
        set { Set(ref _warlockMode, value, nameof(WarlockMode), c => c.WarlockMode = value); }
    }

    private bool _doNotAttack;
    public bool DoNotAttack
    {
        get => _doNotAttack;
        set { Set(ref _doNotAttack, value, nameof(DoNotAttack), c => c.DoNotAttack = value); }
    }

    private bool _acceptResurrection;
    public bool AcceptResurrection
    {
        get => _acceptResurrection;
        set { Set(ref _acceptResurrection, value, nameof(AcceptResurrection), c => c.AcceptResurrection = value); }
    }

    private bool _resurrectPartyMembers;
    public bool ResurrectPartyMembers
    {
        get => _resurrectPartyMembers;
        set { Set(ref _resurrectPartyMembers, value, nameof(ResurrectPartyMembers), c => c.ResurrectPartyMembers = value); }
    }

    private ushort _resDelaySeconds;
    public ushort ResDelaySeconds
    {
        get => _resDelaySeconds;
        set
        {
            _resDelaySeconds = value;
            Notify(nameof(ResDelaySeconds));
            if (!_loading)
            {
                PlayerConfig.Profile.Skills.ResDelaySeconds = value;
                Save();
            }
        }
    }

    private ushort _resRadius;
    public ushort ResRadius
    {
        get => _resRadius;
        set
        {
            _resRadius = value;
            Notify(nameof(ResRadius));
            if (!_loading)
            {
                PlayerConfig.Profile.Skills.ResRadius = value;
                Save();
            }
        }
    }

    private bool _autoLearnMastery;
    public bool AutoLearnMastery
    {
        get => _autoLearnMastery;
        set { Set(ref _autoLearnMastery, value, nameof(AutoLearnMastery), c => c.AutoLearnMastery = value); }
    }

    private bool _learnMasteryWhenBotStopped;
    public bool LearnMasteryWhenBotStopped
    {
        get => _learnMasteryWhenBotStopped;
        set { Set(ref _learnMasteryWhenBotStopped, value, nameof(LearnMasteryWhenBotStopped), c => c.LearnMasteryWhenBotStopped = value); }
    }

    private int _masteryGap;
    public int MasteryGap
    {
        get => _masteryGap;
        set
        {
            _masteryGap = value;
            Notify(nameof(MasteryGap));
            if (!_loading)
            {
                PlayerConfig.Profile.Skills.MasteryGap = value;
                Save();
            }
        }
    }

    private bool _showAttacks;
    public bool ShowAttacks
    {
        get => _showAttacks;
        set { Set(ref _showAttacks, value, nameof(ShowAttacks), c => c.ShowAttacks = value); }
    }

    private bool _showBuffs;
    public bool ShowBuffs
    {
        get => _showBuffs;
        set { Set(ref _showBuffs, value, nameof(ShowBuffs), c => c.ShowBuffs = value); }
    }

    private bool _hideLowerLevelSkills;
    public bool HideLowerLevelSkills
    {
        get => _hideLowerLevelSkills;
        set { Set(ref _hideLowerLevelSkills, value, nameof(HideLowerLevelSkills), c => c.HideLowerLevelSkills = value); }
    }

    private void Set(ref bool field, bool value, string name, Action<SkillConfig> apply)
    {
        field = value;
        Notify(name);
        if (_loading)
            return;
        apply(PlayerConfig.Profile.Skills);
        Save();
    }

    private void Save() => PlayerConfig.Save();

    private static void Dispatch(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher == null || dispatcher.CheckAccess())
            action();
        else
            dispatcher.BeginInvoke(action);
    }
}
