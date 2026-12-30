using System;
using System.Collections.Generic;
using System.IO;
using RSBot.Core.Client.ReferenceObjects;
using RSBot.Core.Components;
using RSBot.Core.Objects;
using RSBot.Core.Objects.Inventory;

namespace RSBot.Core.Network.Hooks.Agent.Inventory;

internal class MallPurchaseResponseTraceHook : IPacketHook
{
    public ushort Opcode => 0xB034;

    public PacketDestination Destination => PacketDestination.Client;

    public Packet ReplacePacket(Packet packet)
    {
        var payload = packet.GetBytes();
        if (payload.Length >= 2 && payload[0] == 0x01 && payload[1] == (byte)InventoryOperation.SP_BUY_CASH_ITEM)
        {
            var body = BitConverter.ToString(payload);
            if (payload.Length < 8)
            {
                Log.Notify($"F10 mall purchase response: currency=Gift Silk, result=success, parse=truncated, body={body}");
                return packet;
            }

            var refShopGroupId = BitConverter.ToUInt16(payload, 2);
            var groupIndex = payload[4];
            var tabIndex = payload[5];
            var slotIndex = payload[6];
            var itemCount = payload[7];
            var itemSlotsStart = 8;
            var quantityOffset = itemSlotsStart + itemCount;

            if (quantityOffset + sizeof(ushort) > payload.Length)
            {
                Log.Notify(
                    $"F10 mall purchase response: currency=Gift Silk, result=success, refShopGroupId={refShopGroupId}, group={groupIndex}, tab={tabIndex}, slot={slotIndex}, itemCount={itemCount}, parse=truncated, body={body}"
                );
                return packet;
            }

            var itemSlots = itemCount == 0 ? Array.Empty<byte>() : new byte[itemCount];
            if (itemCount > 0)
                Array.Copy(payload, itemSlotsStart, itemSlots, 0, itemCount);

            var quantity = BitConverter.ToUInt16(payload, quantityOffset);
            var trailingOffset = quantityOffset + sizeof(ushort);
            var trailingLength = payload.Length - trailingOffset;
            var trailingBytes = trailingLength == 0 ? Array.Empty<byte>() : new byte[trailingLength];
            if (trailingLength > 0)
                Array.Copy(payload, trailingOffset, trailingBytes, 0, trailingLength);

            Log.Notify(
                $"F10 mall purchase response: currency=Gift Silk, result=success, refShopGroupId={refShopGroupId}, group={groupIndex}, tab={tabIndex}, slot={slotIndex}, inventoryItemCount={itemCount}, inventorySlots={BitConverter.ToString(itemSlots)}, quantity={quantity}, trailingOffset={trailingOffset}, trailingHex={BitConverter.ToString(trailingBytes)}, body={body}"
            );

            if (MallShoppingManager.PurchaseInProgress && TryTranslatePurchaseToInventoryUpdates(packet, payload, refShopGroupId, groupIndex, tabIndex, slotIndex, itemSlots, quantity, trailingOffset))
                return null;
        }
        else if (payload.Length >= 3 && payload[0] != 0x01)
        {
            var errorCode = payload[1] | (payload[2] << 8);
            Log.Warn($"Inventory operation rejection response: opcode=0x{packet.Opcode:X4}, error=0x{errorCode:X4}, body={BitConverter.ToString(payload)}");
        }

        return packet;
    }

    private static bool TryTranslatePurchaseToInventoryUpdates(
        Packet originalPacket,
        byte[] payload,
        ushort refShopGroupId,
        byte groupIndex,
        byte tabIndex,
        byte slotIndex,
        byte[] itemSlots,
        ushort quantity,
        int rentalDataOffset
    )
    {
        if (itemSlots.Length == 0)
            return false;

        var package = Game.ReferenceManager.GetRefPackageItemById(refShopGroupId, groupIndex, tabIndex, slotIndex);
        var item = package == null ? null : Game.ReferenceManager.GetRefItem(package.RefItemCodeName);
        if (package == null || item == null)
        {
            Log.Warn($"F10 response was not translated: reference data is missing for shop group {refShopGroupId}, group {groupIndex}, tab {tabIndex}, slot {slotIndex}.");
            return false;
        }

        var rentals = new List<byte[]>(itemSlots.Length);
        if (Game.ClientType > GameClientType.Thailand)
        {
            var offset = rentalDataOffset;
            for (var i = 0; i < itemSlots.Length; i++)
            {
                if (offset + sizeof(uint) > payload.Length)
                {
                    Log.Warn("F10 response was not translated: rental data is truncated.");
                    return false;
                }

                var rentalType = BitConverter.ToUInt32(payload, offset);
                var rentalLength = GetRentalInfoLength(rentalType);
                if (rentalLength < sizeof(uint) || offset + rentalLength > payload.Length)
                {
                    Log.Warn($"F10 response was not translated: invalid rental data for inventory slot {itemSlots[i]}.");
                    return false;
                }

                var rental = new byte[rentalLength];
                Array.Copy(payload, offset, rental, 0, rentalLength);
                rentals.Add(rental);
                offset += rentalLength;
            }
        }

        var itemAmount = package.Data;
        if (itemSlots.Length != quantity)
            itemAmount = quantity;
        if (itemAmount == 0)
            itemAmount = 1;

        var pickupPackets = new List<Packet>(itemSlots.Length);
        for (var i = 0; i < itemSlots.Length; i++)
        {
            var pickupPacket = BuildInventoryPickupPacket(item, package, itemSlots[i], (ushort)itemAmount, Game.ClientType > GameClientType.Thailand ? rentals[i] : Array.Empty<byte>());
            if (pickupPacket == null)
            {
                Log.Warn($"F10 response was not translated: unsupported inventory item type for [{package.RefPackageItemCodeName}].");
                return false;
            }

            pickupPackets.Add(pickupPacket);
        }

        Log.Debug($"Translating bot F10 purchase response into {pickupPackets.Count} standard inventory update(s) for [{package.RefPackageItemCodeName}].");
        foreach (var pickupPacket in pickupPackets)
        {
            PacketManager.SendPacket(pickupPacket, PacketDestination.Client);
            PacketManager.CallHandler(pickupPacket, PacketDestination.Client);
        }

        originalPacket.SeekRead(0, SeekOrigin.Begin);
        PacketManager.CallCallback(originalPacket);
        originalPacket.SeekRead(0, SeekOrigin.Begin);
        return true;
    }

    private static int GetRentalInfoLength(uint rentalType)
    {
        var wideTimestamps = Game.ClientType >= GameClientType.Chinese_Old && Game.ClientType != GameClientType.Rigid;
        return rentalType switch
        {
            0 => 4,
            1 => wideTimestamps ? 22 : 14,
            2 => 12,
            3 => wideTimestamps ? 32 : 20,
            _ => 4,
        };
    }

    private static Packet BuildInventoryPickupPacket(RefObjItem item, RefPackageItemScrap package, byte destinationSlot, ushort amount, byte[] rentalData)
    {
        var response = new Packet(0xB034);
        response.WriteByte(0x01);
        response.WriteByte(InventoryOperation.SP_PICK_ITEM);
        response.WriteByte(destinationSlot);

        if (Game.ClientType > GameClientType.Thailand)
            response.WriteBytes(rentalData);

        response.WriteUInt(item.ID);

        if (item.IsEquip || item.IsFellowEquip || item.IsJobEquip)
        {
            response.WriteByte(package.OptLevel);
            response.WriteLong(package.Variance);
            response.WriteUInt(package.Data);
            response.WriteByte(0);

            if (Game.ClientType > GameClientType.Thailand)
            {
                var bindingCount = Game.ClientType switch
                {
                    GameClientType.Chinese_Old or GameClientType.Chinese or GameClientType.Global or GameClientType.Turkey or GameClientType.Rigid or GameClientType.RuSro or GameClientType.Japanese or GameClientType.Taiwan => 4,
                    GameClientType.Korean or GameClientType.VTC_Game => 3,
                    _ => 2,
                };

                for (var bindingIndex = 1; bindingIndex <= bindingCount; bindingIndex++)
                    response.WriteShort((short)bindingIndex);
            }
        }
        else if (item.IsPet)
        {
            response.WriteByte((byte)InventoryItemState.Inactive);
        }
        else if (item.IsTransmonster)
        {
            response.WriteUInt(package.Data);
        }
        else if (item.IsMagicCube || item.IsSpecialtyGoodBox)
        {
            response.WriteUInt(amount);
        }
        else if (item.IsStackable)
        {
            response.WriteUShort(amount);
            if (item.TypeID3 == 11 && (item.TypeID4 == 1 || item.TypeID4 == 2))
                response.WriteByte(0);
            else if (item.TypeID3 == 14 && item.TypeID4 == 2)
                response.WriteByte(0);

            if (item.IsTrading)
                response.WriteString(Game.Player.Name);
        }
        else
        {
            return null;
        }

        return response;
    }
}
