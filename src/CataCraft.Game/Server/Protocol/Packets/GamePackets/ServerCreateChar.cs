// This file is part of the CataCraft project, which is published under the MIT license.

using CataCraft.Core.Server.Protocol.Packets;
using CataCraft.Game.Enums;

namespace CataCraft.Game.Server.Protocol.Packets.GamePackets;

public struct ServerCreateChar : IServerPacket
{
    public int Opcode => (int)GameServerOpcodes.SMSG_CREATE_CHAR;

    public ResponseCodes Code { get; set; }

    public ServerCreateChar()
    {
    }

    public ServerCreateChar(ResponseCodes code)
    {
        Code = code;
    }

    public void Write(ref ServerPacketWriter writer)
    {
        writer.WriteUInt8((byte)Code);
    }
}
