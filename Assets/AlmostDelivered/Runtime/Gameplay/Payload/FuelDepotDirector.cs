using System;
using AlmostDelivered.Combat;
using UnityEngine;

namespace AlmostDelivered.Gameplay.Payload
{
    public sealed class FuelDepotDirector : MonoBehaviour
    {
        [SerializeField] private PayloadMissionController mission;
        [SerializeField] private Transform player;
        [SerializeField] private Transform payload;
        [SerializeField] private FuelDepotPlacement[] depots = Array.Empty<FuelDepotPlacement>();
        [SerializeField] private GameObject[] cells = Array.Empty<GameObject>();
        [SerializeField] private GameObject[] markers = Array.Empty<GameObject>();
        [SerializeField, Min(1f)] private float fuelPerCellSeconds = 150f;
        private bool[] collected = Array.Empty<bool>();
        private int carryingIndex = -1;
        private Transform carryingActor;
        public event Action<int, Transform> CellPickedUp;

        public int Count => depots?.Length ?? 0;
        public int CarryingIndex => carryingIndex;
        public FuelDepotPlacement PlacementAt(int index) => depots[index];
        public bool IsCollected(int index) => collected != null && index < collected.Length && collected[index];

        public void Configure(PayloadMissionController missionController, Transform playerTarget,
            Transform cargoTarget, FuelDepotPlacement[] placements, GameObject[] fuelCells,
            GameObject[] siteMarkers, float secondsPerCell)
        {
            mission = missionController;
            player = playerTarget;
            payload = cargoTarget;
            depots = placements ?? Array.Empty<FuelDepotPlacement>();
            cells = fuelCells ?? Array.Empty<GameObject>();
            markers = siteMarkers ?? Array.Empty<GameObject>();
            fuelPerCellSeconds = Mathf.Max(1f, secondsPerCell);
            collected = new bool[depots.Length];
        }

        private void Start()
        {
            if (collected == null || collected.Length != Count) collected = new bool[Count];
        }

        private void Update()
        {
            if (MissionPauseMenu.Instance != null && MissionPauseMenu.Instance.IsOpen) return;
            if (Input.GetKeyDown(KeyCode.E)) TryInteract(player);
        }

        public bool TryInteract(Transform actor)
        {
            if (mission == null || !mission.IsAuthority || actor == null || payload == null)
                return false;
            var phase = mission.Snapshot.Phase;
            if (phase == PayloadMissionPhase.Deploying || phase == PayloadMissionPhase.Recovering ||
                phase == PayloadMissionPhase.Activating || phase == PayloadMissionPhase.Completed ||
                phase == PayloadMissionPhase.Failed ||
                phase == PayloadMissionPhase.EvacuationTravel ||
                phase == PayloadMissionPhase.EvacuationDefense ||
                phase == PayloadMissionPhase.Escaped) return false;
            var health = actor.GetComponent<ActorHealth>();
            if (health != null && health.IsDead) return false;

            if (carryingIndex >= 0)
            {
                if (carryingActor != actor ||
                    HorizontalDistance(actor.position, payload.position) > mission.CargoInteractionRadius)
                    return false;
                if (mission.AddFuel(fuelPerCellSeconds) <= 0f) return false;
                collected[carryingIndex] = true;
                if (carryingIndex < cells.Length && cells[carryingIndex] != null)
                    cells[carryingIndex].SetActive(false);
                carryingIndex = -1;
                carryingActor = null;
                return true;
            }

            for (var index = 0; index < Count; index++)
            {
                if (collected[index] || HorizontalDistance(actor.position, depots[index].position) > 3f)
                    continue;
                carryingIndex = index;
                carryingActor = actor;
                CellPickedUp?.Invoke(index, actor);
                if (index < markers.Length && markers[index] != null)
                    markers[index].SetActive(false);
                if (index < cells.Length && cells[index] != null)
                {
                    cells[index].transform.SetParent(actor, false);
                    cells[index].transform.localPosition = new Vector3(.7f, 1.25f, -.35f);
                    cells[index].transform.localScale = Vector3.one * .65f;
                }
                return true;
            }
            return false;
        }

        public bool[] CaptureNetworkCollected() => (bool[])collected.Clone();

        public Vector3 CarriedCellPosition => carryingIndex >= 0 && carryingIndex < cells.Length &&
            cells[carryingIndex] != null ? cells[carryingIndex].transform.position : Vector3.zero;

        public void ApplyNetworkState(bool[] values, int carriedIndex, Vector3 carriedPosition)
        {
            if (values == null || values.Length != Count) return;
            for (var index = 0; index < Count; index++)
            {
                collected[index] = values[index];
                if (index < markers.Length && markers[index] != null)
                    markers[index].SetActive(!values[index] && index != carriedIndex);
                if (index < cells.Length && cells[index] != null)
                    cells[index].SetActive(!values[index]);
            }
            carryingIndex = carriedIndex;
            if (carriedIndex >= 0 && carriedIndex < cells.Length && cells[carriedIndex] != null)
            {
                cells[carriedIndex].transform.SetParent(null, true);
                cells[carriedIndex].transform.position = carriedPosition;
                cells[carriedIndex].transform.localScale = Vector3.one * .65f;
            }
        }

        private static float HorizontalDistance(Vector3 a, Vector3 b)
        {
            a.y = b.y = 0f;
            return Vector3.Distance(a, b);
        }
    }
}
