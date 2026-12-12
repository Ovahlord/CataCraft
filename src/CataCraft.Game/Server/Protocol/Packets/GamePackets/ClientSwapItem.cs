// This file is part of the CataCraft project, which is published under the MIT license.

using CataCraft.Core.Server.Networking;
using CataCraft.Core.Server.Protocol.Packets;
using CataCraft.Game.Enums;
using CataCraft.Game.Server.Networking;

namespace CataCraft.Game.Server.Protocol.Packets.GamePackets;

public class ClientSwapItem : IClientPacket<ClientSwapItem>
{
    // Source
    public byte SlotA { get; set; }
    public byte ContainerSlotA { get; set; }

    // Target
    public byte SlotB { get; set; }
    public byte ContainerSlotB { get; set; }

    public void Read(ref ClientPacketReader reader)
    {
        ContainerSlotB = reader.ReadUInt8();
        SlotB = reader.ReadUInt8();

        ContainerSlotA = reader.ReadUInt8();
        SlotA = reader.ReadUInt8();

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

        gameSession.Player.Inventory.SwapItem((InventorySlot)ContainerSlotA, SlotA, (InventorySlot)ContainerSlotB, SlotB);

        return ValueTask.CompletedTask;
    }
}
