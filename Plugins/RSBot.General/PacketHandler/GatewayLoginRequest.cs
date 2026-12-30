using System;
using RSBot.Core;
using RSBot.Core.Network;
using RSBot.General.Components;

namespace RSBot.General.PacketHandler;

internal class GatewayLoginRequest : IPacketHandler
{
    /// <summary>
    ///     Gets the opcode.
    /// </summary>
    /// <value>
    ///     The opcode.
    /// </value>
    public ushort Opcode => 0x6102;

    /// <summary>
    ///     Gets the destination.
    /// </summary>
    /// <value>
    ///     The destination.
    /// </value>
    public PacketDestination Destination => PacketDestination.Server;

    /// <summary>
    ///     Replaces the packet and returns a new packet.
    /// </summary>
    /// <param name="packet"></param>
    /// <returns></returns>
    public void Invoke(Packet packet)
    {
        var locale = packet.ReadByte();
        var username = packet.ReadString();
        var password = packet.ReadString();

        if (
            (packet.Opcode == 0x610A && Game.ClientType == GameClientType.Turkey)
            || Game.ClientType == GameClientType.VTC_Game
            || Game.ClientType == GameClientType.RuSro
            || Game.ClientType == GameClientType.Japanese
            || Game.ClientType == GameClientType.Taiwan
        )
            Game.MacAddress = packet.ReadBytes(6); //reassigned in case of manual login when auto is enabled

        var shardId = packet.ReadUShort();

        if (Game.ClientType == GameClientType.Chinese)
        {
            if (packet.Remaining >= 8)
            {
                packet.ReadUInt(); // verify_result
                var ticketLength = packet.ReadUInt();

                if (ticketLength <= packet.Remaining)
                    packet.ReadBytes((int)ticketLength); // ticket
            }
        }
        else if (Game.ClientType >= GameClientType.Chinese)
            packet.ReadByte(); // channel

        var selectedAccount = Accounts.SavedAccounts?.Find(account =>
            account.Username == GlobalConfig.Profile.Bot.AutoLoginAccountUsername
        );
        var credentialsMatchConfiguredAccount =
            selectedAccount != null
            && string.Equals(username, selectedAccount.Username, StringComparison.Ordinal)
            && string.Equals(password, selectedAccount.Password, StringComparison.Ordinal);

        Log.Debug(
            $"Gateway login diagnostic: client request observed; clientType={Game.ClientType}, opcode=0x{packet.Opcode:X4}, locale={locale}, serverId={shardId}, bodyLength={packet.Length}, usernameLength={System.Text.Encoding.GetEncoding(1254).GetByteCount(username)}, passwordLength={System.Text.Encoding.GetEncoding(1254).GetByteCount(password)}, remainingBytes={packet.Remaining}, credentialsMatchConfiguredAccount={credentialsMatchConfiguredAccount}, macIncluded={Game.ClientType == GameClientType.Turkey || Game.ClientType == GameClientType.VTC_Game || Game.ClientType == GameClientType.RuSro || Game.ClientType == GameClientType.Japanese || Game.ClientType == GameClientType.Taiwan}. Credential and identity contents omitted."
        );
        Serverlist.SetJoining(shardId);
    }
}
