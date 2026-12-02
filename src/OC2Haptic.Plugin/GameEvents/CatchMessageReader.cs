using Team17.Online.Multiplayer.Messaging;

namespace OC2Haptic.GameEvents
{
    internal static class CatchMessageReader
    {
        internal static bool TryRead(Serialisable payload,out int entity)
        {
            entity=0;
            var message=payload as InputEventMessage;
            if(message==null || message.inputEventType!=InputEventMessage.InputEventType.Catch || message.entityId==0)return false;
            // Opaque 32-bit identity, not an array index or a round-long dedup key.
            entity=unchecked((int)message.entityId);return true;
        }
    }
}
