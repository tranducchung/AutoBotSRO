using System;
using System.Collections.Generic;
using System.Text;
using RSBot.Core.Components;
using RSBot.Core.Objects.Inventory;

namespace RSBot.Core.Network.Hooks.Agent.Inventory;

internal class MallPurchaseRequestTraceHook : IPacketHook
{
    public ushort Opcode => 0x7034;

    public PacketDestination Destination => PacketDestination.Server;

    public Packet ReplacePacket(Packet packet)
    {
        var payload = packet.GetBytes();
        if (payload.Length == 0 || payload[0] != (byte)InventoryOperation.SP_BUY_CASH_ITEM)
            return packet;

        var body = BitConverter.ToString(payload);
        if (payload.Length < 8)
        {
            Log.Notify($"F10 mall purchase request: currency=Gift Silk, parse=truncated, body={body}");
            return packet;
        }

        var refShopGroupId = BitConverter.ToUInt16(payload, 1);
        var groupIndex = payload[3];
        var tabIndex = payload[4];
        var slotIndex = payload[5];
        var codeNameLength = BitConverter.ToUInt16(payload, 6);
        var codeNameStart = 8;
        var tailStart = codeNameStart + codeNameLength;

        if (tailStart > payload.Length)
        {
            Log.Notify(
                $"F10 mall purchase request: currency=Gift Silk, refShopGroupId={refShopGroupId}, group={groupIndex}, tab={tabIndex}, slot={slotIndex}, codeNameLength={codeNameLength}, parse=truncated, body={body}"
            );
            return packet;
        }

        var codeName = Encoding.ASCII.GetString(payload, codeNameStart, codeNameLength);
        var tailLength = payload.Length - tailStart;
        var tail = tailLength == 0 ? Array.Empty<byte>() : new byte[tailLength];
        if (tailLength > 0)
            Array.Copy(payload, tailStart, tail, 0, tailLength);

        var tailDwords = new List<string>();
        for (var offset = tailStart; offset + sizeof(uint) <= payload.Length; offset++)
        {
            var value = BitConverter.ToUInt32(payload, offset);
            tailDwords.Add($"@{offset}:0x{value:X8}({value})");
        }

        if (tailLength >= 14)
        {
            MallShoppingManager.ObserveClientPurchase(
                codeName,
                BitConverter.ToUInt32(payload, payload.Length - sizeof(uint)),
                packet.Encrypted,
                packet.Massive
            );
        }

        Log.Notify(
            $"F10 mall purchase request: encrypted={packet.Encrypted}, massive={packet.Massive}, currency=Gift Silk, opcode=0x{packet.Opcode:X4}, operation=0x{payload[0]:X2}, refShopGroupId={refShopGroupId}, group={groupIndex}, tab={tabIndex}, slot={slotIndex}, itemCode={codeName}, tailOffset={tailStart}, tailHex={BitConverter.ToString(tail)}, tailUInt32LE=[{string.Join(",", tailDwords)}], body={body}"
        );

        return packet;
    }
}
