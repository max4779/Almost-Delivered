using AlmostDelivered.Gameplay.Payload;
using AlmostDelivered.Networking;
using NUnit.Framework;
using UnityEngine;

namespace AlmostDelivered.Tests.EditMode
{
    public sealed class MissionNetworkPacketTests
    {
        [Test]
        public void JsonRoundTripPreservesMissionCombatAndObjectiveState()
        {
            var mission = new PayloadMissionSnapshot(
                PayloadMissionPhase.Escorting, 42f, 18f, .25f, 1, 3, 4,
                2, 1, true, true, .8f, true, 72f, 100f, false,
                true, "relay-a", 90f, 150f, 1, new Vector3(8f, 0f, 4f), 21f);
            var packet = MissionNetworkPacket.Capture(mission);
            packet.runId = System.Guid.NewGuid().ToString("N");
            packet.enemies = new[]
            {
                new NetworkEnemyState
                {
                    id = 123, waveId = 3, archetype = (int)MissionMobArchetype.Shield,
                    position = new Vector3(4f, 0f, 7f), rotation = Quaternion.Euler(0f, 45f, 0f),
                    health = 62f, maximumHealth = 100f
                }
            };
            packet.players = new[]
            {
                new NetworkPlayerHealthState { clientId = 1, health = 31f, maximumHealth = 120f }
            };
            packet.sideMissionStates = new[] { (int)SideMissionState.Carrying, (int)SideMissionState.Completed };
            packet.sideMissionPositions = new[] { new Vector3(3f, 1f, 2f), Vector3.zero };
            packet.fuelCellsCollected = new[] { false, true };
            packet.carriedFuelCell = 0;
            packet.carriedFuelCellPosition = new Vector3(5f, 1f, 2f);

            var copy = JsonUtility.FromJson<MissionNetworkPacket>(JsonUtility.ToJson(packet));
            var state = copy.ToSnapshot();
            Assert.That(state.Phase, Is.EqualTo(PayloadMissionPhase.Escorting));
            Assert.That(state.RouteDistance, Is.EqualTo(18f));
            Assert.That(state.CargoHealth, Is.EqualTo(72f));
            Assert.That(state.FuelRemaining, Is.EqualTo(90f));
            Assert.That(state.IsRelayChoicePending, Is.True);
            Assert.That(copy.enemies[0].id, Is.EqualTo(123));
            Assert.That(copy.enemies[0].health, Is.EqualTo(62f));
            Assert.That(copy.players[0].clientId, Is.EqualTo(1));
            Assert.That(copy.runId, Is.EqualTo(packet.runId));
            Assert.That(copy.sideMissionStates[0], Is.EqualTo((int)SideMissionState.Carrying));
            Assert.That(copy.fuelCellsCollected[1], Is.True);
            Assert.That(copy.carriedFuelCell, Is.EqualTo(0));
        }
    }
}
