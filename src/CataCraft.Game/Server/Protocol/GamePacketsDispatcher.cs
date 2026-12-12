// This file is part of the CataCraft project, which is published under the MIT license.

using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using CataCraft.Core.Server.Protocol.Packets;
using CataCraft.Game.Enums;
using CataCraft.Game.Server.Protocol.Packets.GamePackets;

namespace CataCraft.Game.Server.Protocol;

public static class GamePacketsDispatcher
{
    private static readonly FrozenDictionary<GameClientOpcodes, Func<IClientPacket>> s_PacketPools = new Dictionary<GameClientOpcodes, Func<IClientPacket>>()
        {
            { GameClientOpcodes.CMSG_AUTH_SESSION, IClientPacket<ClientAuthSession>.Rent },
            { GameClientOpcodes.CMSG_ENUM_CHARACTERS, IClientPacket<ClientEnumCharacters>.Rent },
            { GameClientOpcodes.CMSG_LOG_DISCONNECT, IClientPacket<ClientLogDisconnect>.Rent },
            { GameClientOpcodes.CMSG_CREATE_CHARACTER, IClientPacket<ClientCreateCharacter>.Rent },
            { GameClientOpcodes.CMSG_PLAYER_LOGIN, IClientPacket<ClientPlayerLogin>.Rent },
            { GameClientOpcodes.CMSG_CHAR_DELETE, IClientPacket<ClientCharDelete>.Rent },
            { GameClientOpcodes.CMSG_SET_ACTIVE_MOVER, IClientPacket<ClientSetActiveMover>.Rent },
            { GameClientOpcodes.CMSG_QUERY_PLAYER_NAME, IClientPacket<ClientQueryPlayerName>.Rent },
            { GameClientOpcodes.CMSG_READY_FOR_ACCOUNT_DATA_TIMES, IClientPacket<ClientReadyForAccountDataTimes>.Rent },
            { GameClientOpcodes.CMSG_PING, IClientPacket<ClientPing>.Rent },
            { GameClientOpcodes.CMSG_UPDATE_ACCOUNT_DATA, IClientPacket<ClientUpdateAccountData>.Rent },
            { GameClientOpcodes.CMSG_REQUEST_ACCOUNT_DATA, IClientPacket<ClientRequestAccountData>.Rent },
            { GameClientOpcodes.CMSG_LOGOUT_REQUEST, IClientPacket<ClientLogoutRequest>.Rent },
            { GameClientOpcodes.CMSG_TUTORIAL_FLAG, IClientPacket<ClientTutorialFlag>.Rent },
            { GameClientOpcodes.CMSG_TUTORIAL_CLEAR, IClientPacket<ClientTutorialClear>.Rent },
            { GameClientOpcodes.CMSG_TUTORIAL_RESET, IClientPacket<ClientTutorialReset>.Rent },
            { GameClientOpcodes.CMSG_SWAP_ITEM, IClientPacket<ClientSwapItem>.Rent },
            { GameClientOpcodes.CMSG_SWAP_INV_ITEM, IClientPacket<ClientSwapInvItem>.Rent },
            { GameClientOpcodes.CMSG_AUTOEQUIP_ITEM, IClientPacket<ClientAutoEquipItem>.Rent }
        }.ToFrozenDictionary();

    public static bool TryGetPacketInstance(GameClientOpcodes opcode, [NotNullWhen(true)] out IClientPacket? packet)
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
