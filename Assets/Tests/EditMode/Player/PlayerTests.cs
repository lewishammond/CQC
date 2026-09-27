using Game.Player;
using NUnit.Framework;
using UnityEngine.InputSystem.Users;
using PlayerClass = Game.Player.Player;

namespace CQC.Game.Player.Tests
{
    public sealed class PlayerTests
    {
        [Test]
        public void SetPlayerID_RaisesPlayerInfoUpdated()
        {
            IPlayer player = new PlayerClass(1, default(InputUser));
            var raised = false;
            player.PlayerInfoUpdated += () => raised = true;

            player.SetPlayerID(2);

            Assert.That(raised, Is.True);
            Assert.That(player.PlayerID, Is.EqualTo(2));
        }

        [Test]
        public void PilotName_Set_RaisesPlayerInfoUpdated()
        {
            IPlayer player = new PlayerClass(1, default(InputUser));
            var raised = false;
            player.PlayerInfoUpdated += () => raised = true;

            player.PilotName = "Callsign";

            Assert.That(raised, Is.True);
            Assert.That(player.PilotName, Is.EqualTo("Callsign"));
        }
    }
}
