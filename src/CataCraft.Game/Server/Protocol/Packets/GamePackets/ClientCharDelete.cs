// This file is part of the CataCraft project, which is published under the MIT license.

using CataCraft.Core.Server.Networking;
using CataCraft.Core.Server.Protocol.Packets;
using CataCraft.Database.Realm;
using CataCraft.Database.Realm.Entities;
using CataCraft.Game.Entities.Object;
using CataCraft.Game.Enums;
using CataCraft.Game.Server.Networking;
using Microsoft.EntityFrameworkCore;

namespace CataCraft.Game.Server.Protocol.Packets.GamePackets;

public class ClientCharDelete : IClientPacket<ClientCharDelete>
{
    public WowGuid Guid { get; set; } = new();

    public void Read(ref ClientPacketReader reader)
    {
        Guid = reader.ReadUInt64();
    }

    public async ValueTask HandlePacket(WowSession session)
    {
        if (session is not GameSession gameSession)
        {
            session.Close();
            return;
        }

        await using RealmDbContext realmDb = new();
        uint characterId = Guid.Counter;

        Character? character = await realmDb.Characters
            .FirstOrDefaultAsync(c => c.Id == characterId);

        if (character == null ||
            character.RealmId != gameSession.Realm.RealmId ||
            character.GameAccountId != gameSession.GameAccountId)
        {
            SendCharDeleteResponse(ResponseCodes.CharDeleteFailed, gameSession);
            return;
        }

        // Delete character
        realmDb.Characters.Remove(character);

        // Update the list index of the remaining characters
        byte listPosition = character.ListPositionIndex;
        List<Character> trailingCharacters = await realmDb.Characters
            .Where(c => c.ListPositionIndex > listPosition
                         && c.RealmId == gameSession.Realm.RealmId
                         && c.GameAccountId == gameSession.GameAccountId)
            .ToListAsync();

        foreach (Character realmCharacter in trailingCharacters)
        {
            realmCharacter.ListPositionIndex -= 1;
        }

        try
        {
            // Save all changes to the database
            await realmDb.SaveChangesAsync();
            SendCharDeleteResponse(ResponseCodes.CharDeleteSuccess, gameSession);
        }
        catch (Exception)
        {
            SendCharDeleteResponse(ResponseCodes.CharDeleteFailed, gameSession);
        }
    }

    private static void SendCharDeleteResponse(ResponseCodes response, GameSession session)
    {
        ServerDeleteChar deleteChar = new(response);
        session.EnqueuePacket(ref deleteChar);
    }
}
