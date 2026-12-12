// This file is part of the CataCraft project, which is published under the MIT license.

using CataCraft.Core.Server.Networking;
using CataCraft.Core.Server.Protocol.Packets;
using CataCraft.Game.Enums;
using CataCraft.Game.Server.Networking;

namespace CataCraft.Game.Server.Protocol.Packets.GamePackets;

public class ClientAutoEquipItem : IClientPacket<ClientAutoEquipItem>
{
    public byte Slot { get; set; }
    public byte PackSlot { get; set; }

    public void Read(ref ClientPacketReader reader)
    {
        Slot = reader.ReadUInt8();
        PackSlot = reader.ReadUInt8();
    }

    public ValueTask HandlePacket(WowSession session)
    {
        if (session is not GameSession gameSession)
        {
            session.Close();
            return ValueTask.CompletedTask;
        }

        if (gameSession.Player == null)
            return ValueTask.CompletedTask;

        gameSession.Player.Inventory.AutoEquipItem((InventorySlot)Slot, PackSlot);

        return ValueTask.CompletedTask;
    }
}
