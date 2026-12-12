// This file is part of the CataCraft project, which is published under the MIT license.

using System.Buffers;
using CataCraft.Core.Server.Networking;
using CataCraft.Core.Server.Protocol.Packets;
using CataCraft.Core.Utils;
using CataCraft.Database.Login;
using CataCraft.Database.Login.Entities;
using CataCraft.Database.Realm;
using CataCraft.Database.Realm.Entities;
using CataCraft.Game.Enums;
using CataCraft.Game.Server.Networking;
using Microsoft.EntityFrameworkCore;

namespace CataCraft.Game.Server.Protocol.Packets.GamePackets;

public class ClientUpdateAccountData : IClientPacket<ClientUpdateAccountData>
{
    public AccountDataType DataType { get; private set; }
    public DateTimeOffset Time { get; private set; }
    public int Size { get; private set; }
    public byte[] Data { get; private set; } = [];

    public void Read(ref ClientPacketReader reader)
    {
        DataType = (AccountDataType)reader.ReadInt32();
        Time = DateTimeOffset.FromUnixTimeSeconds(reader.ReadUInt32());
        Size = reader.ReadInt32();

        if (Size == 0)
        {
            Data = [];
            return;
        }

        Data = new byte[Size];
        ZLib.InflateData(reader.ReadBytes((int)reader.UnreadBytes), Data);
    }

    public async ValueTask HandlePacket(WowSession session)
    {
        if (session is not GameSession gameSession)
        {
            session.Close();
            return;
        }

        if (!Enum.IsDefined(DataType))
        {
            session.Close();
            return;
        }

        switch (DataType)
        {
            // Per character data is indexed by character
            case AccountDataType.PerCharacterConfigCache:
            case AccountDataType.PerCharacterBindingsCache:
            case AccountDataType.PerCharacterMacrosCache:
            case AccountDataType.PerCharacterLayoutCache:
            case AccountDataType.PerCharacterChatCache:
                {
                    if (gameSession.Player == null)
                        return;

                    await using RealmDbContext realmDb = new();
                    CharacterData? characterData = await realmDb.CharacterDataEntries
                        .FirstOrDefaultAsync(cd => cd.CharacterId == gameSession.Player.Guid.Counter &&
                                                   cd.Id == (int)DataType);

                    if (characterData == null)
                    {
                        realmDb.CharacterDataEntries.Add(new CharacterData()
                        {
                            CharacterId = (int)gameSession.Player.Guid.Counter,
                            Id = (int)DataType,
                            Data = Data,
                            Time = Time
                        });
                    }
                    else
                    {
                        characterData.Data = Data;
                        characterData.Time = Time;
                    }

                    await realmDb.SaveChangesAsync();
                    break;
                }
            default:
                {
                    // Global account data is account wide
                    await using LoginDbContext loginDb = new();
                    GameAccountData? accountData = await loginDb.GameAccountDataEntries
                        .FirstOrDefaultAsync(ga => ga.GameAccountId == session.GameAccountId && ga.Id == (int)DataType);

                    if (accountData == null)
                    {
                        loginDb.GameAccountDataEntries.Add(new GameAccountData()
                        {
                            GameAccountId = session.GameAccountId,
                            Id = (int)DataType,
                            Data = Data,
                            Time = Time
                        });
                    }
                    else
                    {
                        accountData.Data = Data;
                        accountData.Time = Time;
                    }

                    await loginDb.SaveChangesAsync();
                    break;
                }
        }


        ServerUpdateAccountDataComplete updateAccountDataComplete = new()
        {
            DataType = DataType,
            Result = 0
        };

        session.EnqueuePacket(ref updateAccountDataComplete);
    }
}
