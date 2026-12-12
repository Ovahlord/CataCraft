// This file is part of the CataCraft project, which is published under the MIT license.

using CataCraft.Core.Server.Networking;
using CataCraft.Core.Server.Protocol.Packets;

namespace CataCraft.Game.Server.Protocol.Packets.GamePackets;

public class ClientPing : IClientPacket<ClientPing>
{
    public uint Latency { get; private set; }
    public uint Serial { get; private set; }

    public void Read(ref ClientPacketReader reader)
    {
        Latency = reader.ReadUInt32();
        Serial = reader.ReadUInt32();
    }

    public ValueTask HandlePacket(WowSession session)
    {
        ServerPong pong = new()
        {
            Serial = Serial
        };

        session.EnqueuePacket(ref pong);

        return ValueTask.CompletedTask;
    }
}
