// This file is part of the CataCraft project, which is published under the MIT license.

using CataCraft.Core.Server.Networking;
using CataCraft.Core.Server.Protocol.Packets;
using CataCraft.Database.Realm;
using CataCraft.Database.Realm.Entities;
using CataCraft.Game.Entities;
using CataCraft.Game.Entities.Object;
using CataCraft.Game.Entities.Object.Unit.Player;
using CataCraft.Game.Extensions;
using CataCraft.Game.Server.Networking;
using CataCraft.Game.World.Map;
using Microsoft.EntityFrameworkCore;

namespace CataCraft.Game.Server.Protocol.Packets.GamePackets;

public class ClientPlayerLogin : IClientPacket<ClientPlayerLogin>
{
    public WowGuid PlayerGUID { get; private set; } = new();

    public void Read(ref ClientPacketReader reader)
    {
        WowGuid playerGUID = new();
        playerGUID[2] = reader.ReadBit();
        playerGUID[3] = reader.ReadBit();
        playerGUID[0] = reader.ReadBit();
        playerGUID[6] = reader.ReadBit();
        playerGUID[4] = reader.ReadBit();
        playerGUID[5] = reader.ReadBit();
        playerGUID[1] = reader.ReadBit();
        playerGUID[7] = reader.ReadBit();

        reader.ReadByteSeq(ref playerGUID, 2);
        reader.ReadByteSeq(ref playerGUID, 7);
        reader.ReadByteSeq(ref playerGUID, 0);
        reader.ReadByteSeq(ref playerGUID, 3);
        reader.ReadByteSeq(ref playerGUID, 5);
        reader.ReadByteSeq(ref playerGUID, 6);
        reader.ReadByteSeq(ref playerGUID, 1);
        reader.ReadByteSeq(ref playerGUID, 4);

        PlayerGUID = playerGUID;
    }

    public async ValueTask HandlePacket(WowSession session)
    {
        if (session is not GameSession gameSession)
        {
            session.Close();
            return;
        }
        WowGuid playerGuid = PlayerGUID;

        Console.WriteLine($"Player {PlayerGUID} logging in.");

        await using RealmDbContext realmDb = new();
        Character? characterDbData = await realmDb.Characters
            .Include(c => c.Stats)
            .Include(c => c.CharacterData)
            .Include(c => c.Inventory).ThenInclude(i => i.Item)
            .Where(c => c.Id == playerGuid.Counter
                        && c.RealmId == gameSession.Realm.RealmId
                        && c.GameAccountId == gameSession.GameAccountId)
            .AsNoTracking()
            .FirstOrDefaultAsync();

        if (characterDbData == null)
        {
            session.Close();
            return;
        }

        MapInstance? instance = await gameSession.Realm.World.GetInstanceForMapIdAsync(characterDbData.Stats.MapId);
        if (instance == null)
        {
            session.Close();
            return;
        }

        // Attempt to pick up the already existing player toon in case of a disconnect
        if (!instance.TryGetPlayer(playerGuid, out Player? player))
        {
            player = EntityFactory.CreatePlayer((int)playerGuid.Counter);
            player.InitializeFromData(characterDbData);
            Console.WriteLine("Created new player object for login");
        }
        else
        {
            Console.WriteLine("Picked up existing player object for login");
        }

        if (!instance.AddWowObject(player))
        {
            session.Close();
            return;
        }

        player.Session = gameSession;
        gameSession.Player = player;
        gameSession.Player.MapInstance = instance;

        // Player has been successfully added to the map instance. Verify world login
        SendLoginVerifyWorld(gameSession, player);

        // Send the per-character data times
        SendCharacterDataTimes(gameSession,  characterDbData);

        // Send the tutorial flags
        SendTutorialFlags(gameSession);

        // Set the game time speed
        SendSetTimeSpeed(gameSession);

        // Send the feature status
        SendFeatureSystemStatus(gameSession);
    }

    private static void SendLoginVerifyWorld(GameSession session, Player player)
    {
        if (player.MapInstance == null)
            return;

        ServerLoginVerifiyWorld loginVerifyWorld = new(player.MovementStatus.Position, player.MovementStatus.Facing, player.MapInstance.MapRecId);
        session.EnqueuePacket(ref loginVerifyWorld);
    }

    private static void SendCharacterDataTimes(GameSession session, Character characterData)
    {
        ServerAccountDataTimes accountDataTimes = new(characterData.CharacterData);
        session.EnqueuePacket(ref accountDataTimes);
    }

    private static void SendTutorialFlags(GameSession session)
    {
        ServerTutorialFlags serverTutorialFlags = new(session.TutorialBits);
        session.EnqueuePacket(ref serverTutorialFlags);
    }

    private static void SendSetTimeSpeed(GameSession session)
    {
        ServerLoginSetTimeSpeed loginSetTimeSpeed = new();
        session.EnqueuePacket(ref loginSetTimeSpeed);
    }

    private static void SendFeatureSystemStatus(GameSession session)
    {
        ServerFeatureSystemStatus featureSystemStatus = new();
        session.EnqueuePacket(ref featureSystemStatus);
    }
}
