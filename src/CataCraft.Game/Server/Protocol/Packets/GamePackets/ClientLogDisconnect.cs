// This file is part of the CataCraft project, which is published under the MIT license.

using CataCraft.Core.Server.Networking;
using CataCraft.Core.Server.Protocol.Packets;
using CataCraft.Game.Enums;

namespace CataCraft.Game.Server.Protocol.Packets.GamePackets;

public class ClientLogDisconnect : IClientPacket<ClientLogDisconnect>
{
    public LogDisconnectReason Reason { get; private set; }

    public void Read(ref ClientPacketReader reader)
    {
        Reason = (LogDisconnectReason)reader.ReadUInt32();
    }

    public ValueTask HandlePacket(WowSession session)
    {
        Console.WriteLine($"Session for account {session.AccountName} disconnected for reason: {Reason}");

        return ValueTask.CompletedTask;
    }
}
