using Barotrauma.Networking;

namespace YAMJCS;

internal interface IYamjMessage {
    static abstract YamjNetHeader Header { get; }
}

// every networked message gets a value paired with "<Name>Message" payload struct.
internal enum YamjNetHeader {
    RaptorCrouch
}

[NetworkSerialize]
internal readonly struct RaptorCrouchMessage : INetSerializableStruct, IYamjMessage {
    public static YamjNetHeader Header => YamjNetHeader.RaptorCrouch;
    public ushort CharacterId { get; init; }
    public bool Held { get; init; }
}

internal static class Networking {
    private static readonly IGameNetwork gameNetwork = PluginServiceProvider.GetService<IGameNetwork>();
    
    internal static void RegisterHeaders() {
        gameNetwork.RegisterNetworkHeaders<YamjNetHeader>();
    }

    #if CLIENT
    internal static void RegisterHandler<TMessage>(ClientNetworkHandlerDelegate<TMessage> handler)
        where TMessage : struct, INetSerializableStruct, IYamjMessage {
            YamjNetHeader header = TMessage.Header;
            gameNetwork.RegisterHandler<YamjNetHeader, TMessage>(header, handler);
        }
    #endif

    #if SERVER
    internal static void Broadcast<TMessage>(TMessage message)
        where TMessage : struct, INetSerializableStruct, IYamjMessage {
            YamjNetHeader header = TMessage.Header;
            gameNetwork.Broadcast(header, message);
        }
    #endif
}
