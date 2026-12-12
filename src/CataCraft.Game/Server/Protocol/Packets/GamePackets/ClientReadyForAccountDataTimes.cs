// This file is part of the CataCraft project, which is published under the MIT license.

using CataCraft.Core.Server.Networking;
using CataCraft.Core.Server.Protocol.Packets;
using CataCraft.Database.Login;
using CataCraft.Game.Enums;
using Microsoft.EntityFrameworkCore;

namespace CataCraft.Game.Server.Protocol.Packets.GamePackets;

public class ClientReadyForAccountDataTimes : IClientPacket<ClientReadyForAccountDataTimes>
{
    private const int GlobalCacheMask = 0x01 | 0x04 | 0x10;

    public void Read(ref ClientPacketReader reader)
    {
    }

    public async ValueTask HandlePacket(WowSession session)
    {
        await using LoginDbContext loginDb = new();
        var gameAccountData = await loginDb.GameAccountDataEntries
            .Where(gad => gad.GameAccountId == session.GameAccountId)
            .Select(gad => new { gad.Id, gad.Time }).ToDictionaryAsync(k => k.Id, v => v.Time);

        // Sanitize the result to make sure we send the expected amount of times
        for (int i = 0; i < (int)AccountDataType.Max; ++i)
        {
            if ((GlobalCacheMask & (1 << i)) == 0)
            {
                gameAccountData.Remove(i);
                continue;
            }

            gameAccountData.TryAdd(i, DateTimeOffset.UnixEpoch);
        }

        ServerAccountDataTimes accountDataTimes = new()
        {
            ServerTime = DateTimeOffset.Now,
            Mask = GlobalCacheMask,
            AccountTimes = gameAccountData
                .OrderBy(gad => gad.Key)
                .Select(gad => gad.Value)
                .ToList()
        };

        session.EnqueuePacket(ref accountDataTimes);
    }
}
