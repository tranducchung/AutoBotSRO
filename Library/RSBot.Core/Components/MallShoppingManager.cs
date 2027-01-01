using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using RSBot.Core.Client.ReferenceObjects;
using RSBot.Core.Network;
using RSBot.Core.Objects;
using RSBot.Core.Objects.Inventory;

namespace RSBot.Core.Components;

public static class MallShoppingManager
{
    private const int MaxPurchaseBatchSize = 5;
    private const string FemaleNasrunPackageCode = "PACKAGE_ITEM_MALL_AVATAR_W_NASRUN";
    private const string MaleNasrunPackageCode = "PACKAGE_ITEM_MALL_AVATAR_M_NASRUN";
    private const string FemaleNasrunItemCode = "ITEM_MALL_AVATAR_W_NASRUN";
    private const string MaleNasrunItemCode = "ITEM_MALL_AVATAR_M_NASRUN";
    private static readonly ConcurrentDictionary<string, CapturedMallRequest> _capturedRequests = new(StringComparer.OrdinalIgnoreCase);
    private static readonly object _purchaseLock = new();
    private static int _purchaseInProgress;
    private static int _restockInProgress;
    private static int _inventorySortScheduled;

    public static bool PurchaseInProgress => Volatile.Read(ref _purchaseInProgress) != 0;

    public static void ObserveClientPurchase(string itemCodeName, uint itemField, bool encrypted, bool massive)
    {
        if (!string.IsNullOrWhiteSpace(itemCodeName))
            _capturedRequests[itemCodeName] = new CapturedMallRequest(itemField, encrypted, massive);
    }

    public static bool RestockTargetItems(
        Func<bool> stopRequested = null,
        byte? nasrunAvatarSlotToRestore = null,
        string nasrunItemCodeNameToRestore = null,
        bool sortAfterRestock = true
    )
    {
        if (Game.Player == null)
        {
            Log.Warn("F10 restock was not started: no character is connected.");
            return false;
        }

        Interlocked.Increment(ref _restockInProgress);
        var restockSucceeded = false;
        try
        {
            lock (_purchaseLock)
            {
                if (stopRequested?.Invoke() == true)
                {
                    Log.Notify("F10 restock cancelled before starting.");
                    return false;
                }

                var hasPacheonMastery = Game.Player.Skills?.Masteries?.Any(mastery =>
                    mastery.Level > 0 && mastery.Record?.NameCode == "UIIT_STT_MASTERY_PACHEON"
                ) == true;
                if (!hasPacheonMastery)
                    Log.Notify("F10 quiver restock skipped: the character does not have the Pacheon (Phá Thiên) mastery.");

                restockSucceeded = EnsureGoldTimeActive(stopRequested)
                    && (nasrunAvatarSlotToRestore == null
                        || RestockNasrun(nasrunItemCodeNameToRestore, nasrunAvatarSlotToRestore.Value, stopRequested))
                    && EnsureTargetItem("PACKAGE_ITEM_MALL_REPAIR_HAMMER", 150, stopRequested: stopRequested)
                    && (!hasPacheonMastery || EnsureTargetItem("PACKAGE_ITEM_MALL_QUIVER", 200000, stopRequested: stopRequested))
                    && EnsureTargetItem("PACKAGE_ITEM_MALL_HP_SUPERSET_5_BAG", 70000, 10000, stopRequested)
                    && EnsureTargetItem("PACKAGE_ITEM_MALL_MP_SUPERSET_5_BAG", 100000, 10000, stopRequested);
            }

            return restockSucceeded;
        }
        finally
        {
            Interlocked.Decrement(ref _restockInProgress);
            if (restockSucceeded && sortAfterRestock)
                ScheduleInventorySort();
        }
    }

    public static bool UnequipNasrunForSale(
        int additionalRequiredInventorySlots,
        Func<bool> stopRequested,
        out byte? avatarSlot,
        out string itemCodeName
    )
    {
        avatarSlot = null;
        itemCodeName = null;

        var player = Game.Player;
        if (player == null)
        {
            Log.Warn("Cannot unequip Nasrun because no character is connected.");
            return false;
        }

        var nasrunCodeName = GetNasrunItemCode(player);
        if (nasrunCodeName == null)
        {
            var hasNasrun = player.Avatars?.Any(item =>
                item?.Record?.CodeName is FemaleNasrunItemCode or MaleNasrunItemCode
            ) == true;
            if (hasNasrun)
            {
                Log.Warn("Cannot sell or restore Nasrun because the character gender could not be determined.");
                return false;
            }

            return true;
        }

        if (player.Avatars == null || player.Inventory == null)
        {
            Log.Warn("Cannot unequip Nasrun because the avatar or character inventory is unavailable.");
            return false;
        }

        var nasrun = player.Avatars.GetItems(item =>
            item?.Record != null
            && string.Equals(item.Record.CodeName, nasrunCodeName, StringComparison.OrdinalIgnoreCase)
        ).OrderBy(item => item.Slot).FirstOrDefault();
        if (nasrun == null)
        {
            Log.Notify($"No equipped [{nasrunCodeName}] was found; skipping Nasrun sale and repurchase.");
            return true;
        }

        if (stopRequested?.Invoke() == true)
        {
            Log.Notify("Nasrun unequip cancelled before moving the item.");
            return false;
        }

        var requiredSlots = Math.Max(0, additionalRequiredInventorySlots) + 1;
        if (player.Inventory.FreeSlots < requiredSlots)
        {
            Log.Warn($"Cannot unequip [{nasrunCodeName}] before selling: need {requiredSlots} free character inventory slot(s) for Nasrun and transferred potions.");
            return false;
        }

        var inventorySlot = player.Inventory.GetFreeSlot();
        if (inventorySlot == 0)
        {
            Log.Warn($"Cannot unequip [{nasrunCodeName}]: no free character inventory slot was found.");
            return false;
        }

        var originalAvatarSlot = nasrun.Slot;
        if (!MoveAvatarItem(nasrun, inventorySlot, InventoryOperation.SP_MOVE_ITEM_AVATAR_PC, stopRequested))
        {
            Log.Warn($"Could not remove [{nasrunCodeName}] from avatar slot {originalAvatarSlot}; the workflow was cancelled.");
            return false;
        }

        avatarSlot = originalAvatarSlot;
        itemCodeName = nasrunCodeName;
        Log.Notify($"Unequipped [{nasrunCodeName}] from avatar slot {avatarSlot}; it will be sold and restored from F10 after storage.");
        return true;
    }

    private static string GetNasrunItemCode(Player player, string fallbackItemCodeName = null)
    {
        if (player?.Gender == ObjectGender.Female)
            return FemaleNasrunItemCode;

        if (player?.Gender == ObjectGender.Male)
            return MaleNasrunItemCode;

        var equippedCodeName = player?.Avatars?.GetItems(item =>
            item?.Record?.CodeName is FemaleNasrunItemCode or MaleNasrunItemCode
        ).FirstOrDefault()?.Record?.CodeName;

        if (equippedCodeName != null)
            return equippedCodeName;

        return fallbackItemCodeName is FemaleNasrunItemCode or MaleNasrunItemCode
            ? fallbackItemCodeName
            : null;
    }

    private static string GetNasrunPackageCode(string itemCodeName)
    {
        return itemCodeName switch
        {
            FemaleNasrunItemCode => FemaleNasrunPackageCode,
            MaleNasrunItemCode => MaleNasrunPackageCode,
            _ => null,
        };
    }

    private static bool RestockNasrun(string itemCodeName, byte avatarSlot, Func<bool> stopRequested)
    {
        var player = Game.Player;
        if (player == null || player.Inventory == null || player.Avatars == null)
        {
            Log.Warn("Cannot restore Nasrun after F10 restock because the character inventory is unavailable.");
            return false;
        }

        var expectedCodeName = GetNasrunItemCode(player, itemCodeName);
        if (expectedCodeName == null || !string.Equals(itemCodeName, expectedCodeName, StringComparison.OrdinalIgnoreCase))
        {
            Log.Warn("Nasrun restore was stopped because the stored item code does not match the character gender.");
            return false;
        }

        if (stopRequested?.Invoke() == true)
        {
            Log.Notify("Nasrun restore cancelled before checking F10.");
            return false;
        }

        var equippedNasrun = player.Avatars.GetItems(item =>
            item?.Record != null
            && string.Equals(item.Record.CodeName, expectedCodeName, StringComparison.OrdinalIgnoreCase)
        ).FirstOrDefault();
        if (equippedNasrun != null)
        {
            Log.Notify($"[{expectedCodeName}] is already equipped in avatar slot {equippedNasrun.Slot}; no duplicate purchase is needed.");
            return true;
        }

        if (player.Avatars.GetItemAt(avatarSlot) != null)
        {
            Log.Warn($"Cannot restore [{expectedCodeName}] because avatar slot {avatarSlot} is occupied by another item.");
            return false;
        }

        var inventoryNasrun = player.Inventory.GetItems(item =>
            item?.Record != null
            && string.Equals(item.Record.CodeName, expectedCodeName, StringComparison.OrdinalIgnoreCase)
        ).OrderBy(item => item.Slot).FirstOrDefault();
        if (inventoryNasrun == null)
        {
            var packageCodeName = GetNasrunPackageCode(expectedCodeName);
            if (packageCodeName == null)
            {
                Log.Warn("Nasrun restore was stopped because no matching mall package code was found.");
                return false;
            }

            Log.Notify($"Buying [{packageCodeName}] from F10 to restore the character's Nasrun.");
            if (!BuyItemCore(packageCodeName, 1, stopRequested))
                return false;

            if (Game.Player != player)
            {
                Log.Warn("Nasrun purchase completed, but the character changed or disconnected before equip.");
                return false;
            }

            equippedNasrun = player.Avatars.GetItems(item =>
                item?.Record != null
                && string.Equals(item.Record.CodeName, expectedCodeName, StringComparison.OrdinalIgnoreCase)
            ).FirstOrDefault();
            if (equippedNasrun != null)
            {
                Log.Notify($"F10 purchase equipped [{expectedCodeName}] automatically.");
                return true;
            }

            inventoryNasrun = player.Inventory.GetItems(item =>
                item?.Record != null
                && string.Equals(item.Record.CodeName, expectedCodeName, StringComparison.OrdinalIgnoreCase)
            ).OrderBy(item => item.Slot).FirstOrDefault();
            if (inventoryNasrun == null)
            {
                Log.Warn($"F10 confirmed the purchase, but [{expectedCodeName}] was not found in character inventory.");
                return false;
            }
        }

        if (!ActivateNasrun(player, inventoryNasrun, stopRequested))
            return false;

        if (!MoveAvatarItem(inventoryNasrun, avatarSlot, InventoryOperation.SP_MOVE_ITEM_PC_AVATAR, stopRequested))
        {
            Log.Warn($"Could not equip [{expectedCodeName}] into avatar slot {avatarSlot}.");
            return false;
        }

        Log.Notify($"Restored [{expectedCodeName}] to avatar slot {avatarSlot}.");
        return true;
    }

    private static bool ActivateNasrun(Player player, InventoryItem item, Func<bool> stopRequested)
    {
        if (stopRequested?.Invoke() == true)
        {
            Log.Notify("Nasrun activation cancelled before sending the request.");
            return false;
        }

        var slot = item.Slot;
        if (Game.Player != player || player.Inventory.GetItemAt(slot) != item || item.Record == null)
        {
            Log.Warn("Cannot activate Nasrun because the character or inventory item changed.");
            return false;
        }

        var packet = new Packet(0x704C);
        packet.WriteByte(slot);
        if (Game.ClientType > GameClientType.Vietnam)
            packet.WriteInt(item.Record.Tid);
        else
            packet.WriteUShort(item.Record.Tid);

        var callback = new AwaitCallback(response =>
        {
            var body = response.GetBytes();
            if (body.Length == 0)
                return AwaitCallbackResult.Fail;
            if (body[0] != 0x01)
            {
                if (body.Length >= 3)
                    Log.Warn($"Nasrun activation was rejected by the server: error=0x{BitConverter.ToUInt16(body, 1):X4}.");
                else
                    Log.Warn("Nasrun activation was rejected by the server with an incomplete response.");
                return AwaitCallbackResult.Fail;
            }
            if (body.Length < 4)
                return AwaitCallbackResult.Fail;
            return body[1] == slot ? AwaitCallbackResult.Success : AwaitCallbackResult.ConditionFailed;
        }, 0xB04C);

        Log.Notify($"Activating [{item.Record.CodeName}] in inventory slot {slot} before equipping it.");
        PacketManager.SendPacket(packet, PacketDestination.Server, callback);
        callback.AwaitResponse(5000);
        if (!callback.IsCompleted)
        {
            Log.Warn("Nasrun activation was not confirmed; the item was not equipped. Check its status in game before retrying.");
            return false;
        }

        if (Game.Player != player || player.Inventory.GetItemAt(slot) != item)
        {
            Log.Warn("Nasrun activation was confirmed, but the character or inventory item changed before equip.");
            return false;
        }

        Log.Notify($"Nasrun activation confirmed for inventory slot {slot}.");
        return true;
    }

    private static bool MoveAvatarItem(
        InventoryItem item,
        byte destinationSlot,
        InventoryOperation operation,
        Func<bool> stopRequested
    )
    {
        var player = Game.Player;
        var movingToAvatar = operation == InventoryOperation.SP_MOVE_ITEM_PC_AVATAR;
        var sourceInventory = movingToAvatar ? player?.Inventory : player?.Avatars;
        var destinationInventory = movingToAvatar ? player?.Avatars : player?.Inventory;
        var sourceSlot = item?.Slot ?? 0;
        if (player == null || item == null || sourceInventory == null || destinationInventory == null)
        {
            Log.Warn("Avatar item transfer was not sent because the character or source item is unavailable.");
            return false;
        }

        if (stopRequested?.Invoke() == true)
        {
            Log.Notify("Avatar item transfer cancelled before sending the move request.");
            return false;
        }

        if (destinationInventory.GetItemAt(destinationSlot) != null)
        {
            Log.Warn($"Avatar item transfer was not sent because destination slot {destinationSlot} is occupied.");
            return false;
        }

        var packet = new Packet(0x7034);
        packet.WriteByte((byte)operation);
        packet.WriteByte(sourceSlot);
        packet.WriteByte(destinationSlot);
        packet.WriteUShort(item.Amount);

        var callback = new AwaitCallback(
            response =>
            {
                if (response.ReadByte() != 0x01)
                    return AwaitCallbackResult.Fail;

                if (response.ReadByte() != (byte)operation)
                    return AwaitCallbackResult.ConditionFailed;

                return response.ReadByte() == sourceSlot && response.ReadByte() == destinationSlot
                    ? AwaitCallbackResult.Success
                    : AwaitCallbackResult.ConditionFailed;
            },
            0xB034
        );

        PacketManager.SendPacket(packet, PacketDestination.Server, callback);
        callback.AwaitResponse(5000);
        if (!callback.IsCompleted)
        {
            Log.Warn($"Avatar item transfer failed or was not confirmed: operation={operation}, source={sourceSlot}, destination={destinationSlot}.");
            return false;
        }

        var expectedId = item.ItemId;
        var deadline = DateTime.UtcNow.AddSeconds(2);
        while (DateTime.UtcNow < deadline)
        {
            if (sourceInventory.GetItemAt(sourceSlot) == null && destinationInventory.GetItemAt(destinationSlot)?.ItemId == expectedId)
                return true;

            Thread.Sleep(50);
        }

        Log.Warn($"Avatar item transfer was acknowledged, but inventory state did not confirm item {expectedId} at destination slot {destinationSlot}.");
        return false;
    }

    private const string GoldTimePackageCode = "PACKAGE_ITEM_MALL_PREMIUM_VIETNAM_GOLDTIME_PLUS";

    public static bool IsItemBuffActive(string packageCode)
    {
        var skillId = GetItemBuffSkillId(packageCode);
        return skillId != 0 && Game.Player?.State?.ActiveBuffs.Any(buff => buff.Id == skillId) == true;
    }

    private static uint GetItemBuffSkillId(string packageCode)
    {
        return string.Equals(packageCode, GoldTimePackageCode, StringComparison.OrdinalIgnoreCase) ? 31104u : 0u;
    }

    public static bool EnsureGoldTimeActive(Func<bool> stopRequested)
    {
        if (IsItemBuffActive(GoldTimePackageCode))
        {
            Log.Notify($"[{GoldTimePackageCode}] is already active; no purchase needed.");
            return true;
        }

        if (stopRequested?.Invoke() == true)
        {
            Log.Notify("F10 restock cancelled before activating the Gold time item.");
            return false;
        }

        if (!EnsureTargetItem(GoldTimePackageCode, 1, 1, stopRequested))
            return false;

        var owned = FindOwnedPackageItem(GoldTimePackageCode);
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (owned == null && DateTime.UtcNow < deadline)
        {
            Thread.Sleep(100);
            owned = FindOwnedPackageItem(GoldTimePackageCode);
        }

        if (owned == null)
        {
            Log.Warn($"F10 restock stopped: [{GoldTimePackageCode}] was not found in inventory after purchase.");
            return false;
        }

        Log.Notify($"Using [{GoldTimePackageCode}] from inventory slot {owned.Slot} to activate Gold time.");
        if (!owned.Use())
            Log.Warn($"Using [{GoldTimePackageCode}] was not confirmed by the server; checking the buff.");

        deadline = DateTime.UtcNow.AddSeconds(3);
        while (!IsItemBuffActive(GoldTimePackageCode) && DateTime.UtcNow < deadline)
            Thread.Sleep(100);

        if (!IsItemBuffActive(GoldTimePackageCode))
            Log.Warn($"[{GoldTimePackageCode}] is still not active after use; continuing restock.");

        return true;
    }

    private static InventoryItem FindOwnedPackageItem(string packageCode)
    {
        var selected = FindCatalogItems(packageCode).FirstOrDefault();
        var item = selected == null ? null : Game.ReferenceManager.GetRefItem(selected.Package.RefItemCodeName);
        var inventory = Game.Player?.Inventory;
        if (item == null || inventory == null)
            return null;

        return inventory.FirstOrDefault(inventoryItem => inventoryItem != null && inventoryItem.ItemId == item.ID);
    }

    public static bool EnsureWildpigScrollAndUse(Func<bool> stopRequested)
    {
        const string wildpigPackageCode = "PACKAGE_ITEM_COS_C_WILDPIG_SCROLL";
        if (!EnsureTargetItem(wildpigPackageCode, 10, 1, stopRequested))
            return false;

        return UseOwnedTargetItem(wildpigPackageCode, stopRequested);
    }

    private static bool UseOwnedTargetItem(string packageCode, Func<bool> stopRequested)
    {
        if (stopRequested?.Invoke() == true)
        {
            Log.Notify($"F10 restock cancelled before using [{packageCode}].");
            return false;
        }

        var selected = FindCatalogItems(packageCode).FirstOrDefault();
        var item = selected == null ? null : Game.ReferenceManager.GetRefItem(selected.Package.RefItemCodeName);
        var inventory = Game.Player?.Inventory;
        if (item == null || inventory == null)
            return true;

        var owned = inventory.FirstOrDefault(inventoryItem => inventoryItem != null && inventoryItem.ItemId == item.ID);
        if (owned == null)
            return true;

        Log.Notify($"Found [{packageCode}] in inventory slot {owned.Slot}; using it before restock.");
        if (!owned.Use())
            Log.Warn($"Using [{packageCode}] was not confirmed by the server; continuing restock.");

        return true;
    }

    private static bool EnsureTargetItem(
        string packageCode,
        long targetAmount,
        int? packageSizeOverride = null,
        Func<bool> stopRequested = null
    )
    {
        if (stopRequested?.Invoke() == true)
        {
            Log.Notify($"F10 restock cancelled before checking [{packageCode}].");
            return false;
        }

        var selected = FindCatalogItems(packageCode)
            .GroupBy(match => match.Package.RefPackageItemCodeName, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .SingleOrDefault();
        if (selected == null)
        {
            Log.Warn($"F10 restock stopped: [{packageCode}] was not found in the loaded mall reference data.");
            return false;
        }

        var item = Game.ReferenceManager.GetRefItem(selected.Package.RefItemCodeName);
        if (item == null)
        {
            Log.Warn($"F10 restock stopped: item reference [{selected.Package.RefItemCodeName}] for [{packageCode}] is missing.");
            return false;
        }

        var inventory = Game.Player?.Inventory;
        if (inventory == null)
        {
            Log.Warn($"F10 restock stopped while checking [{packageCode}]: inventory is unavailable.");
            return false;
        }

        var currentAmount = inventory
            .Where(inventoryItem => inventoryItem != null && inventoryItem.ItemId == item.ID)
            .Sum(inventoryItem => (long)inventoryItem.Amount);
        Log.Notify($"Checking F10 item [{packageCode}]: current {currentAmount:#,0}, target {targetAmount:#,0}.");
        if (currentAmount >= targetAmount)
        {
            Log.Notify($"F10 item [{packageCode}] already meets its target; no purchase needed.");
            return true;
        }

        var packageSize = packageSizeOverride ?? selected.Package.Data;
        if (packageSize <= 0)
        {
            Log.Warn($"F10 restock stopped: package size for [{packageCode}] is zero in the reference data.");
            return false;
        }

        var missingAmount = targetAmount - currentAmount;
        var packageQuantity = (missingAmount + packageSize - 1) / packageSize;
        if (packageQuantity > ushort.MaxValue)
        {
            Log.Warn($"F10 restock stopped: [{packageCode}] requires {packageQuantity:#,0} packages, above the supported maximum.");
            return false;
        }

        var resultingAmount = currentAmount + packageQuantity * packageSize;
        Log.Notify($"Buying {packageQuantity:#,0} F10 package(s) of [{packageCode}] ({packageSize:#,0} items/package) to reach at least {targetAmount:#,0}; expected total {resultingAmount:#,0}.");
        return BuyItemCore(packageCode, (int)packageQuantity, stopRequested);
    }

    public static bool BuyItem(string itemNameOrCode, int quantity) => BuyItemCore(itemNameOrCode, quantity, null);

    private static bool BuyItemCore(string itemNameOrCode, int quantity, Func<bool> stopRequested)
    {
        if (string.IsNullOrWhiteSpace(itemNameOrCode))
        {
            Log.Warn("F10 purchase was not sent: specify an item name or package item code.");
            return false;
        }

        if (quantity < 1 || quantity > ushort.MaxValue)
        {
            Log.Warn($"F10 purchase was not sent for [{itemNameOrCode}]: quantity must be between 1 and {ushort.MaxValue}.");
            return false;
        }

        if (Game.Player == null)
        {
            Log.Warn("F10 purchase was not sent: no character is connected.");
            return false;
        }

        var matches = FindCatalogItems(itemNameOrCode);
        var uniqueItems = matches
            .GroupBy(match => match.Package.RefPackageItemCodeName, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .ToList();

        if (uniqueItems.Count == 0)
        {
            Log.Warn($"F10 purchase was not sent: [{itemNameOrCode}] was not found in the loaded mall reference data.");
            return false;
        }

        if (uniqueItems.Count > 1)
        {
            Log.Warn($"F10 purchase was not sent: [{itemNameOrCode}] matches multiple mall items; use an exact package item code.");
            return false;
        }

        var selected = uniqueItems[0];
        var packageCode = selected.Package.RefPackageItemCodeName;
        if (!TryGetRequestFields(packageCode, out var capturedRequest))
        {
            Log.Warn(
                $"F10 purchase was not sent for [{packageCode}]: the client-specific request fields have not been captured. Buy this item once through F10 after starting RSBot, then retry."
            );
            return false;
        }

        var purchaseSucceeded = false;
        lock (_purchaseLock)
        {
            if (Game.Player == null)
            {
                Log.Warn("F10 purchase was not sent: the character disconnected before the request could be sent.");
                return false;
            }

            var remainingQuantity = quantity;
            var batchNumber = 0;
            var batchCount = (quantity + MaxPurchaseBatchSize - 1) / MaxPurchaseBatchSize;

            Interlocked.Exchange(ref _purchaseInProgress, 1);
            try
            {
                while (remainingQuantity > 0)
                {
                    if (stopRequested?.Invoke() == true)
                    {
                        Log.Notify($"F10 purchase cancelled for [{packageCode}]; {remainingQuantity:#,0} package(s) were not requested.");
                        return false;
                    }

                    batchNumber++;
                    var batchQuantity = Math.Min(remainingQuantity, MaxPurchaseBatchSize);
                    var packet = new Packet(0x7034, capturedRequest.Encrypted, capturedRequest.Massive);
                    packet.WriteByte(InventoryOperation.SP_BUY_CASH_ITEM);
                    packet.WriteUShort((ushort)selected.Group.Id);
                    packet.WriteByte((byte)selected.GroupIndex);
                    packet.WriteByte((byte)selected.TabIndex);
                    packet.WriteByte(selected.Good.SlotIndex);
                    packet.WriteString(packageCode);
                    packet.WriteUInt((uint)batchQuantity);
                    packet.WriteBytes(new byte[6]);
                    packet.WriteUInt(capturedRequest.ItemField);

                    var callback = new AwaitCallback(
                        response => MatchesPurchaseResponse(response, selected, (ushort)batchQuantity),
                        0xB034
                    );

                    Log.Notify(
                        $"Requesting F10 purchase batch {batchNumber}/{batchCount}: item={packageCode}, quantity={batchQuantity:#,0} of {quantity:#,0}, Gift Silk, encrypted={packet.Encrypted}, massive={packet.Massive}, group={selected.GroupIndex}, tab={selected.TabIndex}, slot={selected.Good.SlotIndex}, requestBody={BitConverter.ToString(packet.GetBytes())}."
                    );

                    PacketManager.SendPacket(packet, PacketDestination.Server, callback);
                    callback.AwaitResponse(10_000);

                    if (!callback.IsCompleted)
                    {
                        Log.Warn($"F10 purchase batch {batchNumber}/{batchCount} was not confirmed for [{packageCode}] x {batchQuantity:#,0}; remaining quantity {remainingQuantity:#,0} was not requested.");
                        return false;
                    }

                    Log.Notify($"F10 purchase batch {batchNumber}/{batchCount} confirmed: [{packageCode}] x {batchQuantity:#,0} added to inventory.");
                    remainingQuantity -= batchQuantity;
                }

                Log.Notify($"F10 purchase completed: [{packageCode}] x {quantity:#,0} added to inventory in {batchCount} batch(es).");
                purchaseSucceeded = true;
            }
            finally
            {
                Volatile.Write(ref _purchaseInProgress, 0);
            }
        }

        if (purchaseSucceeded && Volatile.Read(ref _restockInProgress) == 0)
            ScheduleInventorySort();

        return purchaseSucceeded;
    }

    private static void ScheduleInventorySort()
    {
        if (Interlocked.CompareExchange(ref _inventorySortScheduled, 1, 0) != 0)
            return;

        var player = Game.Player;
        var inventory = player?.Inventory;
        if (inventory == null)
        {
            Volatile.Write(ref _inventorySortScheduled, 0);
            Log.Warn("F10 purchase succeeded, but inventory sorting was skipped because the character disconnected.");
            return;
        }

        if (!inventory.TryGetSortGeneration(out var generation))
        {
            Volatile.Write(ref _inventorySortScheduled, 0);
            Log.Debug("F10 inventory sorting deferred to the active inventory workflow.");
            return;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                var deadline = DateTime.UtcNow.AddSeconds(15);
                while (Game.Player == player && (PurchaseInProgress || Volatile.Read(ref _restockInProgress) != 0 || player.InAction || player.Inventory.IsSorting))
                {
                    if (DateTime.UtcNow >= deadline)
                    {
                        Log.Warn("F10 purchase succeeded, but inventory sorting could not start because the character remained busy for 15 seconds.");
                        return;
                    }

                    await Task.Delay(100);
                }

                if (Game.Player != player || player.Inventory != inventory)
                {
                    Log.Warn("F10 purchase succeeded, but inventory sorting was skipped because the character changed or disconnected.");
                    return;
                }

                if (!inventory.SortScheduled(generation))
                    Log.Warn("F10 inventory sorting was skipped because the character became busy or an inventory workflow started.");
            }
            catch (Exception ex)
            {
                Log.Error($"Inventory sort after F10 purchase failed: {ex.Message}");
            }
            finally
            {
                Volatile.Write(ref _inventorySortScheduled, 0);
            }
        });
    }

    private static bool TryGetRequestFields(string packageCode, out CapturedMallRequest request)
    {
        if (string.Equals(packageCode, FemaleNasrunPackageCode, StringComparison.OrdinalIgnoreCase))
        {
            request = new CapturedMallRequest(0x921, false, false);
            return true;
        }

        if (string.Equals(packageCode, MaleNasrunPackageCode, StringComparison.OrdinalIgnoreCase))
        {
            request = new CapturedMallRequest(0x920, false, false);
            return true;
        }

        if (_capturedRequests.TryGetValue(packageCode, out request))
            return true;

        request = packageCode switch
        {
            "PACKAGE_ITEM_MALL_REPAIR_HAMMER" => new CapturedMallRequest(0x1FA, false, false),
            "PACKAGE_ITEM_MALL_QUIVER" => new CapturedMallRequest(0x897, false, false),
            "PACKAGE_ITEM_MALL_HP_SUPERSET_5_BAG" => new CapturedMallRequest(0, false, false),
            "PACKAGE_ITEM_MALL_MP_SUPERSET_5_BAG" => new CapturedMallRequest(0, false, false),
            "PACKAGE_ITEM_COS_C_WILDPIG_SCROLL" => new CapturedMallRequest(0x46A, false, false),
            "PACKAGE_ITEM_MALL_PREMIUM_VIETNAM_GOLDTIME_PLUS" => new CapturedMallRequest(0xA68, false, false),
            _ => null,
        };

        if (request != null)
            Log.Debug($"Using known F10 request fields for [{packageCode}] because no client purchase has been captured yet.");

        return request != null;
    }

    private static List<MallCatalogEntry> FindCatalogItems(string itemNameOrCode)
    {
        var result = new List<MallCatalogEntry>();
        var references = Game.ReferenceManager;
        foreach (var group in references.ShopGroups.Values)
        {
            if (group == null || group.Id < 0 || group.Id > ushort.MaxValue)
                continue;

            var shops = group.GetShops();
            for (var groupIndex = 0; groupIndex < shops.Count && groupIndex <= byte.MaxValue; groupIndex++)
            {
                var shop = shops[groupIndex];
                if (shop == null)
                    continue;

                var tabs = shop.GetTabs();
                for (var tabIndex = 0; tabIndex < tabs.Count && tabIndex <= byte.MaxValue; tabIndex++)
                {
                    var tab = tabs[tabIndex];
                    if (tab == null)
                        continue;

                    foreach (var good in tab.GetGoods())
                    {
                        if (good == null || !references.PackageItemScrap.TryGetValue(good.RefPackageItemCodeName, out var package))
                            continue;

                        var item = references.GetRefItem(package.RefItemCodeName);
                        if (!Matches(itemNameOrCode, package, item))
                            continue;

                        result.Add(new MallCatalogEntry(group, groupIndex, tabIndex, good, package));
                    }
                }
            }
        }

        return result;
    }

    private static bool Matches(string itemNameOrCode, RefPackageItemScrap package, RefObjItem item)
    {
        if (string.Equals(itemNameOrCode, package.RefPackageItemCodeName, StringComparison.OrdinalIgnoreCase))
            return true;

        if (string.Equals(itemNameOrCode, package.RefItemCodeName, StringComparison.OrdinalIgnoreCase))
            return true;

        return item != null && string.Equals(itemNameOrCode, item.GetRealName(), StringComparison.OrdinalIgnoreCase);
    }

    private static AwaitCallbackResult MatchesPurchaseResponse(Packet packet, MallCatalogEntry selected, ushort expectedQuantity)
    {
        var payload = packet.GetBytes();
        if (payload.Length < 2 || payload[0] != 0x01 || payload[1] != (byte)InventoryOperation.SP_BUY_CASH_ITEM)
            return AwaitCallbackResult.ConditionFailed;

        if (payload.Length < 8)
            return AwaitCallbackResult.Fail;

        var groupId = BitConverter.ToUInt16(payload, 2);
        if (
            groupId != selected.Group.Id
            || payload[4] != selected.GroupIndex
            || payload[5] != selected.TabIndex
            || payload[6] != selected.Good.SlotIndex
        )
            return AwaitCallbackResult.ConditionFailed;

        var itemCount = payload[7];
        var quantityOffset = 8 + itemCount;
        if (quantityOffset + sizeof(ushort) > payload.Length)
            return AwaitCallbackResult.Fail;

        return BitConverter.ToUInt16(payload, quantityOffset) == expectedQuantity
            ? AwaitCallbackResult.Success
            : AwaitCallbackResult.Fail;
    }

    private sealed record CapturedMallRequest(uint ItemField, bool Encrypted, bool Massive);

    private sealed record MallCatalogEntry(
        RefShopGroup Group,
        int GroupIndex,
        int TabIndex,
        RefShopGood Good,
        RefPackageItemScrap Package
    );
}
