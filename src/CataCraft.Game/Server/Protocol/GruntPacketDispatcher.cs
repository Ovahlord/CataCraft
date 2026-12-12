// This file is part of the CataCraft project, which is published under the MIT license.

using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using CataCraft.Core.Server.Protocol.Packets;
using CataCraft.Game.Enums;
using CataCraft.Game.Server.Protocol.Packets.GruntPackets;

namespace CataCraft.Game.Server.Protocol;


public static class GruntPacketDispatcher
{

    private static readonly FrozenDictionary<GruntOpcodes, Func<IClientPacket>> s_PacketPools = new Dictionary<GruntOpcodes,  Func<IClientPacket>>()
    {
        { GruntOpcodes.AuthLogonChallenge, IClientPacket<ClientAuthLogonChallenge>.Rent },
        { GruntOpcodes.AuthLogonProof, IClientPacket<ClientAuthLogonProof>.Rent },
        { GruntOpcodes.RealmList, IClientPacket<ClientRealmList>.Rent }
    }.ToFrozenDictionary();

    public static bool TryGetPacketInstance(GruntOpcodes opcode, [NotNullWhen(true)] out IClientPacket? packet)
    {
        if (!s_PacketPools.TryGetValue(opcode, out Func<IClientPacket>? pool))
        {
            packet = null;
            return false;
        }

        packet = pool();
        return true;
    }
}
