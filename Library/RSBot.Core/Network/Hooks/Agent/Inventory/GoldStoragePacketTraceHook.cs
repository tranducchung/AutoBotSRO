using System;

namespace RSBot.Core.Network.Hooks.Agent.Inventory;

internal class GoldStoragePacketTraceHook : IPacketHook
{
    public ushort Opcode => 0x7034;

    public PacketDestination Destination => PacketDestination.Server;

    public Packet ReplacePacket(Packet packet)
    {
        var payload = packet.GetBytes();
        if (payload.Length > 0 && payload[0] is 0x0B or 0x0C)
            Log.Notify($"Client storage-gold request: opcode=0x{packet.Opcode:X4}, body={BitConverter.ToString(payload)}");

        return packet;
    }
}
