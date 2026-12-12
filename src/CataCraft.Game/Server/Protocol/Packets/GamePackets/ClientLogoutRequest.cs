// This file is part of the CataCraft project, which is published under the MIT license.

using CataCraft.Core.Server.Networking;
using CataCraft.Core.Server.Protocol.Packets;
using CataCraft.Game.Server.Networking;

namespace CataCraft.Game.Server.Protocol.Packets.GamePackets;

public class ClientLogoutRequest : IClientPacket<ClientLogoutRequest>
{
    private const int DefaultLogoutDelay = 20000; // Hardcoded in client

    public void Read(ref ClientPacketReader reader)
    {
    }

    public async ValueTask HandlePacket(WowSession session)
    {
        if (session is not GameSession gameSession)
        {
            session.Close();
            return;
        }
        ServerLogoutResponse serverLogoutResponse = new();
        gameSession.EnqueuePacket(ref serverLogoutResponse);

        if (gameSession.Player == null || gameSession.Player.MapInstance == null)
            return;

        await Task.Delay(DefaultLogoutDelay);

        gameSession.Player.MapInstance.RemoveWowObject(gameSession.Player);
        gameSession.Player.MapInstance = null;
        gameSession.Player = null;

        ServerLogoutComplete serverLogoutComplete = new();
        session.EnqueuePacket(ref serverLogoutComplete);
    }
}
