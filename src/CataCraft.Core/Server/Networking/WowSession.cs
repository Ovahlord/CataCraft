// This file is part of the CataCraft project, which is published under the MIT license.

using System.Buffers;
using System.IO.Pipelines;
using System.Net.Sockets;
using System.Threading.Channels;
using CataCraft.Core.Server.Protocol.Packets;

namespace CataCraft.Core.Server.Networking;

public abstract class WowSession
{
    private readonly struct ServerPacketData
    {
        public ServerPacketData(byte[] buffer, int payloadLength, int opcode)
        {
            Buffer = buffer;
            PayloadLength = payloadLength;
            Opcode = opcode;
        }

        public byte[] Buffer { get; }
        public int PayloadLength { get; }
        public int Opcode { get; }
    }

    // Internal fields
    private static readonly ArrayPool<byte> s_bufferPool = ArrayPool<byte>.Shared;
    private readonly TcpClient _client;
    private readonly CancellationTokenSource _cancellationTokenSource = new();
    private readonly Channel<ServerPacketData> _serverPacketQueue = Channel.CreateUnbounded<ServerPacketData>();
    private readonly Channel<IClientPacket> _clientPacketQueue = Channel.CreateUnbounded<IClientPacket>();
    private bool _closeSessionAfterSendingPackets;

    // Protected properties
    protected abstract int ClientPacketHeaderSize { get; }
    protected abstract int ServerPacketHeaderSize { get; }

    public string AccountName { get; set; } = string.Empty;
    public long GameAccountId { get; set; }
    public bool IsOpen => !_cancellationTokenSource.IsCancellationRequested;

    protected WowSession(TcpClient client)
    {
        _client = client;
        _ = ReadFromStreamAsync(_cancellationTokenSource.Token);
        _ = WriteToStreamAsync(_cancellationTokenSource.Token);
        _ = HandleClientPacketsAsync(_cancellationTokenSource.Token);
    }

    private async Task ReadFromStreamAsync(CancellationToken cancellationToken = default)
    {
        PipeReader pipeReader = PipeReader.Create(_client.GetStream());

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                ReadResult result = await pipeReader.ReadAsync(cancellationToken);
                ReadOnlySequence<byte> buffer = result.Buffer;
                SequenceReader<byte> sequenceReader = new(buffer);
                SequencePosition consumed = buffer.Start;

                try
                {
                    while (sequenceReader.Remaining >= ClientPacketHeaderSize)
                    {
                        // Parse the packet header first
                        ReadOnlySequence<byte> headerBuffer = sequenceReader.UnreadSequence.Slice(0, ClientPacketHeaderSize);
                        if (!ReadHeader(ref headerBuffer, out int opcode, out int payloadLength))
                        {
                            Close();
                            return;
                        }

                        // Move ahead and try to parse the payload
                        sequenceReader.Advance(ClientPacketHeaderSize);
                        if (sequenceReader.Remaining < payloadLength)
                            break;

                        // Parse the payload and handle the packet
                        ReadOnlySequence<byte> payload = sequenceReader.UnreadSequence.Slice(0, payloadLength);
                        ReadPayload(ref payload, opcode);
                        sequenceReader.Advance(payloadLength);

                        // Packet has been successfully parsed. Mark the buffer chunk as processed
                        consumed = sequenceReader.Position;
                    }

                    // Advance the reader and mark the entire buffer as examined so that we can receive new data
                    pipeReader.AdvanceTo(consumed, buffer.End);

                    if (result.IsCompleted)
                    {
                        Close();
                        return;
                    }
                }
                catch (Exception)
                {
                    Close();
                    return;
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            await pipeReader.CompleteAsync();
        }
    }

    private async Task WriteToStreamAsync(CancellationToken cancellationToken = default)
    {
        PipeWriter pipeWriter = PipeWriter.Create(_client.GetStream());

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                await _serverPacketQueue.Reader.WaitToReadAsync(cancellationToken);

                while (_serverPacketQueue.Reader.TryRead(out ServerPacketData packetData))
                {
                    try
                    {
                        WriteHeader(pipeWriter, packetData.Opcode, packetData.PayloadLength);
                        if (packetData.Buffer.Length > 0)
                            pipeWriter.Write(packetData.Buffer.AsSpan(0, packetData.PayloadLength));
                    }
                    finally
                    {
                        if (packetData.Buffer.Length > 0)
                            s_bufferPool.Return(packetData.Buffer);
                    }
                }

                FlushResult result = await pipeWriter.FlushAsync(cancellationToken);
                if (result.IsCompleted || _closeSessionAfterSendingPackets)
                {
                    Close();
                    return;
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception)
        {
            Close();
        }
        finally
        {
            await pipeWriter.CompleteAsync();
        }
    }

    private async Task HandleClientPacketsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                IClientPacket packet = await _clientPacketQueue.Reader.ReadAsync(cancellationToken);
                try
                {
                    await packet.HandlePacket(this);
                }
                finally
                {
                    packet.Return();
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            Close();
        }
    }

    protected abstract bool ReadHeader(ref ReadOnlySequence<byte> headerBuffer, out int opcode, out int payloadLength);

    protected abstract void ReadPayload(ref ReadOnlySequence<byte> payloadBuffer, int opcode);

    protected abstract void WriteHeader(IBufferWriter<byte> writer, int opcode, int payloadSize);

    public void Close()
    {
        if (_cancellationTokenSource.IsCancellationRequested)
            return;

        _cancellationTokenSource.Cancel();
        _cancellationTokenSource.Dispose();
        _client.Dispose();

        Console.WriteLine("WowSession has been closed.");
    }

    public void EnqueuePacket<TPacket>(ref TPacket packet, bool closeAfterSend = false) where TPacket : struct, IServerPacket, allows ref struct
    {
        ServerPacketWriter writer = new();
        packet.Write(ref writer);
        _serverPacketQueue.Writer.TryWrite(new ServerPacketData(writer.Buffer, writer.WrittenBytes, packet.Opcode));

        // Mark the session to be closed after sending the next batch of packets
        if (closeAfterSend)
            _closeSessionAfterSendingPackets = closeAfterSend;
    }

    protected void EnqueueClientPacket(IClientPacket packet)
    {
        _clientPacketQueue.Writer.TryWrite(packet);
    }
}
