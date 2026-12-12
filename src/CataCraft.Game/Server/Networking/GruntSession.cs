// This file is part of the CataCraft project, which is published under the MIT license.

using System.Buffers;
using System.Net.Sockets;
using CataCraft.Core.Cryptography;
using CataCraft.Core.Server.Networking;
using CataCraft.Core.Server.Protocol.Packets;
using CataCraft.Database.Login;
using CataCraft.Database.Login.Entities;
using CataCraft.Game.Enums;
using CataCraft.Game.Server.Protocol;
using CataCraft.Game.Server.Protocol.Packets.GruntPackets;
using Microsoft.EntityFrameworkCore;

namespace CataCraft.Game.Server.Networking;

public sealed class GruntSession : WowSession
{
    // The first grunt packet contains a CSring so it sends its initial payload size and protocol version upfront in its header
    protected override int ClientPacketHeaderSize => GruntAuthenticationState == GruntAuthenticationState.LogonChallenge ? ClientAuthLogonChallenge.HeaderSize : 1;
    protected override int ServerPacketHeaderSize => 1;

    public SRP6? SRP6 { get; private set; }
    public ClientLocale Locale { get; set; }

    public GruntAuthenticationState GruntAuthenticationState { get; set; } = GruntAuthenticationState.LogonChallenge;

    public GruntSession(TcpClient client) : base(client)
    {
    }

    protected override bool ReadHeader(ref ReadOnlySequence<byte> headerBuffer, out int opcode, out int payloadLength)
    {
        opcode = 0;
        payloadLength = 0;

        SequenceReader<byte> reader = new(headerBuffer);
        if (!reader.TryRead(out byte byteOpcode) || !Enum.IsDefined(typeof(GruntOpcodes), (GruntOpcodes)byteOpcode))
            return false;

        opcode = byteOpcode;

        switch (GruntAuthenticationState)
        {
            case GruntAuthenticationState.LogonChallenge:
                // The Auth Logon Challenge contains a CString and a protocol version so the payload size varies based on user input
                if (!reader.TryRead(out byte protocolVersion) || protocolVersion != ClientAuthLogonChallenge.GruntProtocolVersion)
                    return false;

                if (!reader.TryReadLittleEndian(out short payloadSize) || payloadSize <= 0 || payloadSize > ClientAuthLogonChallenge.MaxPayloadSize)
                    return false;

                payloadLength = payloadSize;
                break;
            case GruntAuthenticationState.LogonProof:
                payloadLength = ClientAuthLogonProof.PayloadSize;
                break;
            case GruntAuthenticationState.Authenticated:
            case GruntAuthenticationState.RequestingRealmList:
                payloadLength = ClientRealmList.PayloadSize;
                break;
            default:
                break;
        }

        Console.WriteLine($"Received packet with opcode ({(GruntOpcodes)opcode}) 0x{opcode:x2} and payload length {payloadLength}");

        return true;
    }

    protected override void ReadPayload(ref ReadOnlySequence<byte> payloadBuffer, int opcode)
    {
        if (GruntPacketDispatcher.TryGetPacketInstance((GruntOpcodes)opcode, out IClientPacket? packet))
        {
            ClientPacketReader reader = new(payloadBuffer);
            packet.Read(ref reader);
            EnqueueClientPacket(packet);

            if (reader.UnreadBytes > 0)
                Console.WriteLine($"Packet for Opcode {(GruntOpcodes)opcode} has not been fully read. Remaining bytes: {reader.UnreadBytes}");
        }
        else
            Console.WriteLine($"No packet handler found for Grunt opcode: {(GruntOpcodes)opcode}");
    }

    protected override void WriteHeader(IBufferWriter<byte> writer, int opcode, int payloadSize)
    {
        Span<byte> headerSpan = stackalloc byte[ServerPacketHeaderSize];
        headerSpan[0] = (byte)opcode;
        writer.Write(headerSpan);
    }

    /// <summary>
    /// Loads the game account data from the database and initializes SRP6 instance. If no game account data is found,
    /// the SRP6 instance gets initialized with made up data
    /// found
    /// </summary>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<bool> LoadGameAccountDataAsync(CancellationToken cancellationToken = default)
    {
        await using LoginDbContext loginDb = new();
        GameAccount? gameAccount = await loginDb.GameAccounts
            .FirstOrDefaultAsync(ga => ga.AccountName.Equals(AccountName), cancellationToken);

        if (gameAccount == null)
            return false;

        SRP6 = new SRP6(AccountName, gameAccount.Salt, gameAccount.Verifier);
        GameAccountId = gameAccount.Id;

        return true;
    }
}
