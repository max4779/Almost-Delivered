using UnityEngine;

namespace AlmostDelivered.Frontend
{
    /// <summary>Small, slow weight shifts for the two staffed hub workstations.</summary>
    public sealed class HubAttendantIdle : MonoBehaviour
    {
        [SerializeField] private float phase;
        [SerializeField] private float speed = 1f;
        [SerializeField] private Transform toolPivot;
        private Vector3 restPosition;
        private Quaternion restRotation;
        private Quaternion restToolRotation;

        public void Configure(float motionPhase, float motionSpeed, Transform movingTool)
        {
            phase = motionPhase;
            speed = motionSpeed;
            toolPivot = movingTool;
        }

        private void Start()
        {
            restPosition = transform.localPosition;
            restRotation = transform.localRotation;
            if (toolPivot != null) restToolRotation = toolPivot.localRotation;
        }

        private void Update()
        {
            var time = Time.time * speed + phase;
            transform.localPosition = restPosition + Vector3.up * (.017f * Mathf.Sin(time * 1.8f));
            transform.localRotation = restRotation * Quaternion.Euler(
                0f, 2.1f * Mathf.Sin(time), .8f * Mathf.Sin(time * 1.3f));
            if (toolPivot != null)
                toolPivot.localRotation = restToolRotation * Quaternion.Euler(
                    5f * Mathf.Sin(time * .8f), 0f, 4f * Mathf.Sin(time * 1.4f));
        }
    }
}
