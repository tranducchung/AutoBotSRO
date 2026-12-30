using System;
using System.Collections.Generic;
using System.Linq;
using RSBot.Core.Network;

namespace RSBot.Core.Objects;

/// <summary>
///     The Character's Invetory with EquippedPart and NormalPart.
/// </summary>
public class CharacterInventory : InventoryItemCollection
{
    private readonly object _sortGate = new();
    private bool _exclusiveWorkflow;
    private int _sortGeneration;

    /// <summary>
    ///     Minimum slot of NormalPart.
    /// </summary>
    public static byte NORMAL_PART_MIN_SLOT
    {
        get
        {
            return (
                Game.ClientType == GameClientType.Global
                || Game.ClientType == GameClientType.Korean
                || Game.ClientType == GameClientType.VTC_Game
                || Game.ClientType == GameClientType.RuSro
                || Game.ClientType == GameClientType.Turkey
                || Game.ClientType == GameClientType.Taiwan
                || Game.ClientType == GameClientType.Japanese
            )
                ? (byte)17 //4 slots for relics
                : (byte)13;
        }
    }

    /// <summary>
    ///     The constructor.
    /// </summary>
    /// <param name="size">The size.</param>
    public CharacterInventory(Packet packet)
        : base(packet) { }

    /// <summary>
    ///     Gets the size of NormalPart.
    /// </summary>
    public byte NormalPartSize => (byte)(Capacity - NORMAL_PART_MIN_SLOT);

    /// <summary>
    ///     Gets a value indicating whether the NormalPart is full.
    /// </summary>
    /// <value>
    ///     <c>true</c> if the NormalPart is full; otherwise, <c>false</c>.
    /// </value>
    public override bool Full => GetNormalPartItems().Count >= NormalPartSize;

    /// <summary>
    ///     Gets a value indicating whether this instance is sorting.
    /// </summary>
    /// <value>
    ///     <c>true</c> if this instance is sorting; otherwise, <c>false</c>.
    /// </value>
    public bool IsSorting { get; private set; }

    public bool TryGetSortGeneration(out int generation)
    {
        lock (_sortGate)
        {
            generation = _sortGeneration;
            return !_exclusiveWorkflow;
        }
    }

    public bool TryBeginExclusiveWorkflow()
    {
        lock (_sortGate)
        {
            if (_exclusiveWorkflow || IsSorting)
                return false;

            _sortGeneration++;
            _exclusiveWorkflow = true;
            return true;
        }
    }

    public void EndExclusiveWorkflow()
    {
        lock (_sortGate)
        {
            _sortGeneration++;
            _exclusiveWorkflow = false;
        }
    }

    /// <summary>
    ///     Gets the number of free slots in NormalPart inventory.
    /// </summary>
    public new byte FreeSlots => (byte)(NormalPartSize - GetNormalPartItems().Count);

    /// <summary>
    ///     Gets the first free slot number inside NormalPart.
    /// </summary>
    /// <returns>if found: the first free slot number; otherwise: 0</returns>
    public override byte GetFreeSlot()
    {
        for (var slot = NORMAL_PART_MIN_SLOT; slot < Capacity; slot++)
            if (GetItemAt(slot) == null)
                return slot;

        return 0;
    }

    /// <summary>
    ///     Gets items of EquippedPart, ordered by slot.
    /// </summary>
    /// <returns>If found: list of item(s), ordered by slot; otherwise empty list</returns>
    public ICollection<InventoryItem> GetEquippedPartItems()
    {
        return GetItems(item => item.Slot < NORMAL_PART_MIN_SLOT);
    }

    /// <summary>
    ///     Gets items of NormalPart, ordered by slot.
    /// </summary>
    /// <returns>If found: list of item(s), ordered by slot; otherwise empty list</returns>
    public ICollection<InventoryItem> GetNormalPartItems()
    {
        return GetItems(item => item.Slot >= NORMAL_PART_MIN_SLOT);
    }

    /// <summary>
    ///     Gets items of NormalPart, ordered by slot.
    /// </summary>
    /// <returns>If found: list of item(s), ordered by slot; otherwise empty list</returns>
    public ICollection<InventoryItem> GetNormalPartItems(Predicate<InventoryItem> predicate)
    {
        return GetItems(item => item.Slot >= NORMAL_PART_MIN_SLOT && predicate(item));
    }

    /// <summary>
    ///     Gets items of NormalPart by ItemId, ordered by slot.
    /// </summary>
    /// <param name="itemId">The identifier of item.</param>
    /// <returns>If found: list of item(s), ordered by slot; otherwise empty list</returns>
    public ICollection<InventoryItem> GetNormalPartItems(uint itemId)
    {
        return GetItems(item => item.Slot >= NORMAL_PART_MIN_SLOT && item.ItemId == itemId);
    }

    /// <summary>
    ///     Moves the item inside Character's Inventory.
    /// </summary>
    /// <param name="sourceSlot">The source slot.</param>
    /// <param name="destinationSlot">The destination slot.</param>
    /// <param name="amount">The amount.</param>
    /// <returns><c>true</c> if successfully moved; otherwise, <c>false</c>.</returns>
    public bool MoveItem(byte sourceSlot, byte destinationSlot, ushort amount = 0)
    {
        var itemAtSource = GetItemAt(sourceSlot);
        if (itemAtSource == null)
            return false;

        if (amount == 0)
            amount = itemAtSource.Amount;

        var packet = new Packet(0x7034);
        packet.WriteByte(0); //kinda flag
        packet.WriteByte(sourceSlot);
        packet.WriteByte(destinationSlot);
        packet.WriteUShort(amount);

        var asyncResult = new AwaitCallback(
            response =>
            {
                var result = response.ReadByte();
                if (result == 0x01)
                {
                    var operation = response.ReadByte();
                    if (operation != 0)
                        return AwaitCallbackResult.ConditionFailed;

                    var source = response.ReadByte();
                    var destination = response.ReadByte();
                    if (source == sourceSlot && destination == destinationSlot)
                        return AwaitCallbackResult.Success;
                }

                return AwaitCallbackResult.Fail;
            },
            0xB034
        );

        PacketManager.SendPacket(packet, PacketDestination.Server, asyncResult);
        asyncResult.AwaitResponse(500);

        return asyncResult.IsCompleted;
    }

    public void Sort() => TrySort(false, null, null);

    public bool SortScheduled(int generation) => TrySort(false, null, generation);

    public bool SortForExclusiveWorkflow(Func<bool> stopRequested) => TrySort(true, stopRequested, null);

    private bool TrySort(bool exclusiveWorkflow, Func<bool> stopRequested, int? generation)
    {
        lock (_sortGate)
        {
            var player = Game.Player;
            if (IsSorting || _exclusiveWorkflow != exclusiveWorkflow || (generation.HasValue && generation.Value != _sortGeneration)
                || player?.Inventory != this || player.InAction)
                return false;

            IsSorting = true;
        }

        try
        {
            Log.Debug("Sorting the character inventory...");
            const int maxIterations = 10;
            var iterations = 0;
            var blacklistedItems = new List<uint>(4);
            var firstSlot = NORMAL_PART_MIN_SLOT;

            for (var iIteration = 0; iIteration < maxIterations; iIteration++)
            {
                if (stopRequested?.Invoke() == true || Game.Player?.Inventory != this)
                    return false;

                iterations++;
                var itemsToStackGroups = this.Where(i =>
                        i.Slot >= firstSlot
                        && i.Record.IsStackable
                        && i.Record.MaxStack > i.Amount
                        && !blacklistedItems.Contains(i.ItemId)
                    )
                    .GroupBy(i => i.ItemId);

                if (!itemsToStackGroups.Any())
                    break;

                var itemsToStack = itemsToStackGroups.FirstOrDefault(g => g.Count() >= 2)?.OrderBy(i => i.Slot).ToList();
                if (itemsToStack == null)
                    break;

                var source = itemsToStack.FirstOrDefault();
                if (source == null)
                    continue;

                var destination = itemsToStack.FirstOrDefault(i => i.Record.ID == source.ItemId && i.Slot != source.Slot);
                if (destination == null)
                    continue;

                var amount = destination.Record.MaxStack - destination.Amount;
                var actualAmount = source.Amount > amount ? amount : source.Amount;
                if (!MoveItem(source.Slot, destination.Slot, (ushort)actualAmount))
                    blacklistedItems.Add(source.ItemId);
            }

            if (!SortNormalPartByItemTypeAndName(firstSlot, stopRequested))
                return false;

            Log.Debug($"Sorting finished after {iterations}/{maxIterations}");
            return true;
        }
        finally
        {
            lock (_sortGate)
                IsSorting = false;
        }
    }

    private bool SortNormalPartByItemTypeAndName(int firstSlot, Func<bool> stopRequested)
    {
        var orderedItems = GetNormalPartItems()
            .OrderBy(item => item.Record.TypeID1)
            .ThenBy(item => item.Record.TypeID2)
            .ThenBy(item => item.Record.TypeID3)
            .ThenBy(item => item.Record.TypeID4)
            .ThenBy(item => item.Record.GetRealName(), StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(item => item.ItemId)
            .ThenByDescending(item => item.Amount)
            .ToList();

        var destinationSlot = firstSlot;
        foreach (var item in orderedItems)
        {
            if (stopRequested?.Invoke() == true || Game.Player?.Inventory != this)
                return false;

            if (item.Slot != destinationSlot && !MoveItem(item.Slot, (byte)destinationSlot, item.Amount))
                Log.Warn($"Could not move [{item.Record.GetRealName()}] from inventory slot {item.Slot} to slot {destinationSlot} while sorting.");

            destinationSlot++;
        }

        return true;
    }
}
