// This file is part of the CataCraft project, which is published under the MIT license.

using CataCraft.Core.Server.Networking;
using Microsoft.Extensions.ObjectPool;

namespace CataCraft.Core.Server.Protocol.Packets;

public interface IClientPacket
{
    public void Read(ref ClientPacketReader reader);
    public ValueTask HandlePacket(WowSession session);

    public void Return()
    {
        throw new Exception("The client packet interface is not allowed to be used without providing the packet's type");
    }
}

public interface IClientPacket<TPacket> : IClientPacket where TPacket : class, IClientPacket<TPacket>, new()
{
    private static readonly ObjectPool<TPacket> _pool = new DefaultObjectPool<TPacket>(new DefaultPooledObjectPolicy<TPacket>());
    static IClientPacket Rent() => _pool.Get();

    void IClientPacket.Return() =>  _pool.Return((TPacket)this);
}
