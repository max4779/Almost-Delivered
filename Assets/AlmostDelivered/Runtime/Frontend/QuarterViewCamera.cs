using UnityEngine;

namespace AlmostDelivered.Frontend
{
    public sealed class QuarterViewCamera : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private Vector3 offset = new Vector3(0f, 16f, -16f);
        [SerializeField] private Vector3 focusOffset = Vector3.zero;
        private float impactShakeRemaining;
        private float impactShakeDuration;
        private float impactShakeStrength;
        private Camera sceneCamera;
        private bool stationViewActive;
        private bool returningFromStation;
        private Vector3 stationPosition;
        private Quaternion stationRotation;
        private float stationSize;
        private float followSize;

        public bool IsImpactShaking => impactShakeRemaining > 0f;
        public bool IsStationViewActive => stationViewActive;

        public Transform Target
        {
            get => target;
            set => target = value;
        }

        public Vector3 Offset
        {
            get => offset;
            set => offset = value;
        }

        public Vector3 FocusOffset
        {
            get => focusOffset;
            set => focusOffset = value;
        }

        private void LateUpdate()
        {
            if (stationViewActive)
            {
                BlendTo(stationPosition, stationRotation, stationSize);
            }
            else if (returningFromStation && target != null)
            {
                var focusPoint = target.position + focusOffset;
                BlendTo(focusPoint + offset,
                    Quaternion.LookRotation(focusPoint - (focusPoint + offset), Vector3.up), followSize);
                if (Vector3.Distance(transform.position, focusPoint + offset) < .03f &&
                    Quaternion.Angle(transform.rotation,
                        Quaternion.LookRotation(-offset, Vector3.up)) < .3f)
                {
                    returningFromStation = false;
                    SnapToTarget();
                    if (sceneCamera != null) sceneCamera.orthographicSize = followSize;
                }
            }
            else SnapToTarget();
            if (impactShakeRemaining <= 0f || target == null) return;
            impactShakeRemaining = Mathf.Max(0f, impactShakeRemaining - Time.deltaTime);
            var fade = impactShakeDuration > 0f ? impactShakeRemaining / impactShakeDuration : 0f;
            var pulse = Time.unscaledTime * 95f;
            transform.position += transform.right * (Mathf.Sin(pulse) * impactShakeStrength * fade)
                + transform.up * (Mathf.Sin(pulse * 1.37f) * impactShakeStrength * .45f * fade);
        }

        public void ShowStationView(Vector3 focusPoint, Vector3 viewOffset, float orthographicSize)
        {
            if (sceneCamera == null) sceneCamera = GetComponent<Camera>();
            if (sceneCamera == null) return;
            if (!stationViewActive && !returningFromStation)
                followSize = sceneCamera.orthographicSize;
            stationPosition = focusPoint + viewOffset;
            stationRotation = Quaternion.LookRotation(-viewOffset, Vector3.up);
            stationSize = orthographicSize;
            stationViewActive = true;
            returningFromStation = false;
        }

        public void HideStationView()
        {
            if (!stationViewActive) return;
            stationViewActive = false;
            returningFromStation = true;
        }

        private void BlendTo(Vector3 position, Quaternion rotation, float size)
        {
            if (sceneCamera == null) sceneCamera = GetComponent<Camera>();
            var blend = 1f - Mathf.Exp(-7f * Time.unscaledDeltaTime);
            transform.position = Vector3.Lerp(transform.position, position, blend);
            transform.rotation = Quaternion.Slerp(transform.rotation, rotation, blend);
            if (sceneCamera != null)
                sceneCamera.orthographicSize = Mathf.Lerp(sceneCamera.orthographicSize, size, blend);
        }

        public void PlayImpactShake(float strength = .12f, float duration = .12f)
        {
            impactShakeStrength = Mathf.Max(0f, strength);
            impactShakeDuration = Mathf.Max(0f, duration);
            impactShakeRemaining = impactShakeDuration;
        }

        public void SnapToTarget()
        {
            if (target == null)
            {
                return;
            }

            var focusPoint = target.position + focusOffset;
            transform.position = focusPoint + offset;
            transform.LookAt(focusPoint, Vector3.up);
        }
    }
}
