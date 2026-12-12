// This file is part of the CataCraft project, which is published under the MIT license.

using System.Net;
using CataCraft.Core.Cryptography;
using CataCraft.Core.Server.Networking;
using CataCraft.Core.Server.Protocol.Packets;
using CataCraft.Game.Enums;
using CataCraft.Game.Server.Networking;
using CataCraft.Game.Server.Protocol.Packets.GruntPackets.SubStructures;

namespace CataCraft.Game.Server.Protocol.Packets.GruntPackets;

public class ClientAuthLogonChallenge : IClientPacket<ClientAuthLogonChallenge>
{
    public const int HeaderSize = sizeof(byte) + sizeof(byte) + sizeof(short); // Opcode, ProtocolVersion, Size
    public const byte GruntProtocolVersion = 8;
    public const int MaxPayloadSize = 30 + 16; // Static payload size + 16 chars as account name

    private const string AcceptedGameName = "\0WoW";
    private const string AcceptedPlatformName = "\0x86";
    private const string AcceptedOsName = "\0Win";
    private const int MaxAccountNameLength = 16;

    public string GameName { get; private set; } = string.Empty;
    public ClientVersion Version { get; private set; }
    public string Platform { get; private set; } = string.Empty;
    public string OS { get; private set; } = string.Empty;
    public string Locale { get; private set; } = string.Empty;
    public uint TimeZoneBias { get; private set; }
    public IPAddress? IP { get; private set; }
    public string Login { get; private set; } = string.Empty;

    public void Read(ref ClientPacketReader reader)
    {
        GameName = reader.ReadFourCCString();
        Version = new ClientVersion(reader.ReadUInt8(), reader.ReadUInt8(), reader.ReadUInt8(), reader.ReadUInt16());
        Platform = reader.ReadFourCCString();
        OS = reader.ReadFourCCString();
        Locale = reader.ReadFourCCString();
        TimeZoneBias = reader.ReadUInt32();
        IP = new IPAddress(reader.ReadInt32());
        Login = reader.ReadString(reader.ReadUInt8());
    }

    public async ValueTask HandlePacket(WowSession session)
    {
        if (session is not GruntSession gruntSession)
        {
            session.Close();
            return;
        }

        // Only accept logon challenge packets when we are in the according authentication step
        if (gruntSession.GruntAuthenticationState != GruntAuthenticationState.LogonChallenge)
        {
            gruntSession.Close();
            return;
        }

        // Validate protocol, client version and platform
        if (!ValidateGameVersion())
        {
            SendAuthLogonChallengeErrorAndCloseSession(AuthResult.WowFailVersionInvalid, gruntSession);
            return;
        }

        // Validate account name length
        if (Login.Length > MaxAccountNameLength)
        {
            SendAuthLogonChallengeErrorAndCloseSession(AuthResult.WowFailUnknownAccount, gruntSession);
            return;
        }

        // Validate locale
        if (string.IsNullOrWhiteSpace(Locale) ||
            !Enum.TryParse(Locale, true, out ClientLocale locale))
        {
            SendAuthLogonChallengeErrorAndCloseSession(AuthResult.WowFailVersionInvalid, gruntSession);
            return;
        }

        gruntSession.AccountName = Login;
        gruntSession.Locale = locale;

        // Load account data from db and initialize the key exchange data
        if (!await gruntSession.LoadGameAccountDataAsync())
        {
            SendAuthLogonChallengeErrorAndCloseSession(AuthResult.WowFailUnknownAccount, gruntSession);
            return;
        }

        if (gruntSession.SRP6 == null)
        {
            SendAuthLogonChallengeErrorAndCloseSession(AuthResult.WowFailNoGameAccount, gruntSession);
            return;
        }

        ServerAuthLogonChallenge authLogonChallenge = new()
        {
            Error = AuthResult.WowSuccess,
            B = gruntSession.SRP6.B,
            G = SRP6.g,
            N = SRP6.N,
            S = gruntSession.SRP6.s
        };

        gruntSession.GruntAuthenticationState = GruntAuthenticationState.LogonProof;
        gruntSession.EnqueuePacket(ref authLogonChallenge);
    }

    private void SendAuthLogonChallengeErrorAndCloseSession(AuthResult result, GruntSession session)
    {
        ServerAuthLogonChallenge authLogonChallenge = new(result);
        session.EnqueuePacket(ref authLogonChallenge, true);
    }

    private bool ValidateGameVersion()
    {
        // Validate the client build
        if (!Version.IsAcceptedClientBuild())
            return false;

        // Validate provided platform and locale settings
        if (!GameName.Equals(AcceptedGameName)
            || !Platform.Equals(AcceptedPlatformName)
            || !OS.Equals(AcceptedOsName))
            return false;

        return true;
    }
}
