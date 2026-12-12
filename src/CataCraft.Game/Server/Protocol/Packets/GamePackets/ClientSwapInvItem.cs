// This file is part of the CataCraft project, which is published under the MIT license.

using CataCraft.Core.Server.Networking;
using CataCraft.Core.Server.Protocol.Packets;
using CataCraft.Game.Enums;
using CataCraft.Game.Server.Networking;

namespace CataCraft.Game.Server.Protocol.Packets.GamePackets;

public class ClientSwapInvItem : IClientPacket<ClientSwapInvItem>
{
    public byte Slot1 { get; set; }
    public byte Slot2 { get; set; }

    public void Read(ref ClientPacketReader reader)
    {
        Slot2 = reader.ReadUInt8();
        Slot1 = reader.ReadUInt8();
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

        gameSession.Player.Inventory.SwapItem(InventorySlot.BackPack, Slot1, InventorySlot.BackPack, Slot2);

        return ValueTask.CompletedTask;
    }
}
