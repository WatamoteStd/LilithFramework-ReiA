
using System.Diagnostics.CodeAnalysis;

namespace Entities.Network;

public readonly struct NetAddress : IEquatable<NetAddress>
{
    
    public readonly uint Ip;
    public readonly ushort Port;

    public NetAddress(uint ip, ushort port)
    {
        Ip = ip;
        Port = port;
    }

    public bool Equals(NetAddress other) => Ip == other.Ip && Port == other.Port;
    public override bool Equals(object? obj) => obj is NetAddress other && Equals(other);
    public override int GetHashCode() => HashCode.Combine(Ip, Port);
    public static bool operator ==(NetAddress left, NetAddress right) => left.Equals(right);
    public static bool operator !=(NetAddress left, NetAddress right) => !(left == right);
    public override string ToString() => $"{Ip}:{Port}";

}