
using System.Reflection.Metadata;

namespace ReiA;

public static class ReiProtocol
{
    
    public const ushort PAYLOAD_MAXIMUM_SIZE = 1495;
    public enum SendResult : byte { Ok = 0, SocketError = 1, ObjectDispose = 2, InvalidLength = 3}

}