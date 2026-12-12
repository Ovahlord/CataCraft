// This file is part of the CataCraft project, which is published under the MIT license.

using CataCraft.Core.Server.Networking;
using CataCraft.Core.Server.Protocol.Packets;
using CataCraft.Game.Entities.Object;
using CataCraft.Game.Enums;

namespace CataCraft.Game.Server.Protocol.Packets.GamePackets;

public class ClientQueryPlayerName : IClientPacket<ClientQueryPlayerName>
{
    public WowGuid Player { get; private set; }

    public void Read(ref ClientPacketReader reader)
    {
        Player = reader.ReadUInt64();
    }

    public ValueTask HandlePacket(WowSession session)
    {
        ServerQueryPlayerNameResponse playerNameResponse = new()
        {
            Player = Player,
            Result = 0,
            Data = new()
            {
                Name = "Test",
                RealmName = string.Empty,
                ClassID = 11,
                Level = 1,
                Race = (byte)ChrRace.Nightelf
            }
        };

        session.EnqueuePacket(ref playerNameResponse);

        return ValueTask.CompletedTask;
    }
}
