// This file is part of the CataCraft project, which is published under the MIT license.

using CataCraft.Core.Cryptography;
using CataCraft.Core.Server.Networking;
using CataCraft.Core.Server.Protocol.Packets;
using CataCraft.Database.Login;
using CataCraft.Database.Login.Entities;
using CataCraft.Game.Enums;
using CataCraft.Game.Server.Networking;
using CataCraft.Game.Server.Protocol.Packets.GruntPackets.SubStructures;
using Microsoft.EntityFrameworkCore;

namespace CataCraft.Game.Server.Protocol.Packets.GruntPackets;

public class ClientAuthLogonProof : IClientPacket<ClientAuthLogonProof>
{
    public const int PayloadSize = 74; // Telemetry Keys are never used so if we should get some, we assume malformed packets or hacking attempts

    public byte[] A { get; private set; } = [];
    public byte[] ClientM { get; private set; } = [];
    public byte[] CrcHash { get; private set; }  = [];
    public TelemetryKey[] TelemetryKeys { get; private set; } = [];
    public SecurityFlags SecurityFlag { get; private set; }

    public void Read(ref ClientPacketReader reader)
    {
        A = reader.ReadBytes(32);
        ClientM = reader.ReadBytes(20);
        CrcHash = reader.ReadBytes(20);
        byte telemetryCount = reader.ReadUInt8();
        if (telemetryCount > 0)
        {
            TelemetryKeys = new TelemetryKey[telemetryCount];
            for (int i = 0; i < TelemetryKeys.Length; i++)
            {
                TelemetryKeys[i] = new()
                {
                    Unknown1 = reader.ReadUInt16(),
                    Unknown2 = reader.ReadUInt32(),
                    Unknown3 = reader.ReadBytes(4),
                    CdKeyProof = reader.ReadBytes(20),
                };
            }
        }
        else
            TelemetryKeys = [];

        SecurityFlag = (SecurityFlags)reader.ReadUInt8();
    }

    public async ValueTask HandlePacket(WowSession session)
    {
        if (session is not GruntSession gruntSession)
        {
            session.Close();
            return;
        }

        // Only accept logon proof packets when we have entered the proof stage
        if (gruntSession.GruntAuthenticationState != GruntAuthenticationState.LogonProof)
        {
            gruntSession.Close();
            return;
        }

        // Make sure that the account exists
        if (gruntSession.GameAccountId == 0)
        {
            SendAuthLogonProofErrorAndCloseSession(AuthResult.WowFailNoGameAccount, gruntSession);
            return;
        }

        // Vaidate the challenge response
        if (gruntSession.SRP6 == null || !gruntSession.SRP6.VerifyChallengeResponse(A, ClientM, out byte[]? sessionKey))
        {
            SendAuthLogonProofErrorAndCloseSession(AuthResult.WowFailNoGameAccount, gruntSession);
            return;
        }

        await using LoginDbContext loginDb = new();
        GameAccount? gameAccount = await loginDb.GameAccounts
            .Include(ga => ga.Ban)
            .Include(ga => ga.Suspension)
            .Include(ga => ga.SessionData)
            .FirstOrDefaultAsync(g => g.Id == session.GameAccountId);

        if (gameAccount == null)
        {
            SendAuthLogonProofErrorAndCloseSession(AuthResult.WowFailNoGameAccount, gruntSession);
            return;
        }

        // Check for a permanent ban
        if (gameAccount.Ban != null)
        {
            SendAuthLogonProofErrorAndCloseSession(AuthResult.WowFailBanned, gruntSession);
            return;
        }

        // Check for temporary suspensions
        if (gameAccount.Suspension != null && gameAccount.Suspension.SuspensionExpirationTime > DateTime.UtcNow)
        {
            SendAuthLogonProofErrorAndCloseSession(AuthResult.WowFailSuspended, gruntSession);
            return;
        }

        // Store the new generated session key and current locate
        AddOrUpdateSessionData(gruntSession, gameAccount, sessionKey);
        await loginDb.SaveChangesAsync();

        ServerAuthLogonProof authLogonProof = new()
        {
            Error = AuthResult.WowSuccess,
            M2 = SRP6.GetSessionVerifier(A, ClientM, sessionKey)
        };

        gruntSession.GruntAuthenticationState = GruntAuthenticationState.Authenticated;
        gruntSession.EnqueuePacket(ref authLogonProof);
    }

    private static void SendAuthLogonProofErrorAndCloseSession(AuthResult error, GruntSession session)
    {
        ServerAuthLogonProof serverAuthLogonProof = new(error);
        session.EnqueuePacket(ref serverAuthLogonProof, true);
    }

    private static void AddOrUpdateSessionData(GruntSession session, GameAccount gameAccount, byte[] sessionKey)
    {
        if (gameAccount.SessionData != null)
        {
            gameAccount.SessionData.SessionKey = sessionKey;
            gameAccount.SessionData.ClientLocale = (byte)session.Locale;
        }
        else
        {
            gameAccount.SessionData = new GameAccountSessionData()
            {
                ClientLocale = (byte)session.Locale,
                SessionKey = sessionKey,
                GameAccount = gameAccount
            };
        }
    }
}
