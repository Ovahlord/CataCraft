// This file is part of the CataCraft project, which is published under the MIT license.

using CataCraft.Core.Server.Networking;
using CataCraft.Core.Server.Protocol.Packets;
using CataCraft.Game.Server.Networking;

namespace CataCraft.Game.Server.Protocol.Packets.GamePackets;

public class ClientTutorialClear : IClientPacket<ClientTutorialClear>
{
    public void Read(ref ClientPacketReader reader)
    {
    }

    public ValueTask HandlePacket(WowSession session)
    {
        if (session is not GameSession gameSession)
        {
            session.Close();
            return ValueTask.CompletedTask;
        }

        Array.Fill(gameSession.TutorialBits, 0xFFFFFFFF);
        return ValueTask.CompletedTask;
    }
}
