// This file is part of the CataCraft project, which is published under the MIT license.

using CataCraft.Core.Server.Networking;
using CataCraft.Core.Server.Protocol.Packets;
using CataCraft.Database.Login;
using CataCraft.Database.Login.Entities;
using CataCraft.Game.Enums;

namespace CataCraft.Game.Server.Protocol.Packets.GamePackets;

public class ClientRequestAccountData : IClientPacket<ClientRequestAccountData>
{
    public AccountDataType DataType { get; private set; }

    public void Read(ref ClientPacketReader reader)
    {
        DataType = (AccountDataType)reader.ReadUInt32();
    }

    public async ValueTask HandlePacket(WowSession session)
    {
        if (!Enum.IsDefined(DataType))
        {
            session.Close();
            return;
        }

        await using LoginDbContext loginDb = new();
        GameAccountData? data = loginDb.GameAccountDataEntries.FirstOrDefault(gad => gad.GameAccountId == session.GameAccountId);
        if (data == null)
        {
            ServerUpdateAccountData serverUpdateAccountData = new()
            {
                DataType =  DataType,
                Time = DateTimeOffset.UnixEpoch,
                Data = []
            };

            session.EnqueuePacket(ref serverUpdateAccountData);
        }
        else
        {
            ServerUpdateAccountData serverUpdateAccountData = new()
            {
                DataType =  DataType,
                Time = data.Time,
                Data = data.Data
            };

            session.EnqueuePacket(ref serverUpdateAccountData);
        }
    }
}
