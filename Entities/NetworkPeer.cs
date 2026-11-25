
using System.Buffers;
using System.Diagnostics;
using System.Net;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Core.Owerwrite;
using SPSC.Packets;

namespace Entities;

public class NetworkPeer
{

    public uint Id {get; private set;}
    public ReiEndPoint EndPoint {get; private set;}
    private readonly ulong _connectionToken;
    private long _connectionTime;
    private uint _packetsReceived;
    private uint _packetsSended;
    private readonly SpscRingBuffer _spscBuffer;
    private ulong _bytesReceived;

    public NetworkPeer(ReiEndPoint endPoint, uint id, ushort memory)
    {
        EndPoint = endPoint;
        Id = id;
        _connectionTime = Stopwatch.GetTimestamp();

        _connectionToken = (ulong)Random.Shared.NextInt64();

        _spscBuffer = new SpscRingBuffer(memory);

    }

    /// <summary>
    /// Write packets in buffer
    /// </summary>
    /// <param name="packetData">bytes</param>
    public void ReceivePacket(ReadOnlySpan<byte> packetData)
    {

        PacketHeader header = MemoryMarshal.Read<PacketHeader>(packetData);

        int headerSize = Unsafe.SizeOf<PacketHeader>();
        ReadOnlySpan<byte> payload = packetData[headerSize..packetData.Length];

        switch(header.Type)
        {

            case DeliveryTypes.UnreliableUnordered:
                {
                    if (payload.Length > 0)
                    {
                        if(!_spscBuffer.TryWrite(payload))
                        {
                            Console.WriteLine($"[NetworkPeer #{EndPoint.ToString()}] Can't write data to SPSC buffer!");
                        }
                    }
                }
                break;

        }

        _packetsReceived++;

    }

    /// <summary>
    /// Reading bytes from buffer.
    /// </summary>
    /// <param name="destination">Copy to</param>
    /// <param name="bytesRead"></param>
    /// <returns></returns>
    public bool TryReadPacket(Span<byte> destination, out int bytesRead)
    {
        bytesRead = 0;
        _spscBuffer.TryRead(destination, out bytesRead);
        return bytesRead > 0;
    }



}
