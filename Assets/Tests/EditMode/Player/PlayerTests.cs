using Game.Player;
using NUnit.Framework;
using UnityEngine.InputSystem.Users;

namespace CQC.Game.Player.Tests
{
    public sealed class PlayerTests
    {
        [Test]
        public void SetPlayerID_RaisesPlayerInfoUpdated()
        {
            IPlayer player = new Game.Player.Player(1, default(InputUser));
            var raised = false;
            player.PlayerInfoUpdated += () => raised = true;

            player.SetPlayerID(2);

            Assert.That(raised, Is.True);
            Assert.That(player.PlayerID, Is.EqualTo(2));
        }

        [Test]
        public void PilotName_Set_RaisesPlayerInfoUpdated()
        {
            IPlayer player = new Game.Player.Player(1, default(InputUser));
            var raised = false;
            player.PlayerInfoUpdated += () => raised = true;

            player.PilotName = "Callsign";

            Assert.That(raised, Is.True);
            Assert.That(player.PilotName, Is.EqualTo("Callsign"));
        }
    }
}
