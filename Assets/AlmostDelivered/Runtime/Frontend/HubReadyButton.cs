using UnityEngine;

namespace AlmostDelivered.Frontend
{
    /// <summary>The ready console owns its interaction area and E input.</summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class HubReadyButton : MonoBehaviour
    {
        private HubDepartureFlow departure;
        private BoxCollider interactionArea;

        public void Bind(HubDepartureFlow flow)
        {
            departure = flow;
            interactionArea = GetComponent<BoxCollider>();
            interactionArea.isTrigger = true;
        }

        public bool Contains(Vector3 worldPosition, float tolerance = 0f)
        {
            if (interactionArea == null) interactionArea = GetComponent<BoxCollider>();
            if (interactionArea == null || !interactionArea.enabled) return false;
            var bounds = interactionArea.bounds;
            if (tolerance > 0f) bounds.Expand(new Vector3(tolerance * 2f, 0f, tolerance * 2f));
            return bounds.Contains(new Vector3(worldPosition.x, bounds.center.y, worldPosition.z));
        }

        public bool CanInteract(HubPlayerController player)
        {
            return player != null && player.GetComponent<PlayerTraitProfile>()?.IsLocalOwner == true &&
                   Contains(player.transform.position);
        }

        private void Update()
        {
            if (departure == null || !Input.GetKeyDown(KeyCode.E)) return;
            var player = departure.LocalPlayer;
            if (CanInteract(player) && !player.IsInputLocked)
                departure.ToggleLocalReady();
        }
    }
}
