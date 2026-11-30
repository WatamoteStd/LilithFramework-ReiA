using System.Buffers;
using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Core.Owerwrite;
using Entities;
using Entities.Network;
using ReiA;
using ReiA.Results;
using SPSC.Packets;
using static ReiA.ReiProtocol;

namespace Core;

public class ReiHost
{

    public event Action<NetworkPeer>? OnPeerPacketReceived;

    private  Socket? _socket;
    private  Thread? _thread;
    private volatile bool _isRunning;

    private readonly int _port;
    private readonly Dictionary<NetAddress, NetworkPeer> _peers = new();
    private readonly ReaderWriterLockSlim _lock = new();
    private volatile NetworkPeer[] _cachedPeersArray = new NetworkPeer[0];

    private uint _sequenceId = 0;
    private readonly int _headerSize;

    private uint _nextPeerId = 0;

    public readonly ushort PerPeerMemory = 4096; // def value
    public int PeerCount => _cachedPeersArray.Length;

    public ReiHost(int port, ushort peerMemory = 4096)
    {
        _port = port;
        PerPeerMemory = peerMemory;
        _headerSize = Unsafe.SizeOf<PacketHeader>();

        if ((peerMemory & (peerMemory - 1)) != 0 || peerMemory < 4096)
        {
            throw new ArgumentException($"[ReiHost| Initialization] Invalid capacity. ( It might be always ^2 and not lower than 4096 bytes.)");
        }
    }

    public void Start()
    {

        if(_isRunning) return;

        _socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        _socket.ReceiveBufferSize = 64 * 1024;
        _socket.SendBufferSize = 64 * 1024;

        _socket.Bind(new IPEndPoint(IPAddress.Any, _port));
        _isRunning = true;

        _thread = new Thread(ReceiveLoop)
        {
            IsBackground = true,
            Name = "ReiAlloc-ReceiveLoop"
        };
        _thread.Start();

        Console.WriteLine($"[ReiHost] Started on port:{_port}");

    }

    private void ReceiveLoop()
    {

        byte[] buffer = new byte[1500];
        EndPoint remoteEp = new ReiEndPoint(0, 0);
        int headerSize = Unsafe.SizeOf<PacketHeader>();

        while (_isRunning)
        {

            try
            {

                int receivedBytes = _socket!.ReceiveFrom(buffer, buffer.Length, SocketFlags.None, ref remoteEp);
                if (receivedBytes >= headerSize)
                {
                    HandleIncomingData(buffer.AsSpan(0, receivedBytes), (ReiEndPoint)remoteEp);
                }

            }
            catch (SocketException) when (_isRunning)
            {

            }
            catch (ObjectDisposedException)
            {
                break;
            }

        }

    }

    private void HandleIncomingData(ReadOnlySpan<byte> data, ReiEndPoint senderEndPoint)
    {

        NetAddress remoteAddr = senderEndPoint.GetNetAdress();

        PacketHeader header = MemoryMarshal.Read<PacketHeader>(data[.._headerSize]);
        if(header.Version != ReiProtocol.CURRENT_VERSION) return;
        
        if (!_peers.TryGetValue(remoteAddr, out var peer))
        {
            peer = new NetworkPeer(new ReiEndPoint(remoteAddr.Ip, remoteAddr.Port), _nextPeerId, PerPeerMemory);
            _lock.EnterWriteLock();
            try
            {
                _peers[remoteAddr] = peer;
                _cachedPeersArray = _peers.Values.ToArray();
                Console.WriteLine($"[ReiHost] New peer connected. Total peers:{_peers.Count}");
            }
            finally
            {
                _lock.ExitWriteLock();
            }
            _nextPeerId++;
        }

        Console.WriteLine($"[ReiHost] Received with header({_headerSize} byte) : {data.Length} bytes from {senderEndPoint}");
        peer.ReceivePacket(data);
        OnPeerPacketReceived?.Invoke(peer);

    }

    /// <summary>
    /// Under testing
    /// </summary>
    /// <returns></returns>
    public NetworkPeer[] GetPeers()
    {
        return _cachedPeersArray;
    }


    /// <summary>
    /// Send UnreliableUnordered packet with data limit 1200 bytes.
    /// </summary>
    /// <param name="peer"></param>
    /// <param name="data"></param>
    public SendResult SendTo(NetworkPeer peer, ReadOnlySpan<byte> data)
    {
        Socket? socket = _socket;
        
        if(socket is null || !_isRunning || data.Length is 0 or > PAYLOAD_MAXIMUM_SIZE) return SendResult.InvalidLength;


        Span<byte> buffer = stackalloc byte[_headerSize + data.Length];

        uint seq = Interlocked.Increment(ref _sequenceId);
        PacketHeader header = new PacketHeader(DeliveryTypes.UnreliableUnordered, seq);

        MemoryMarshal.Write(buffer[0.._headerSize], in header);
        data.CopyTo(buffer[_headerSize..]);

        try
        {
            
            socket.SendTo(buffer, peer.EndPoint);
            return SendResult.Ok;

        }
        catch(SocketException)
        {
            return SendResult.SocketError;
        }
        catch(ObjectDisposedException)
        {
            return SendResult.ObjectDispose;
        }

    }



    public void Stop()
    {

        _isRunning = false;
        _socket?.Close();
        _socket?.Dispose();
        _thread?.Join();
        Console.WriteLine("[ReiHost] Stopped.");

    }

}
