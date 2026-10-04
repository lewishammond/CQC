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

        [Test]
        public void PlayerColor_DefaultsToTheSlotColourForItsID()
        {
            IPlayer p1 = new PlayerClass(1, default(InputUser));
            IPlayer p2 = new PlayerClass(2, default(InputUser));

            Assert.That(p1.PlayerColor, Is.EqualTo(PlayerColors.ForId(1)));
            Assert.That(p2.PlayerColor, Is.EqualTo(PlayerColors.ForId(2)));
            Assert.That(p1.PlayerColor, Is.Not.EqualTo(p2.PlayerColor));
        }

        [Test]
        public void PlayerColor_DefaultFollowsTheSlotWhenRenumbered()
        {
            IPlayer player = new PlayerClass(3, default(InputUser));

            player.SetPlayerID(1);

            Assert.That(player.PlayerColor, Is.EqualTo(PlayerColors.ForId(1)));
        }

        [Test]
        public void PlayerColor_SetExplicitly_RaisesUpdatedAndSurvivesRenumbering()
        {
            IPlayer player = new PlayerClass(1, default(InputUser));
            var chosen = PlayerColors.ForId(4);
            var raised = false;
            player.PlayerInfoUpdated += () => raised = true;

            player.PlayerColor = chosen;
            player.SetPlayerID(2);

            Assert.That(raised, Is.True);
            Assert.That(player.PlayerColor, Is.EqualTo(chosen));
        }

        [Test]
        public void PlayerColors_ForId_WrapsPastTheLastSlot()
        {
            Assert.That(PlayerColors.ForId(5), Is.EqualTo(PlayerColors.ForId(1)));
        }
    }
}
