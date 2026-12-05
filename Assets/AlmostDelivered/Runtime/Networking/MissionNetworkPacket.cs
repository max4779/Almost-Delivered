using System;
using AlmostDelivered.Gameplay.Payload;
using UnityEngine;

namespace AlmostDelivered.Networking
{
    // Only the host creates these packets. Clients use them to render the same mission.
    [Serializable]
    public sealed class MissionNetworkPacket
    {
        public string runId;
        public int phase;
        public float elapsedTime;
        public float routeDistance;
        public float normalizedProgress;
        public int nextCheckpointIndex;
        public int activeWaveId;
        public int remainingEnemyCount;
        public int playersInRange;
        public int enemiesInRange;
        public bool escortActive;
        public bool waveRegistered;
        public float activationProgress;
        public bool activationHeld;
        public float cargoHealth;
        public float cargoMaximumHealth;
        public bool cargoBroken;
        public bool relayChoicePending;
        public string routeOptionId;
        public float fuelRemaining;
        public float fuelCapacity;
        public int cargoDestructions;
        public Vector3 evacuationTarget;
        public float evacuationRemaining;
        public NetworkEnemyState[] enemies = Array.Empty<NetworkEnemyState>();
        public NetworkPlayerHealthState[] players = Array.Empty<NetworkPlayerHealthState>();
        public int[] sideMissionStates = Array.Empty<int>();
        public Vector3[] sideMissionPositions = Array.Empty<Vector3>();
        public bool[] fuelCellsCollected = Array.Empty<bool>();
        public int carriedFuelCell = -1;
        public Vector3 carriedFuelCellPosition;

        public static MissionNetworkPacket Capture(PayloadMissionSnapshot snapshot)
        {
            return new MissionNetworkPacket
            {
                phase = (int)snapshot.Phase,
                elapsedTime = snapshot.ElapsedTime,
                routeDistance = snapshot.RouteDistance,
                normalizedProgress = snapshot.NormalizedProgress,
                nextCheckpointIndex = snapshot.NextCheckpointIndex,
                activeWaveId = snapshot.ActiveWaveId,
                remainingEnemyCount = snapshot.RemainingEnemyCount,
                playersInRange = snapshot.PlayersInRange,
                enemiesInRange = snapshot.EnemiesInRange,
                escortActive = snapshot.IsEscortActive,
                waveRegistered = snapshot.IsWaveRegistered,
                activationProgress = snapshot.ActivationProgress,
                activationHeld = snapshot.IsActivationInputHeld,
                cargoHealth = snapshot.CargoHealth,
                cargoMaximumHealth = snapshot.CargoMaximumHealth,
                cargoBroken = snapshot.IsCargoBroken,
                relayChoicePending = snapshot.IsRelayChoicePending,
                routeOptionId = snapshot.ActiveRouteOptionId,
                fuelRemaining = snapshot.FuelRemaining,
                fuelCapacity = snapshot.FuelCapacity,
                cargoDestructions = snapshot.CargoDestructions,
                evacuationTarget = snapshot.EvacuationTarget,
                evacuationRemaining = snapshot.EvacuationSecondsRemaining
            };
        }

        public PayloadMissionSnapshot ToSnapshot() => new PayloadMissionSnapshot(
            (PayloadMissionPhase)phase, elapsedTime, routeDistance, normalizedProgress,
            nextCheckpointIndex, activeWaveId, remainingEnemyCount, playersInRange,
            enemiesInRange, escortActive, waveRegistered, activationProgress,
            activationHeld, cargoHealth, cargoMaximumHealth, cargoBroken,
            relayChoicePending, routeOptionId, fuelRemaining, fuelCapacity,
            cargoDestructions, evacuationTarget, evacuationRemaining);
    }

    [Serializable]
    public struct NetworkEnemyState
    {
        public int id;
        public int waveId;
        public int archetype;
        public Vector3 position;
        public Quaternion rotation;
        public float health;
        public float maximumHealth;
    }

    [Serializable]
    public struct NetworkPlayerHealthState
    {
        public long clientId;
        public float health;
        public float maximumHealth;
        public float shield;
    }
}
