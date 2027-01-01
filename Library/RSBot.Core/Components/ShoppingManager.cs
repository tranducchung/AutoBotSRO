using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Xml;
using RSBot.Core.Client.ReferenceObjects;
using RSBot.Core.Network;
using RSBot.Core.Objects;
using RSBot.Core.Objects.Cos;
using RSBot.Core.Objects.Inventory;
using RSBot.Core.Objects.Spawn;
using static RSBot.Core.Game;

namespace RSBot.Core.Components;

public static class ShoppingManager
{
    /// <summary>
    ///     First slot of the carried bag. Slots below it hold worn equipment.
    /// </summary>
    private const byte CharacterBagFirstSlot = 13;

    /// <summary>
    ///     Gets or sets the shopping list.
    /// </summary>
    /// <value>
    ///     The shopping list.
    /// </value>
    public static Dictionary<RefShopGood, int> ShoppingList { get; set; }

    /// <summary>
    ///     Gets a value indicating whether this <see cref="ShoppingManager" /> is finished.
    /// </summary>
    /// <value>
    ///     <c>true</c> if finished; otherwise, <c>false</c>.
    /// </value>
    public static bool Finished { get; private set; }

    /// <summary>
    ///     Gets or sets a value indicating whether this <see cref="ShoppingManager" /> is enabled.
    /// </summary>
    /// <value>
    ///     <c>true</c> if enabled; otherwise, <c>false</c>.
    /// </value>
    public static bool Enabled { get; set; }

    /// <summary>
    ///     Gets or sets a value indicating whether [repair gear].
    /// </summary>
    /// <value>
    ///     <c>true</c> if [repair gear]; otherwise, <c>false</c>.
    /// </value>
    public static bool RepairGear { get; set; }

    /// <summary>
    ///     Gets or sets the sell filter.
    /// </summary>
    /// <value>
    ///     The armor sell filter.
    /// </value>
    public static List<string> SellFilter { get; set; }

    /// <summary>
    ///     Gets or sets the store filter.
    /// </summary>
    /// <value>
    ///     The store filter.
    /// </value>
    public static List<string> StoreFilter { get; set; }

    /// <summary>
    ///     Gets or sets a value indicating whether this <see cref="ShoppingManager" /> is running.
    /// </summary>
    /// <value>
    ///     <c>true</c> if running; otherwise, <c>false</c>.
    /// </value>
    public static bool Running { get; set; }

    /// <summary>
    ///     Gets or sets a value indicating whether [sell pet items].
    /// </summary>
    /// <value>
    ///     <c>true</c> if [sell pet items]; otherwise, <c>false</c>.
    /// </value>
    public static bool SellPetItems { get; set; }

    /// <summary>
    ///     Gets or sets a value indicating whether [store pet items].
    /// </summary>
    /// <value>
    ///     <c>true</c> if [store pet items]; otherwise, <c>false</c>.
    /// </value>
    public static bool StorePetItems { get; set; }

    /// <summary>
    ///     Gets or sets the buyback list.
    /// </summary>
    /// <value>
    ///     The buyback list.
    /// </value>
    internal static Dictionary<byte, InventoryItem> BuybackList { get; set; }

    /// <summary>
    ///     Initializes this instance.
    /// </summary>
    internal static void Initialize()
    {
        ShoppingList = new Dictionary<RefShopGood, int>();
        StoreFilter = new List<string>();
        SellFilter = new List<string>();
        BuybackList = new Dictionary<byte, InventoryItem>();

        Log.Debug("Initialized [ShoppingManager]!");
    }

    public static bool TryGetInventoryAmount(string localizedItemName, out int amount)
    {
        amount = 0;
        if (Game.Player == null)
            return false;

        var matchingItems = FindItemsByLocalizedName(localizedItemName);
        if (matchingItems.Count == 0)
            return false;

        amount = matchingItems.Sum(item => Game.Player.Inventory.GetSumAmount(item.CodeName));
        return true;
    }

    public static bool BuyTargetAmountAtNpc(uint npcUniqueId, string localizedItemName, int targetAmount)
    {
        var player = Game.Player;
        if (player == null || targetAmount <= 0)
        {
            Log.Warn("Cannot buy target supplies because the character or requested quantity is invalid.");
            return false;
        }

        var matchingItems = FindItemsByLocalizedName(localizedItemName);
        if (matchingItems.Count == 0)
        {
            Log.Warn($"Could not find inventory item [{localizedItemName}] in the loaded item reference data.");
            return false;
        }

        var currentAmount = matchingItems.Sum(candidate => player.Inventory.GetSumAmount(candidate.CodeName));
        if (currentAmount >= targetAmount)
        {
            Log.Notify($"[{localizedItemName}] already meets its target: {currentAmount:#,0}/{targetAmount:#,0}.");
            return true;
        }

        if (Running)
        {
            Log.Warn("Cannot start the target-supply purchase while another ShoppingManager operation is running.");
            return false;
        }

        if (!SpawnManager.TryGetEntity<SpawnedNpcNpc>(npcUniqueId, out var npc) || npc.Record == null)
        {
            Log.Warn("Cannot buy target supplies because the selected NPC is no longer available.");
            return false;
        }

        if (!npc.TrySelect() || SelectedEntity?.UniqueId != npcUniqueId)
        {
            Log.Warn($"Could not select shop NPC [{npc.Record.GetRealName()}] for buying [{localizedItemName}].");
            return false;
        }

        var shopGroup = ReferenceManager.GetRefShopGroup(npc.Record.CodeName);
        if (shopGroup == null)
        {
            Log.Warn($"NPC [{npc.Record.GetRealName()}] has no shop reference data.");
            return false;
        }

        var matchingGoods = ReferenceManager
            .GetRefShopGoods(shopGroup)
            .Select(good =>
            {
                var packageItem = ReferenceManager.GetRefPackageItem(good.RefPackageItemCodeName);
                var item = packageItem == null ? null : ReferenceManager.GetRefItem(packageItem.RefItemCodeName);
                return new { Good = good, Item = item };
            })
            .Where(candidate =>
                candidate.Item != null
                && candidate.Item.IsStackable
                && NormalizeLocalizedName(candidate.Item.GetRealName()) == NormalizeLocalizedName(localizedItemName)
            )
            .OrderByDescending(candidate => player.Inventory.GetSumAmount(candidate.Item.CodeName))
            .ThenBy(candidate => candidate.Good.SlotIndex)
            .ToList();
        var purchaseCandidate = matchingGoods.FirstOrDefault();
        if (purchaseCandidate == null)
        {
            Log.Warn($"NPC [{npc.Record.GetRealName()}] does not sell [{localizedItemName}].");
            return false;
        }

        var item = purchaseCandidate.Item;
        var matchingGood = purchaseCandidate.Good;
        if (matchingGoods.Count > 1)
            Log.Debug($"Shop [{npc.Record.GetRealName()}] has {matchingGoods.Count} stackable reference entries named [{localizedItemName}]; using the entry with the largest existing inventory stack.");

        var tabIndex = ReferenceManager.GetRefShopGoodTabIndex(npc.Record.CodeName, matchingGood);
        if (tabIndex == 0xFF)
        {
            Log.Warn($"Could not resolve the shop tab for [{localizedItemName}] at [{npc.Record.GetRealName()}].");
            return false;
        }

        var succeeded = false;
        Running = true;
        Finished = false;
        try
        {
            Log.Notify($"Buying [{item.GetRealName()}] at [{npc.Record.GetRealName()}]: current {currentAmount:#,0}, target {targetAmount:#,0}.");
            while (currentAmount < targetAmount)
            {
                if (Game.Player != player)
                {
                    Log.Warn("Stopped buying target supplies because the character changed or disconnected.");
                    return false;
                }

                var hasPartialStack = player.Inventory.GetItems(item.CodeName).Any(stack => stack.Amount < item.MaxStack);
                if (player.Inventory.Full && !hasPartialStack)
                {
                    Log.Warn($"Inventory is full; [{item.GetRealName()}] stopped at {currentAmount:#,0}/{targetAmount:#,0}.");
                    return false;
                }

                var beforeAmount = currentAmount;
                var maxStack = Math.Max(1, item.MaxStack);
                var requestAmount = (ushort)Math.Min(targetAmount - currentAmount, Math.Min(maxStack, ushort.MaxValue));
                Log.Debug($"Requesting purchase [{item.GetRealName()}] x {requestAmount:#,0} from NPC UID={npcUniqueId} (tab={tabIndex}, slot={matchingGood.SlotIndex}).");
                PurchaseItem(tabIndex, matchingGood.SlotIndex, requestAmount);

                var responseDeadline = DateTime.UtcNow.AddSeconds(3);
                do
                {
                    Thread.Sleep(100);
                    currentAmount = matchingItems.Sum(candidate => player.Inventory.GetSumAmount(candidate.CodeName));
                } while (currentAmount == beforeAmount && DateTime.UtcNow < responseDeadline);

                if (currentAmount <= beforeAmount)
                {
                    Log.Warn($"Purchase of [{item.GetRealName()}] was not reflected in inventory; stopping instead of retrying blindly.");
                    return false;
                }

                Log.Notify($"Purchase verified: [{item.GetRealName()}] increased by {currentAmount - beforeAmount:#,0}; inventory now {currentAmount:#,0}/{targetAmount:#,0}.");
            }

            succeeded = currentAmount >= targetAmount;
            if (succeeded && currentAmount > targetAmount)
                Log.Warn($"[{item.GetRealName()}] exceeded the requested target because the shop supplied a larger stack ({currentAmount:#,0}/{targetAmount:#,0}).");
            else if (succeeded)
                Log.Notify($"Target reached for [{item.GetRealName()}]: {currentAmount:#,0}/{targetAmount:#,0}.");

            return succeeded;
        }
        finally
        {
            CloseShop();
            Running = false;
            Finished = true;
        }
    }

    private static List<RefObjItem> FindItemsByLocalizedName(string localizedItemName)
    {
        var normalizedName = NormalizeLocalizedName(localizedItemName);
        if (string.IsNullOrEmpty(normalizedName))
            return [];

        return ReferenceManager.ItemData.Values
            .Where(item => NormalizeLocalizedName(item.GetRealName()) == normalizedName)
            .GroupBy(item => item.CodeName)
            .Select(group => group.First())
            .ToList();
    }

    private static string NormalizeLocalizedName(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        var decomposed = value.Normalize(NormalizationForm.FormD);
        return new string(decomposed.Where(character =>
                CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark
                && char.IsLetterOrDigit(character)
            )
            .Select(char.ToLowerInvariant)
            .ToArray());
    }

    /// <summary>
    ///     Runs this instance.
    /// </summary>
    public static void Run(string npcCodeName)
    {
        if (!Enabled)
            return;

        Finished = false;
        Running = true;

        SelectNPC(npcCodeName);

        Log.Status("Selling items");

        //Prevent modification during the for-each loop
        var tempItemSellList = Game.Player.Inventory.GetNormalPartItems(item =>
            SellFilter.Any(p => p == item.Record.CodeName)
        );

        foreach (var item in tempItemSellList)
            SellItem(item);

        if (Game.Player.HasActiveAbilityPet && SellPetItems)
        {
            tempItemSellList = Game.Player.AbilityPet.Inventory.GetItems(item =>
                SellFilter.Any(p => p == item.Record.CodeName)
            );

            foreach (var item in tempItemSellList)
            {
                var playerSlot = Game.Player.AbilityPet.MoveItemToPlayer(item.Slot);
                if (playerSlot != 0xFF)
                    SellItem(Game.Player.Inventory.GetItemAt(playerSlot));
            }
        }

        var shopGroup = ReferenceManager.GetRefShopGroup(npcCodeName);
        if (shopGroup == null)
        {
            Log.Warn("Could not buy anything from this NPC - It's not a shop!");
            CloseShop();

            Finished = true;
            Running = false;

            return;
        }

        var shopGoods = ReferenceManager.GetRefShopGoods(shopGroup);

        foreach (var item in ShoppingList)
        {
            if (!Running)
                return;

            var actualItem = shopGoods.FirstOrDefault(x => x.RefPackageItemCodeName == item.Key.RefPackageItemCodeName);

            if (actualItem == null)
                continue;

            var tabIndex = ReferenceManager.GetRefShopGoodTabIndex(npcCodeName, actualItem);
            if (tabIndex == 0xFF) //Specified item not available in this shop!
                continue;

            var refPackageItem = ReferenceManager.GetRefPackageItem(item.Key.RefPackageItemCodeName);

            var holdingAmount = Game.Player.Inventory.GetSumAmount(refPackageItem.RefItemCodeName);
            var totalAmountToBuy = item.Value - holdingAmount;

            var refItem = ReferenceManager.GetRefItem(refPackageItem.RefItemCodeName);
            if (refItem == null)
                continue; //Should not happen

            Log.Status("Buying items");

            while (totalAmountToBuy > 0 && !Game.Player.Inventory.Full)
            {
                var amountStep = totalAmountToBuy;
                if (totalAmountToBuy >= refItem.MaxStack)
                    amountStep = refItem.MaxStack; //Buy only one stack

                PurchaseItem(tabIndex, actualItem.SlotIndex, (ushort)amountStep);
                totalAmountToBuy -= amountStep; //One stack bought, substract from total amount!
                Thread.Sleep(500);
            }

            //merge stacks
            if (refItem.MaxStack > 1)
            {
                IList<InventoryItem> getItems()
                {
                    return Game.Player.Inventory.GetItems(i =>
                        i.Record.CodeName == refPackageItem.RefItemCodeName && i.Amount < refItem.MaxStack
                    );
                }

                var nonFullStacks = getItems();
                while (nonFullStacks.Count >= 2)
                {
                    Game.Player.Inventory.MoveItem(
                        nonFullStacks[1].Slot,
                        nonFullStacks[0].Slot,
                        (ushort)Math.Min(refItem.MaxStack - nonFullStacks[0].Amount, nonFullStacks[1].Amount)
                    );
                    nonFullStacks = getItems();
                    Thread.Sleep(500);
                }
            }
        }

        CloseShop();

        Finished = true;
        Running = false;
    }

    /// <summary>
    ///     Sells all matching inventory stacks to a selected blacksmith NPC.
    /// </summary>
    public static bool SellInventoryItemsAtNpc(uint npcUniqueId, string itemCodeName, Func<bool> stopRequested = null)
    {
        if (Game.Player == null)
        {
            Log.Warn("Cannot sell items because no character is loaded.");
            return false;
        }

        if (string.IsNullOrWhiteSpace(itemCodeName))
        {
            Log.Warn("Cannot sell items because the item code is empty.");
            return false;
        }

        if (!SpawnManager.TryGetEntity<SpawnedNpcNpc>(npcUniqueId, out var npc) || npc.Record == null)
        {
            Log.Warn("Cannot sell items because the selected shop NPC is no longer available.");
            return false;
        }

        if (!npc.Record.CodeName.Contains("WEAPON", StringComparison.OrdinalIgnoreCase)
            && !npc.Record.CodeName.Contains("SMITH", StringComparison.OrdinalIgnoreCase))
        {
            Log.Warn($"Cannot sell [{itemCodeName}] to [{npc.Record.CodeName}]: the NPC is not identified as a blacksmith.");
            return false;
        }

        if (ReferenceManager.GetRefShopGroup(npc.Record.CodeName) == null)
        {
            Log.Warn($"Cannot sell [{itemCodeName}]: NPC [{npc.Record.CodeName}] has no loaded shop reference.");
            return false;
        }

        if (!npc.TrySelect() || Game.SelectedEntity?.UniqueId != npcUniqueId)
        {
            Log.Warn($"Could not select blacksmith [{npc.Record.GetRealName()}] to sell [{itemCodeName}].");
            return false;
        }

        var items = Game.Player.Inventory.GetItems(item =>
            item?.Record != null
            && string.Equals(item.Record.CodeName, itemCodeName, StringComparison.OrdinalIgnoreCase)
        ).OrderBy(item => item.Slot).ToList();
        if (items.Count == 0)
        {
            Log.Notify($"No [{itemCodeName}] remains in character inventory to sell.");
            return true;
        }

        var initialAmount = items.Sum(item => (long)item.Amount);
        Log.Notify($"Selling {initialAmount:#,0} [{itemCodeName}] from {items.Count} stack(s) to blacksmith [{npc.Record.GetRealName()}].");
        foreach (var item in items)
        {
            if (stopRequested?.Invoke() == true)
            {
                Log.Notify($"Sale of [{itemCodeName}] cancelled; remaining stacks were not sold.");
                return false;
            }

            if (Game.Player == null || !npc.TrySelect() || Game.SelectedEntity?.UniqueId != npcUniqueId)
            {
                Log.Warn($"Sale of [{itemCodeName}] stopped because the character or blacksmith selection is unavailable.");
                return false;
            }

            SellItem(item);
        }

        var remainingAmount = Game.Player?.Inventory
            .Where(item => item?.Record != null && string.Equals(item.Record.CodeName, itemCodeName, StringComparison.OrdinalIgnoreCase))
            .Sum(item => (long)item.Amount) ?? 0;
        if (remainingAmount > 0)
        {
            Log.Warn($"Blacksmith sale completed with {remainingAmount:#,0} [{itemCodeName}] still in character inventory.");
            return false;
        }

        Log.Notify($"Sold all [{itemCodeName}] from character inventory.");
        return true;
    }

    public static void SellItem(InventoryItem item, SpawnedBionic cos = null)
    {
        if (SelectedEntity == null)
            return;

        var packet = new Packet(0x7034);
        packet.WriteByte(cos == null ? InventoryOperation.SP_SELL_ITEM : InventoryOperation.SP_SELL_ITEM_COS);

        if (cos != null)
            packet.WriteUInt(cos.UniqueId);

        packet.WriteByte(item.Slot);
        packet.WriteUShort(item.Amount);
        packet.WriteUInt(SelectedEntity.UniqueId);

        var awaitResult = new AwaitCallback(null, 0xB034);
        PacketManager.SendPacket(packet, PacketDestination.Server, awaitResult);
        awaitResult.AwaitResponse();

        Log.Debug("[Shopping manager] - Sold item: " + item.Record.GetRealName());
    }

    /// <summary>
    ///     Purchases the item.
    /// </summary>
    /// <param name="tab">The tab.</param>
    /// <param name="slot">The slot.</param>
    /// <param name="amount">The amount.</param>
    public static void PurchaseItem(int tab, int slot, ushort amount)
    {
        if (SelectedEntity == null)
        {
            Log.Debug("Cannot buy items, because no shop is selected!");
            return;
        }

        var packet = new Packet(0x7034);
        packet.WriteByte(InventoryOperation.SP_BUY_ITEM); //Buy item flag
        packet.WriteByte(tab);
        packet.WriteByte(slot);
        packet.WriteUShort(amount);
        packet.WriteUInt(SelectedEntity.UniqueId);

        var awaitResult = new AwaitCallback(null, 0xB034);
        PacketManager.SendPacket(packet, PacketDestination.Server, awaitResult);
        awaitResult.AwaitResponse();
    }

    /// <summary>
    ///     Purchases the item to the given transport
    /// </summary>
    /// <param name="transport"></param>
    /// <param name="tab"></param>
    /// <param name="slot"></param>
    /// <param name="amount"></param>
    public static void PurchaseItem(Cos transport, int tab, int slot, ushort amount)
    {
        if (SelectedEntity == null)
        {
            Log.Debug("Cannot buy items, because no shop is selected!");
            return;
        }

        var packet = new Packet(0x7034);
        packet.WriteByte(InventoryOperation.SP_BUY_ITEM_COS); //Buy item flag
        packet.WriteUInt(0); //Always 0 but should actually be the transport's unique id as it would make more sense
        //packet.WriteUInt(transport.UniqueId); //may be 0?
        packet.WriteByte(tab);
        packet.WriteByte(slot);
        packet.WriteUShort(amount);
        packet.WriteUInt(SelectedEntity.UniqueId);

        var awaitResult = new AwaitCallback(null, 0xB034);
        PacketManager.SendPacket(packet, PacketDestination.Server, awaitResult);
        awaitResult.AwaitResponse();
    }

    public static void ReceiveSupplies(string npcCodeName)
    {
        Finished = false;
        Running = true;

        uint questId = GetQuestId(npcCodeName);
        CloseShop();

        var currentWeapon = Game.Player.Weapon;
        IEnumerable<RefEventRewardItems> items = null;

        var excludedItemCodeNames = new List<string>();

        if (currentWeapon.Record.TypeID4 == 6) // Bow
            excludedItemCodeNames.Add("ITEM_ETC_LEVEL_BOLT");
        else if (currentWeapon.Record.TypeID4 == 12) // Crossbow
            excludedItemCodeNames.Add("ITEM_ETC_LEVEL_ARROW");
        else
            excludedItemCodeNames.AddRange(["ITEM_ETC_LEVEL_ARROW", "ITEM_ETC_LEVEL_BOLT"]);

        items = ReferenceManager
            .GetEventRewardItems(questId)
            .Where(r =>
                Game.Player.Level >= r.MinRequiredLevel
                && Game.Player.Level <= r.MaxRequiredLevel
                && !excludedItemCodeNames.Contains(r.ItemCodeName)
            );

        foreach (var item in items)
        {
            ReceiveQuestReward(npcCodeName, questId, item.Item.ID);
        }

        Finished = true;
        Running = false;
    }

    public static uint GetQuestId(string npcCodeName)
    {
        ChooseTalkOption(npcCodeName, TalkOption.Quest);

        var packet = new Packet(0x30D4); //AGENT_QUEST_TALK
        packet.WriteByte(5);

        uint questId = 0;

        var awaitCallback = new AwaitCallback(
            response =>
            {
                questId = response.ReadUInt();
                return AwaitCallbackResult.Success;
            },
            0x3514
        ); //AGENT_QUEST_REWARD_TALK

        PacketManager.SendPacket(packet, PacketDestination.Server, awaitCallback);
        awaitCallback.AwaitResponse();

        return questId;
    }

    public static void ReceiveQuestReward(string npcCodeName, uint questId, uint rewardId)
    {
        GetQuestId(npcCodeName);

        var packet = new Packet(0x7515); //AGENT_QUEST_REWAD_SELECT
        packet.WriteUInt(questId);
        packet.WriteByte(1);
        packet.WriteUInt(rewardId);
        PacketManager.SendPacket(packet, PacketDestination.Server);

        CloseShop();
    }

    /// <summary>
    ///     Repairs the items.
    /// </summary>
    public static void RepairItems(string npcCodeName)
    {
        if (!RepairGear)
            return;

        SelectNPC(npcCodeName);

        if (SelectedEntity == null)
        {
            Log.Debug("Cannot repair items because there is no smith selected!");
            return;
        }

        var packet = new Packet(0x703E);
        packet.WriteUInt(SelectedEntity.UniqueId);
        packet.WriteByte(2); //repair all items

        var awaitCallback = new AwaitCallback(
            response =>
            {
                var result = packet.ReadByte();

                if (result == 2)
                {
                    var errorCode = response.ReadUShort();

                    Log.Debug($"Repair of items at NPC {npcCodeName} failed [code={errorCode}]");

                    return AwaitCallbackResult.Fail;
                }

                return AwaitCallbackResult.Success;
            },
            0xB03E
        );

        PacketManager.SendPacket(packet, PacketDestination.Server, awaitCallback);
        awaitCallback.AwaitResponse();

        CloseShop();
    }

    /// <summary>
    ///     Stores the items.
    /// </summary>
    /// <param name="npcCodeName">Name of the NPC code.</param>
    public static void StoreItems(string npcCodeName)
    {
        int firstSlot = 13;
        if (
            Game.ClientType == GameClientType.Global
            || Game.ClientType == GameClientType.Korean
            || Game.ClientType == GameClientType.VTC_Game
            || Game.ClientType == GameClientType.RuSro
            || Game.ClientType == GameClientType.Turkey
            || Game.ClientType == GameClientType.Taiwan
            || Game.ClientType == GameClientType.Japanese
        )
            firstSlot = 17; //4 slots for relics

        var tempInventory = Game.Player.Inventory.GetItems(item =>
            item.Slot >= firstSlot && StoreFilter.Any(p => p == item.Record.CodeName)
        );

        SelectNPC(npcCodeName);
        var npc = SelectedEntity;
        if (npc == null)
        {
            Log.Debug("Cannot store items because there is no storage NPC selected!");
            return;
        }

        if (npc.Record.CodeName.Contains("WAREHOUSE"))
        {
            OpenStorage(npc.UniqueId);
            if (Game.Player.Storage == null)
                return;
        }
        else
        {
            OpenGuildStorage(npc.UniqueId);
            if (Game.Player.GuildStorage == null)
                return;
        }

        Log.Status("Storing items");
        foreach (var item in tempInventory)
            StoreItem(item, npc);

        if (Game.Player.HasActiveAbilityPet && StorePetItems)
        {
            var petItemStoreList = Game.Player.AbilityPet.Inventory.GetItems(item =>
                StoreFilter.Any(p => p == item.Record.CodeName)
            );

            foreach (var item in petItemStoreList)
            {
                var playerSlot = Game.Player.AbilityPet.MoveItemToPlayer(item.Slot);
                if (playerSlot != 0xFF)
                {
                    var movedItem = Game.Player.Inventory.GetItemAt(playerSlot);
                    StoreItem(movedItem, npc);
                }
            }
        }
        if (!npc.Record.CodeName.Contains("WAREHOUSE"))
            CloseGuildStorage(npc.UniqueId);

        if (Game.Clientless || npc.Record.CodeName.Contains("WAREHOUSE"))
            CloseShop();
        else
            CloseGuildShop();
    }

    public static void SortItems(string npcCodeName)
    {
        SelectNPC(npcCodeName);
        var npc = SelectedEntity;
        if (npc == null)
        {
            Log.Debug("Cannot sort items because there is no storage NPC selected!");
            return;
        }

        IList<InventoryItem> allStorageItems = null;

        if (npc.Record.CodeName.Contains("WAREHOUSE"))
        {
            OpenStorage(npc.UniqueId);
            Game.Player.Storage.Sort(npc);
            allStorageItems = Game.Player.Storage.GetItems(item => true);
        }
        else
        {
            OpenGuildStorage(npc.UniqueId);
            Game.Player.GuildStorage.Sort(npc);
            allStorageItems = Game.Player.GuildStorage.GetItems(item => true);
        }

        if (allStorageItems == null || allStorageItems.Count == 0)
        {
            if (!npc.Record.CodeName.Contains("WAREHOUSE"))
                CloseGuildStorage(npc.UniqueId);

            if (Game.Clientless || npc.Record.CodeName.Contains("WAREHOUSE"))
                CloseShop();
            else
                CloseGuildShop();

            return;
        }

        byte minSlot = allStorageItems.Min(i => i.Slot);
        byte maxSlot = allStorageItems.Max(i => i.Slot);

        for (byte i = minSlot; i <= maxSlot; i++)
        {
            // Get remaining items at or after slot i, ordered by grouping key
            List<InventoryItem> remaining = null;
            if (npc.Record.CodeName.Contains("WAREHOUSE"))
            {
                remaining = Game
                    .Player.Storage.GetItems(it => it.Slot >= i)
                    .OrderBy(it => it.ItemId)
                    .ThenBy(it => it.Slot)
                    .ToList();
            }
            else
            {
                remaining = Game
                    .Player.GuildStorage.GetItems(it => it.Slot >= i)
                    .OrderBy(it => it.ItemId)
                    .ThenBy(it => it.Slot)
                    .ToList();
            }

            if (remaining == null || remaining.Count == 0)
                continue;

            var groupKey = remaining[0].Record.CodeName;

            // Find smallest slot among remaining items that match the group key
            var candidateSlots = remaining
                .Where(it => it.Record.CodeName == groupKey)
                .Select(it => it.Slot)
                .OrderBy(s => s)
                .ToList();

            if (candidateSlots == null || candidateSlots.Count == 0)
                break;

            var fromSlot = candidateSlots[0];

            if (fromSlot == i)
                continue;

            Log.Debug($"[ShoppingManager] Reordering storage: moving slot {fromSlot} to slot {i}");

            // Move the entire stack from 'fromSlot' to 'i'
            InventoryItem itemToMove;
            if (npc.Record.CodeName.Contains("WAREHOUSE"))
            {
                itemToMove = Game.Player.Storage.GetItemAt(fromSlot);
                if (itemToMove != null)
                {
                    Game.Player.Storage.MoveItem(fromSlot, i, (ushort)itemToMove.Amount, npc);
                    Thread.Sleep(500);
                }
            }
            else
            {
                itemToMove = Game.Player.GuildStorage.GetItemAt(fromSlot);
                if (itemToMove != null)
                {
                    Game.Player.GuildStorage.MoveItem(fromSlot, i, (ushort)itemToMove.Amount, npc);
                    Thread.Sleep(500);
                }
            }
        }

        if (!npc.Record.CodeName.Contains("WAREHOUSE"))
            CloseGuildStorage(npc.UniqueId);

        if (Game.Clientless || npc.Record.CodeName.Contains("WAREHOUSE"))
            CloseShop();
        else
            CloseGuildShop();
    }

    /// <summary>
    ///     Closes the shop.
    /// </summary>
    public static void CloseShop()
    {
        Running = false;

        if (SelectedEntity != null && SelectedEntity.TryDeselect())
            SelectedEntity = null;
    }

    /// <summary>
    ///     Closes the guild shop.
    /// </summary>
    public static void CloseGuildShop()
    {
        Running = false;

        if (SelectedEntity != null)
            SelectedEntity = null;
    }

    /// <summary>
    ///     Closes the guild storage.
    /// </summary>
    public static void CloseGuildStorage(uint uniqueId)
    {
        CloseGuildStorageAndWait(uniqueId);
    }

    private static bool CloseGuildStorageAndWait(uint uniqueId)
    {
        Log.Debug($"Sending guild-storage close request (0x7251) for NPC UID={uniqueId}.");
        var packet = new Packet(0x7251);
        packet.WriteUInt(uniqueId);
        var awaitResult = new AwaitCallback(null, 0xB251);
        PacketManager.SendPacket(packet, PacketDestination.Server, awaitResult);
        awaitResult.AwaitResponse();

        if (!awaitResult.IsCompleted)
        {
            Log.Warn("No acknowledgement received for guild-storage close request (0xB251).");
            return false;
        }

        Log.Notify("Guild-storage close request acknowledged (0xB251).");
        Thread.Sleep(2000);
        return true;
    }

    public static bool OpenGuildStorageAtNpc(uint uniqueId)
    {
        if (Game.Player == null)
        {
            Log.Warn("Cannot open guild storage because no character is loaded.");
            return false;
        }

        if (!SpawnManager.TryGetEntity<SpawnedNpcNpc>(uniqueId, out var npc))
        {
            Log.Warn("Cannot open guild storage because the NPC is no longer available.");
            return false;
        }

        Log.Debug($"Opening guild storage through NPC [{npc.Record?.CodeName ?? "unknown"}] (UID={uniqueId}).");

        if (!npc.TrySelect())
        {
            Log.Warn("Could not select the guild storage NPC.");
            return false;
        }

        if (!OpenGuildStorage(uniqueId))
        {
            Log.Warn("Guild storage opening failed; check the preceding protocol diagnostics.");
            return false;
        }

        if (Game.Player.GuildStorage == null)
        {
            Log.Warn("The guild storage NPC did not return guild storage data.");
            return false;
        }

        Log.Notify("Guild storage opened successfully.");
        var deposited = false;
        var closed = false;
        try
        {
            var equipmentDeposited = DepositEquipmentToGuildStorage(uniqueId);
            var goldDeposited = DepositAllGoldToGuildStorage();
            deposited = goldDeposited && equipmentDeposited;
        }
        finally
        {
            closed = CloseGuildStorageAndWait(uniqueId);
        }

        if (!closed)
            Log.Warn("Guild-storage workflow did not confirm the close step.");

        return deposited && closed;
    }

    private static bool DepositEquipmentToGuildStorage(uint npcUniqueId)
    {
        var player = Game.Player;
        var guildStorage = player?.GuildStorage;
        if (player == null || guildStorage == null)
        {
            Log.Warn("Cannot deposit equipment because guild storage is not loaded.");
            return false;
        }

        var equipments = player.Inventory.GetItems(item => item?.Record != null && item.Record.IsEquip && item.Slot >= CharacterBagFirstSlot)
            .OrderBy(item => item.Slot)
            .ToList();
        if (equipments.Count == 0)
            return true;

        if (guildStorage.FreeSlots < equipments.Count)
        {
            Log.Warn($"Cannot deposit {equipments.Count} equipment item(s) into guild storage: not enough free guild storage slots.");
            return false;
        }

        Log.Notify($"Depositing {equipments.Count} equipment item(s) from character inventory into guild storage.");
        foreach (var equipment in equipments)
        {
            var sourceSlot = equipment.Slot;
            var itemId = equipment.ItemId;
            var itemCodeName = equipment.Record.CodeName;
            var destinationSlot = guildStorage.GetFreeSlot();

            var packet = new Packet(0x7034);
            packet.WriteByte((byte)InventoryOperation.SP_GUILD_CHEST_DEPOSIT_ITEM);
            packet.WriteByte(sourceSlot);
            packet.WriteByte(destinationSlot);
            packet.WriteUInt(npcUniqueId);

            var errorCode = 0;
            var responseBody = string.Empty;
            var awaitResult = new AwaitCallback(
                response =>
                {
                    var responseBytes = response.GetBytes();
                    responseBody = BitConverter.ToString(responseBytes);
                    if (responseBytes.Length >= 3 && responseBytes[0] == 0x01)
                        return responseBytes[1] == (byte)InventoryOperation.SP_GUILD_CHEST_DEPOSIT_ITEM
                            ? AwaitCallbackResult.Success
                            : AwaitCallbackResult.Fail;

                    if (responseBytes.Length >= 3)
                        errorCode = responseBytes[1] | (responseBytes[2] << 8);
                    return AwaitCallbackResult.Fail;
                },
                0xB034
            );

            Log.Debug($"Sending guild item deposit request (0x7034, operation 0x{(byte)InventoryOperation.SP_GUILD_CHEST_DEPOSIT_ITEM:X2}, [{itemCodeName}] from slot {sourceSlot} to guild slot {destinationSlot}).");
            PacketManager.SendPacket(packet, PacketDestination.Server, awaitResult);
            awaitResult.AwaitResponse();
            if (!awaitResult.IsCompleted)
            {
                if (errorCode != 0)
                    Log.Warn($"Server rejected depositing [{itemCodeName}] into guild storage with error 0x{errorCode:X4} (response {responseBody}).");
                else
                    Log.Warn($"Guild item deposit for [{itemCodeName}] was not acknowledged (response {responseBody}).");

                return false;
            }

            if (guildStorage.GetItemAt(destinationSlot)?.ItemId != itemId)
            {
                Log.Warn($"Guild item deposit for [{itemCodeName}] was acknowledged but the item was not found in guild slot {destinationSlot}.");
                return false;
            }

            Log.Notify($"Deposited [{itemCodeName}] into guild storage slot {destinationSlot}.");
        }

        return true;
    }

    private static bool DepositAllGoldToGuildStorage()
    {
        var player = Game.Player;
        var guildStorage = player?.GuildStorage;
        if (player == null || guildStorage == null)
        {
            Log.Warn("Cannot deposit gold because guild storage is not loaded.");
            return false;
        }

        var goldToDeposit = player.Gold;
        if (goldToDeposit == 0)
        {
            Log.Notify("Guild-storage deposit skipped: inventory gold is 0.");
            return true;
        }

        var startingInventoryGold = player.Gold;
        var startingGuildGold = guildStorage.Gold;
        Log.Notify($"Starting guild-storage gold deposit: {goldToDeposit:#,0} gold from inventory.");

        var packet = new Packet(0x7034);
        packet.WriteByte((byte)InventoryOperation.SP_GUILD_CHEST_DEPOSIT_GOLD);
        packet.WriteULong(goldToDeposit);

        var errorCode = 0;
        var responseBody = string.Empty;
        var awaitResult = new AwaitCallback(
            response =>
            {
                var responseBytes = response.GetBytes();
                responseBody = BitConverter.ToString(responseBytes);
                if (responseBytes.Length >= 3 && responseBytes[0] == 0x01)
                    return responseBytes[1] == (byte)InventoryOperation.SP_GUILD_CHEST_DEPOSIT_GOLD
                        ? AwaitCallbackResult.Success
                        : AwaitCallbackResult.Fail;

                if (responseBytes.Length >= 3)
                    errorCode = responseBytes[1] | (responseBytes[2] << 8);
                return AwaitCallbackResult.Fail;
            },
            0xB034
        );

        Log.Debug($"Sending guild gold deposit request (0x7034, operation 0x{(byte)InventoryOperation.SP_GUILD_CHEST_DEPOSIT_GOLD:X2}, amount {goldToDeposit:#,0}).");
        PacketManager.SendPacket(packet, PacketDestination.Server, awaitResult);
        awaitResult.AwaitResponse();
        if (!awaitResult.IsCompleted)
        {
            if (errorCode != 0)
                Log.Warn($"Server rejected guild gold deposit with error 0x{errorCode:X4} (response {responseBody}).");
            else if (!string.IsNullOrEmpty(responseBody))
                Log.Warn($"Guild gold deposit was not acknowledged (response {responseBody}).");
            else
                Log.Warn("Timed out waiting for the guild gold deposit response (0xB034).");

            return false;
        }

        var depositedGold = startingInventoryGold >= player.Gold ? startingInventoryGold - player.Gold : 0;
        var guildGoldIncrease = guildStorage.Gold >= startingGuildGold ? guildStorage.Gold - startingGuildGold : 0;
        Log.Debug($"Guild gold deposit response received (0xB034: {responseBody}); inventory decreased by {depositedGold:#,0}, guild storage increased by {guildGoldIncrease:#,0}.");

        if (depositedGold != goldToDeposit || guildGoldIncrease != goldToDeposit)
        {
            Log.Warn($"Guild gold deposit was acknowledged but balance verification failed. Requested={goldToDeposit:#,0}, inventory decrease={depositedGold:#,0}, guild-storage increase={guildGoldIncrease:#,0}.");
            return false;
        }

        Log.Notify($"Deposited {depositedGold:#,0} gold into guild storage. Inventory gold is now {player.Gold:#,0}; guild storage gold is {guildStorage.Gold:#,0}.");
        return true;
    }

    public static bool OpenStorageAtNpc(uint uniqueId)
    {
        if (Game.Player == null)
        {
            Log.Warn("Cannot open storage because no character is loaded.");
            return false;
        }

        if (!SpawnManager.TryGetEntity<SpawnedNpcNpc>(uniqueId, out var npc))
        {
            Log.Warn("Cannot open storage because the NPC is no longer available.");
            return false;
        }

        if (npc.Record?.CodeName?.Contains("WAREHOUSE", StringComparison.OrdinalIgnoreCase) != true)
        {
            Log.Warn("The selected NPC is not a storage NPC.");
            return false;
        }

        if (!npc.TrySelect())
        {
            Log.Warn("Could not select the storage NPC.");
            return false;
        }

        var storageWasLoaded = Game.Player.Storage != null;
        if (!OpenStorage(uniqueId))
        {
            Log.Warn("The storage NPC did not accept the storage interaction.");
            return false;
        }

        if (Game.Player.Storage == null)
        {
            Log.Warn("The storage NPC did not return storage data.");
            return false;
        }

        if (storageWasLoaded)
            Log.Notify("Using previously loaded storage data.");

        var deposited = DepositAllGoldToStorage();
        if (deposited)
            CloseShop();

        return deposited;
    }

    private static bool DepositAllGoldToStorage()
    {
        var player = Game.Player;
        if (player?.Storage == null)
        {
            Log.Warn("Cannot deposit gold because storage is not open.");
            return false;
        }

        var gold = player.Gold;
        if (gold == 0)
        {
            Log.Notify("No gold to deposit.");
            return true;
        }

        var errorCode = 0;
        var packet = new Packet(0x7034);
        packet.WriteByte(InventoryOperation.SP_DEPOSIT_GOLD);
        packet.WriteULong(gold);

        var awaitResult = new AwaitCallback(
            response =>
            {
                var result = response.ReadByte();
                if (result == 0x01)
                    return response.ReadByte() == (byte)InventoryOperation.SP_DEPOSIT_GOLD
                        ? AwaitCallbackResult.Success
                        : AwaitCallbackResult.Fail;

                errorCode = response.ReadUShort();
                return AwaitCallbackResult.Fail;
            },
            0xB034
        );
        PacketManager.SendPacket(packet, PacketDestination.Server, awaitResult);
        awaitResult.AwaitResponse();

        if (!awaitResult.IsCompleted)
        {
            if (errorCode == 0x180F)
                Log.Warn($"Server says there is not enough gold to deposit {gold:#,0}; tracked inventory gold is {player.Gold:#,0}.");
            else if (errorCode != 0)
                Log.Warn($"Server refused gold deposit (error 0x{errorCode:X4}).");
            else
                Log.Warn("Could not confirm depositing gold into storage.");

            return false;
        }

        if (player.Gold >= gold)
        {
            Log.Warn("Gold deposit was acknowledged, but the tracked inventory gold did not decrease.");
            return false;
        }

        Log.Notify($"Deposited {gold - player.Gold:#,0} gold into storage.");
        return true;
    }

    /// <summary>
    ///     Opens the storage.
    /// </summary>
    private static bool OpenStorage(uint uniqueId)
    {
        var storageWasLoaded = Game.Player.Storage != null;
        var interactionPacket = new Packet(0x7046);
        interactionPacket.WriteUInt(uniqueId);
        interactionPacket.WriteByte((byte)TalkOption.Storage);

        var interactionCallback = new AwaitCallback(
            response => response.ReadByte() == 0x01 && response.ReadByte() == (byte)TalkOption.Storage
                ? AwaitCallbackResult.Success
                : AwaitCallbackResult.Fail,
            0xB046
        );
        PacketManager.SendPacket(interactionPacket, PacketDestination.Server, interactionCallback);
        interactionCallback.AwaitResponse();
        if (!interactionCallback.IsCompleted)
            return false;

        var storageRequest = new Packet(0x703C);
        storageRequest.WriteInt(uniqueId);
        storageRequest.WriteByte(0);

        if (storageWasLoaded)
        {
            PacketManager.SendPacket(storageRequest, PacketDestination.Server);
        }
        else
        {
            var storageDataCallback = new AwaitCallback(null, 0x3049);
            PacketManager.SendPacket(storageRequest, PacketDestination.Server, storageDataCallback);
            storageDataCallback.AwaitResponse();
        }

        return true;
    }

    /// <summary>
    ///     Opens the guild storage.
    /// </summary>
    private static bool OpenGuildStorage(uint uniqueId)
    {
        var packet = new Packet(0x7046);
        packet.WriteUInt(uniqueId);
        packet.WriteByte((byte)TalkOption.Guild);
        Log.Debug($"Requesting the Guild NPC interaction (option 0x{(byte)TalkOption.Guild:X2}, 0x7046) for NPC UID={uniqueId}.");
        var dialogResponseBody = string.Empty;
        var dialogAccepted = false;
        var awaitResult = new AwaitCallback(
            response =>
            {
                var responseBytes = response.GetBytes();
                dialogResponseBody = BitConverter.ToString(responseBytes);
                dialogAccepted = responseBytes.Length >= 2
                    && responseBytes[0] == 0x01
                    && responseBytes[1] == (byte)TalkOption.Guild;
                return dialogAccepted ? AwaitCallbackResult.Success : AwaitCallbackResult.Fail;
            },
            0xB046
        );
        PacketManager.SendPacket(packet, PacketDestination.Server, awaitResult);
        awaitResult.AwaitResponse();
        if (!awaitResult.IsCompleted)
        {
            Log.Warn(string.IsNullOrEmpty(dialogResponseBody)
                ? "The server did not return an NPC dialog response (0xB046)."
                : $"The server rejected the Guild NPC interaction (0xB046: {dialogResponseBody}); storage requests were not sent.");
            return false;
        }

        Log.Debug($"The Guild NPC interaction was accepted (0xB046: {dialogResponseBody}).");
        Thread.Sleep(2000);

        if (Game.Player.GuildStorage == null)
        {
            Log.Debug($"Requesting guild-storage session (0x7250) for NPC UID={uniqueId}.");
            packet = new Packet(0x7250);
            packet.WriteInt(uniqueId);
            awaitResult = new AwaitCallback(null, 0xB250);
            PacketManager.SendPacket(packet, PacketDestination.Server, awaitResult);
            awaitResult.AwaitResponse();
            if (!awaitResult.IsCompleted)
            {
                Log.Warn("The server did not acknowledge the guild-storage session request (0xB250).");
                return false;
            }

            Log.Debug("Guild-storage session request was acknowledged (0xB250); requesting storage data (0x7252).");
            packet = new Packet(0x7252);
            packet.WriteInt(uniqueId);
            awaitResult = new AwaitCallback(null, 0x3254);
            PacketManager.SendPacket(packet, PacketDestination.Server, awaitResult);
            awaitResult.AwaitResponse();
            if (!awaitResult.IsCompleted || Game.Player.GuildStorage == null)
            {
                Log.Warn(Game.Player.GuildStorage == null
                    ? "No guild-storage data stream was received after request 0x7252."
                    : "Guild-storage data started but did not complete after request 0x7252.");
                return false;
            }

            Log.Debug("Guild-storage data stream completed (0x3254).");
        }

        return true;
    }

    /// <summary>
    ///     Opens the shop.
    /// </summary>
    /// <param name="npcCodeName">Name of the NPC code.</param>
    public static void SelectNPC(string npcCodeName)
    {
        if (SelectedEntity != null && SelectedEntity.Record.CodeName == npcCodeName)
            return;

        if (!SpawnManager.TryGetEntity<SpawnedNpcNpc>(p => p.Record.CodeName == npcCodeName, out var entity))
        {
            Log.Warn("Cannot access the NPC [" + npcCodeName + "] because it does not exist nearby.");

            return;
        }

        entity.TrySelect();
    }

    /// <summary>
    ///     Stores an item.
    /// </summary>
    /// <param name="item">Item to put in storage.</param>
    private static void StoreItem(InventoryItem item, SpawnedBionic npc)
    {
        //Store item
        byte destinationSlot;
        if (npc.Record.CodeName.Contains("WAREHOUSE"))
        {
            destinationSlot = Game.Player.Storage.GetFreeSlot();
        }
        else
        {
            destinationSlot = Game.Player.GuildStorage.GetFreeSlot();
        }
        var packet = new Packet(0x7034);
        packet.WriteByte(npc.Record.CodeName.Contains("WAREHOUSE") ? 0x02 : 0x1E); //Store Item Flag (02 - warehouse; 1E - guild)
        packet.WriteByte(item.Slot);
        packet.WriteByte(destinationSlot);
        packet.WriteUInt(npc.UniqueId);

        var awaitResult = new AwaitCallback(null, 0xB034);
        PacketManager.SendPacket(packet, PacketDestination.Server, awaitResult);
        awaitResult.AwaitResponse();
    }

    public static void LoadFilters()
    {
        var configSell = PlayerConfig.Profile.Shopping.SellList;
        var configStore = PlayerConfig.Profile.Shopping.StoreList;

        foreach (var item in configSell)
            SellFilter.Add(item);

        foreach (var item in configStore)
            StoreFilter.Add(item);
    }

    public static void SaveFilters()
    {
        PlayerConfig.Profile.Shopping.SellList = SellFilter;
        PlayerConfig.Profile.Shopping.StoreList = StoreFilter;
    }

    /// <summary>
    ///     Selects the given NPC and chooses the specified dialog option.
    /// </summary>
    /// <param name="npcCodeName"></param>
    /// <param name="option"></param>
    public static void ChooseTalkOption(string npcCodeName, TalkOption option)
    {
        if (!SpawnManager.TryGetEntity<SpawnedNpcNpc>(p => p.Record.CodeName == npcCodeName, out var entity))
        {
            Log.Debug("Cannot access the NPC [" + npcCodeName + "] because it does not exist nearby.");

            return;
        }

        SelectNPC(npcCodeName);
        //CloseShop();

        var packet = new Packet(0x7046);
        packet.WriteUInt(entity.UniqueId);
        packet.WriteByte(option);

        var awaitResult = new AwaitCallback(
            response =>
            {
                return response.ReadByte() == 0x01 && response.ReadByte() == (byte)option
                    ? AwaitCallbackResult.Success
                    : AwaitCallbackResult.ConditionFailed;
            },
            0xB046
        );
        PacketManager.SendPacket(packet, PacketDestination.Server, awaitResult);
        awaitResult.AwaitResponse(1000);
    }

    /// <summary>
    ///     Stops this instance.
    /// </summary>
    public static void Stop()
    {
        Running = false;
        Finished = true;
    }
}
