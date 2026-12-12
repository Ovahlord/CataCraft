// This file is part of the CataCraft project, which is published under the MIT license.

using CataCraft.Core.Server.Networking;
using CataCraft.Core.Server.Protocol.Packets;
using CataCraft.Game.Server.Networking;

namespace CataCraft.Game.Server.Protocol.Packets.GamePackets;

public class ClientTutorialFlag : IClientPacket<ClientTutorialFlag>
{
    public uint TutorialBit { get; private set; }

    public void Read(ref ClientPacketReader reader)
    {
        TutorialBit = reader.ReadUInt32();

    }

    public ValueTask HandlePacket(WowSession session)
    {
        if (session is not GameSession gameSession)
        {
            session.Close();
            return ValueTask.CompletedTask;
        }

        byte tutorialIndex = (byte)(TutorialBit >> 5);
        if (tutorialIndex > 7)
        {
            session.Close();
            return  ValueTask.CompletedTask;
        }

        uint tutorialFlag = 1u << (int)(TutorialBit & 0x1F);
        gameSession.TutorialBits[tutorialIndex] |= tutorialFlag;
        return ValueTask.CompletedTask;
    }
}
