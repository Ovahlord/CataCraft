// This file is part of the CataCraft project, which is published under the MIT license.

using CataCraft.Core.Server.Networking;
using CataCraft.Core.Server.Protocol.Packets;
using CataCraft.Database.Realm;
using CataCraft.Game.Enums;
using CataCraft.Game.Realm;
using CataCraft.Game.Server.Networking;
using CataCraft.Game.Server.Protocol.Packets.GruntPackets.SubStructures;

namespace CataCraft.Game.Server.Protocol.Packets.GruntPackets;

public class ClientRealmList : IClientPacket<ClientRealmList>
{
    public const int PayloadSize = 4;

    public void Read(ref ClientPacketReader reader)
    {
        reader.ReadInt32(); // Padding
    }

    public async ValueTask HandlePacket(WowSession session)
    {
        if (session is not GruntSession gruntSession)
        {
            session.Close();
            return;
        }

        if (gruntSession.GruntAuthenticationState != GruntAuthenticationState.Authenticated)
        {
            session.Close();
            return;
        }

        gruntSession.GruntAuthenticationState = GruntAuthenticationState.RequestingRealmList;

        await using RealmDbContext realmDb = new();
        var realmCharacters = realmDb.Characters
            .Select(c => new { c.GameAccountId, c.RealmId })
            .Where(c => c.GameAccountId == session.GameAccountId);

        ServerRealmList realmList = new();
        foreach (var realm in RealmManager.Realms.Values)
        {
            RealmListRealm realmEntry = new()
            {
                Type = realm.Type,
                Locked = realm.LockedForNewPlayers,
                Name =  realm.RealmName,
                Address = realm.EntryIpEndpoint.ToString(),
                Population = realm.Population,
                RealmCategory = realm.RealmCategory,
                RealmId = realm.RealmId,
                NumCharacters = (byte)realmCharacters.Count(rc => rc.RealmId == realm.RealmId)
            };

            if (realm.RecommendedForNewPlayers)
                realmEntry.Flags |= RealmFlags.NewPlayers;

            if (!realm.Online)
                realmEntry.Flags |= RealmFlags.Offline;

            if (realm.IsFull)
                realmEntry.Flags |= RealmFlags.Full;

            realmList.Realms.Add(realmEntry);
        }

        session.EnqueuePacket(ref realmList);

        // Reset state back to authenticated to allow new realm list requests
        gruntSession.GruntAuthenticationState = GruntAuthenticationState.Authenticated;
    }
}
