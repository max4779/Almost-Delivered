using UnityEngine;

namespace AlmostDelivered.Frontend
{
    [RequireComponent(typeof(Collider))]
    public sealed class HubDeploymentGate : MonoBehaviour
    {
        [SerializeField] private GameObject prompt;

        private Collider gateTrigger;
        private HubDepartureFlow departure;
        private HubPlayerController occupant;
        private Collider occupantCollider;
        private float nextLaunchRequestAt;

        public bool CanLaunch => occupant != null && departure != null && departure.IsOpen;

        public void BindFlow(HubDepartureFlow flow) => departure = flow;

        public void Configure(GameObject promptObject)
        {
            prompt = promptObject;
            SetPrompt(false);
        }

        private void Awake()
        {
            gateTrigger = GetComponent<Collider>();
            gateTrigger.isTrigger = true;
            SetPrompt(false);
        }

        private void FixedUpdate()
        {
            if (occupant == null)
            {
                return;
            }

            if (occupantCollider == null || !gateTrigger.bounds.Intersects(occupantCollider.bounds))
            {
                ClearOccupant();
            }
        }

        private void Update()
        {
            if (CanLaunch && !occupant.IsInputLocked && Time.time >= nextLaunchRequestAt)
                RequestLaunch();
        }

        public void RequestLaunch()
        {
            if (!CanLaunch) return;
            nextLaunchRequestAt = Time.time + .35f;
            GameSceneFlow.LoadSelectedMission();
        }

        private void OnTriggerEnter(Collider other)
        {
            var player = other.GetComponentInParent<HubPlayerController>();
            if (player == null || player.GetComponent<PlayerTraitProfile>()?.IsLocalOwner != true)
            {
                return;
            }

            occupant = player;
            occupantCollider = other;
            SetPrompt(false);
        }

        private void OnTriggerExit(Collider other)
        {
            var player = other.GetComponentInParent<HubPlayerController>();
            if (player == null || player != occupant)
            {
                return;
            }

            ClearOccupant();
        }

        private void ClearOccupant()
        {
            occupant = null;
            occupantCollider = null;
            SetPrompt(false);
        }

        private void SetPrompt(bool visible)
        {
            if (prompt != null)
            {
                prompt.SetActive(visible);
            }
        }
    }
}
