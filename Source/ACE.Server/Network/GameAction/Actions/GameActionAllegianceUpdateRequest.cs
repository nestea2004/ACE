using System;

using ACE.Server.Network.GameEvent.Events;

namespace ACE.Server.Network.GameAction.Actions
{
    public static class GameActionAllegianceUpdateRequest
    {
        [GameAction(GameActionType.AllegianceUpdateRequest)]
        public static void Handle(ClientMessage message, Session session)
        {
            var uiPanel = Convert.ToBoolean(message.Payload.ReadUInt32());

            var player = session.Player;

            if (player != null && WantsFullTotal(message.Payload))
            {
                player.WantsAllegianceXPGenerated = true;
                player.SendAllegianceXPGenerated();
            }

            var allegiance = player != null ? player.Allegiance : null;
            var allegianceNode = player != null ? player.AllegianceNode : null;

            player?.SendVassalsXPGenerated(allegianceNode);

            var allegianceUpdate = new GameEventAllegianceUpdate(session, allegiance, allegianceNode);

            session.Network.EnqueueSend(allegianceUpdate, new GameEventAllegianceAllegianceUpdateDone(session));
        }

        /// <summary>
        /// An optional trailer, "XP64", asks for the 64-bit totals of XP passed up, the player's and their vassals'. The original client
        /// doesn't send it, and servers that don't know it ignore it.
        /// </summary>
        internal static bool WantsFullTotal(System.IO.BinaryReader reader) =>
            reader.BaseStream.Length - reader.BaseStream.Position == 4 && reader.ReadUInt32() == 0x34365058u;
    }
}
