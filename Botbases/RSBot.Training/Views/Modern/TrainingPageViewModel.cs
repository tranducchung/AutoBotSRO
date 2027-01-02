using System;
using System.ComponentModel;
using System.Windows;
using RSBot.Core;
using RSBot.Core.Event;
using RSBot.Core.PlayerConfigProfile;
using EventManager = RSBot.Core.Event.EventManager;

namespace RSBot.Training.Views.Modern;

public sealed class TrainingPageViewModel : INotifyPropertyChanged
{
    private bool _loading;

    public TrainingPageViewModel()
    {
        Load();
        EventManager.SubscribeEvent("OnLoadCharacter", Load);
        EventManager.SubscribeEvent("OnSetTrainingArea", Load);
    }

    public event PropertyChangedEventHandler PropertyChanged;

    private void Notify(string name) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    private void Load()
    {
        Dispatch(() =>
        {
            _loading = true;
            var config = PlayerConfig.Profile.Training;
            AttackWeakerFirst = config.AttackWeakerFirst;
            DontFollowMobs = config.DontFollowMobs;
            IgnoreDimensionPillar = config.IgnoreDimensionPillar;
            ReturnToCenter = config.ReturnToCenter;
            WalkAround = config.WalkAround;
            CastBuffs = config.CastBuffs;
            UseMount = config.UseMount;
            UseSpeedDrug = config.UseSpeedDrug;
            UseReverseScroll = config.UseReverseScroll;
            BerserkWhenFull = config.BerserkWhenFull;
            BerserkOnMonsterRarity = config.BerserkOnMonsterRarity;
            BerserkOnMonsterAmount = config.BerserkOnMonsterAmount;
            MinBerserkMonsterAmount = config.MinBerserkMonsterAmount;
            BerserkAvoidance = config.BerserkAvoidance;
            WalkbackFile = config.WalkbackFile;

            var area = PlayerConfig.Profile.Training.Areas.Find(a => a.IsActive);
            if (area != null)
            {
                X = area.X;
                Y = area.Y;
                Z = area.Z;
                Region = area.Region;
                Radius = area.Radius;
            }
            _loading = false;
        });
    }

    private float _x;
    public float X
    {
        get => _x;
        set { _x = value; Notify(nameof(X)); ApplyArea(); }
    }

    private float _y;
    public float Y
    {
        get => _y;
        set { _y = value; Notify(nameof(Y)); ApplyArea(); }
    }

    private float _z;
    public float Z
    {
        get => _z;
        set { _z = value; Notify(nameof(Z)); ApplyArea(); }
    }

    private ushort _region;
    public ushort Region
    {
        get => _region;
        set { _region = value; Notify(nameof(Region)); ApplyArea(); }
    }

    private int _radius = 50;
    public int Radius
    {
        get => _radius;
        set
        {
            _radius = value;
            Notify(nameof(Radius));
            if (!_loading)
            {
                var area = EnsureArea();
                area.Radius = value;
                Save();
            }
        }
    }

    private string _walkbackFile;
    public string WalkbackFile
    {
        get => _walkbackFile;
        set
        {
            _walkbackFile = value;
            Notify(nameof(WalkbackFile));
            if (!_loading)
            {
                PlayerConfig.Profile.Training.WalkbackFile = value ?? string.Empty;
                Save();
            }
        }
    }

    private bool _attackWeakerFirst;
    public bool AttackWeakerFirst
    {
        get => _attackWeakerFirst;
        set { Set(ref _attackWeakerFirst, value, nameof(AttackWeakerFirst), c => c.AttackWeakerFirst = value); }
    }

    private bool _dontFollowMobs;
    public bool DontFollowMobs
    {
        get => _dontFollowMobs;
        set { Set(ref _dontFollowMobs, value, nameof(DontFollowMobs), c => c.DontFollowMobs = value); }
    }

    private bool _ignoreDimensionPillar;
    public bool IgnoreDimensionPillar
    {
        get => _ignoreDimensionPillar;
        set { Set(ref _ignoreDimensionPillar, value, nameof(IgnoreDimensionPillar), c => c.IgnoreDimensionPillar = value); }
    }

    private bool _returnToCenter;
    public bool ReturnToCenter
    {
        get => _returnToCenter;
        set
        {
            Set(ref _returnToCenter, value, nameof(ReturnToCenter), c => c.ReturnToCenter = value);
            if (!_loading && value)
                WalkAround = false;
        }
    }

    private bool _walkAround;
    public bool WalkAround
    {
        get => _walkAround;
        set
        {
            Set(ref _walkAround, value, nameof(WalkAround), c => c.WalkAround = value);
            if (!_loading && value)
                ReturnToCenter = false;
        }
    }

    private bool _castBuffs;
    public bool CastBuffs
    {
        get => _castBuffs;
        set { Set(ref _castBuffs, value, nameof(CastBuffs), c => c.CastBuffs = value); }
    }

    private bool _useMount;
    public bool UseMount
    {
        get => _useMount;
        set { Set(ref _useMount, value, nameof(UseMount), c => c.UseMount = value); }
    }

    private bool _useSpeedDrug;
    public bool UseSpeedDrug
    {
        get => _useSpeedDrug;
        set { Set(ref _useSpeedDrug, value, nameof(UseSpeedDrug), c => c.UseSpeedDrug = value); }
    }

    private bool _useReverseScroll;
    public bool UseReverseScroll
    {
        get => _useReverseScroll;
        set { Set(ref _useReverseScroll, value, nameof(UseReverseScroll), c => c.UseReverseScroll = value); }
    }

    private bool _berserkWhenFull;
    public bool BerserkWhenFull
    {
        get => _berserkWhenFull;
        set { Set(ref _berserkWhenFull, value, nameof(BerserkWhenFull), c => c.BerserkWhenFull = value); }
    }

    private bool _berserkOnMonsterRarity;
    public bool BerserkOnMonsterRarity
    {
        get => _berserkOnMonsterRarity;
        set { Set(ref _berserkOnMonsterRarity, value, nameof(BerserkOnMonsterRarity), c => c.BerserkOnMonsterRarity = value); }
    }

    private bool _berserkOnMonsterAmount;
    public bool BerserkOnMonsterAmount
    {
        get => _berserkOnMonsterAmount;
        set { Set(ref _berserkOnMonsterAmount, value, nameof(BerserkOnMonsterAmount), c => c.BerserkOnMonsterAmount = value); }
    }

    private int _minBerserkMonsterAmount;
    public int MinBerserkMonsterAmount
    {
        get => _minBerserkMonsterAmount;
        set
        {
            _minBerserkMonsterAmount = value;
            Notify(nameof(MinBerserkMonsterAmount));
            if (!_loading)
            {
                PlayerConfig.Profile.Training.MinBerserkMonsterAmount = (byte)Math.Clamp(value, 0, 255);
                Save();
            }
        }
    }

    private bool _berserkAvoidance;
    public bool BerserkAvoidance
    {
        get => _berserkAvoidance;
        set { Set(ref _berserkAvoidance, value, nameof(BerserkAvoidance), c => c.BerserkAvoidance = value); }
    }

    public void GetCurrentArea()
    {
        if (Game.Player == null)
            return;

        var pos = Game.Player.Position;
        X = pos.XOffset;
        Y = pos.YOffset;
        Z = pos.ZOffset;
        Region = pos.Region.Id;
    }

    public void ApplyArea()
    {
        if (_loading)
            return;

        var area = EnsureArea();
        area.X = X;
        area.Y = Y;
        area.Z = Z;
        area.Region = Region;
        area.Radius = Radius;
        Save();
    }

    private TrainingAreaConfig EnsureArea()
    {
        var area = PlayerConfig.Profile.Training.Areas.Find(a => a.IsActive);
        if (area == null)
        {
            area = new TrainingAreaConfig { Name = "Modern Area", IsActive = true };
            PlayerConfig.Profile.Training.Areas.Add(area);
        }
        return area;
    }

    private void Set(
        ref bool field,
        bool value,
        string name,
        Action<TrainingConfig> apply
    )
    {
        field = value;
        Notify(name);
        if (_loading)
            return;
        apply(PlayerConfig.Profile.Training);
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
