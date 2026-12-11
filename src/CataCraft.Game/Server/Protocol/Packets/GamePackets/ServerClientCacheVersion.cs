// This file is part of the CataCraft project, which is published under the MIT license.

using CataCraft.Core.Server.Protocol.Packets;
using CataCraft.Game.Enums;

namespace CataCraft.Game.Server.Protocol.Packets.GamePackets;

public ref struct ServerClientCacheVersion : IServerPacket
{
    public int Opcode => (int)GameServerOpcodes.SMSG_CLIENT_CACHE_VERSION;

    public int Version { get; set; }

    public ServerClientCacheVersion()
    {
    }

    public ServerClientCacheVersion(int version)
    {
        Version = version;
    }

    public void Write(ref ServerPacketWriter writer)
    {
        writer.WriteInt32(Version);
    }
}
