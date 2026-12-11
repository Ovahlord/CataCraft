// This file is part of the CataCraft project, which is published under the MIT license.

using CataCraft.Core.Server.Protocol.Packets;
using CataCraft.Game.Entities.Object;
using CataCraft.Game.Server.Protocol.Packets;

namespace CataCraft.Game.Extensions;

public static class ClientPacketReaderExtensions
{
    extension(ref ClientPacketReader reader)
    {
        public void ReadByteSeq(ref WowGuid b, byte index)
        {
            if (b[index] != 0)
                b[index] ^= reader.ReadUInt8();
        }
    }
}
