using CSM.API.Commands;
using ProtoBuf;

namespace CSM.Commands.Data.Internal
{
    /// <summary>
    ///     Tells a client that it is out of sync with the server (e.g. an id collision) and
    ///     should re-download the city.
    /// </summary>
    /// Sent by:
    /// - IdCollisionHelper
    [ProtoContract]
    public class ResyncRequestCommand : CommandBase
    {
    }
}
