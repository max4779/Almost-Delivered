using AlmostDelivered.Combat;
using AlmostDelivered.Gameplay.Payload;
using UnityEngine;

namespace AlmostDelivered.Gameplay.Support
{
    /// <summary>One owner's temporary turret. Targets only mission enemies and expires on its own.</summary>
    public sealed class AutoTurret : MonoBehaviour
    {
        public const float CargoMountScale = .58f;
        public static Vector3 CargoMountLocalPosition(int index) =>
            new Vector3(index == 0 ? -.52f : .52f, 1.68f, -.48f);

        public static Transform CargoMountParent(Transform cargo)
        {
            if (cargo == null) return null;
            return cargo.Find("VisualRoot/BodyPivot") ?? cargo;
        }

        [SerializeField, Min(1f)] private float range = 16f;
        [SerializeField, Min(.1f)] private float fireInterval = .65f;
        private PayloadWaveSpawner waves;
        private float expiresAt;
        private float nextShotAt;
        private float damage;
        private Transform head;
        private LineRenderer tracer;
        private float tracerEndsAt;
        private Material bodyMaterial;
        private Material accentMaterial;
        private Material armorMaterial;
        private Material tracerMaterial;

        public string OwnerAccountId { get; private set; }
        public float Damage => damage;

        public void Configure(string ownerAccountId, PayloadWaveSpawner spawner,
            float lifetime, float shotDamage)
        {
            OwnerAccountId = ownerAccountId;
            waves = spawner;
            expiresAt = Time.time + Mathf.Max(.1f, lifetime);
            damage = Mathf.Max(.1f, shotDamage);
            nextShotAt = Time.time + .3f;
            BuildVisual();
        }

        private void Update()
        {
            if (Time.time >= expiresAt)
            {
                Destroy(gameObject);
                return;
            }
            if (tracer != null && Time.time >= tracerEndsAt) tracer.enabled = false;
            if (waves == null || Time.time < nextShotAt) return;
            var target = FindTarget();
            if (target == null) return;
            var targetPoint = target.transform.position + Vector3.up * 1f;
            var origin = head != null ? head.position : transform.position + Vector3.up * 1.45f;
            var direction = targetPoint - origin;
            var planar = Vector3.ProjectOnPlane(direction, Vector3.up);
            if (head != null && planar.sqrMagnitude > .001f)
                head.rotation = Quaternion.LookRotation(planar, Vector3.up);
            target.GetComponent<ActorHealth>()?.ApplyDamage(damage);
            if (tracer != null)
            {
                tracer.SetPosition(0, origin);
                tracer.SetPosition(1, targetPoint);
                tracer.enabled = true;
                tracerEndsAt = Time.time + .09f;
            }
            nextShotAt = Time.time + fireInterval;
        }

        private MissionMobController FindTarget()
        {
            MissionMobController closest = null;
            var bestDistance = range * range;
            var origin = head != null ? head.position : transform.position + Vector3.up * 1.45f;
            foreach (var enemy in waves.LivingEnemies)
            {
                if (enemy == null || enemy.IsDefeated) continue;
                var point = enemy.transform.position + Vector3.up;
                var distance = (point - origin).sqrMagnitude;
                if (distance >= bestDistance) continue;
                if (Physics.Linecast(origin, point, out var hit, Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore) &&
                    hit.transform != enemy.transform && !hit.transform.IsChildOf(enemy.transform))
                    continue;
                closest = enemy;
                bestDistance = distance;
            }
            return closest;
        }

        private void BuildVisual()
        {
            if (head != null) return;
            var shader = Shader.Find("Standard");
            bodyMaterial = shader != null ? new Material(shader) : null;
            if (bodyMaterial != null)
            {
                bodyMaterial.color = new Color(.13f, .22f, .27f);
            }
            accentMaterial = shader != null ? new Material(shader) : null;
            if (accentMaterial != null)
            {
                accentMaterial.color = new Color(.2f, .82f, .92f);
                accentMaterial.EnableKeyword("_EMISSION");
                accentMaterial.SetColor("_EmissionColor", new Color(.03f, .4f, .55f));
            }
            armorMaterial = shader != null ? new Material(shader) : null;
            if (armorMaterial != null) armorMaterial.color = new Color(.21f, .37f, .44f);
            CreatePart("Turret Base", PrimitiveType.Cylinder, new Vector3(0f, .18f, 0f),
                new Vector3(.72f, .16f, .72f), transform);
            var cradle = CreatePart("Turret Cradle", PrimitiveType.Cube,
                new Vector3(0f, .3f, 0f), new Vector3(.9f, .2f, .76f), transform);
            if (armorMaterial != null) cradle.GetComponent<Renderer>().sharedMaterial = armorMaterial;
            for (var side = -1; side <= 1; side += 2)
                for (var end = -1; end <= 1; end += 2)
                {
                    var clamp = CreatePart("Cargo Lock Clamp", PrimitiveType.Cube,
                        new Vector3(side * .48f, .08f, end * .29f),
                        new Vector3(.24f, .2f, .23f), transform);
                    if (armorMaterial != null)
                        clamp.GetComponent<Renderer>().sharedMaterial = armorMaterial;
                }
            CreatePart("Turret Mast", PrimitiveType.Cube, new Vector3(0f, .55f, 0f),
                new Vector3(.28f, .65f, .28f), transform);
            head = new GameObject("Turret Head").transform;
            head.SetParent(transform, false);
            head.localPosition = Vector3.up * .95f;
            CreatePart("Turret Sensor", PrimitiveType.Cube, Vector3.zero,
                new Vector3(.8f, .32f, .68f), head);
            var topPlate = CreatePart("Turret Top Armor", PrimitiveType.Cube,
                new Vector3(0f, .22f, .12f), new Vector3(.95f, .11f, .58f), head);
            if (armorMaterial != null) topPlate.GetComponent<Renderer>().sharedMaterial = armorMaterial;
            CreatePart("Rear Power Cell", PrimitiveType.Cube,
                new Vector3(0f, -.02f, -.42f), new Vector3(.55f, .34f, .26f), head);
            for (var side = -1; side <= 1; side += 2)
            {
                var sideArmor = CreatePart("Turret Side Armor", PrimitiveType.Cube,
                    new Vector3(side * .51f, -.02f, .06f),
                    new Vector3(.23f, .39f, .72f), head);
                if (armorMaterial != null)
                    sideArmor.GetComponent<Renderer>().sharedMaterial = armorMaterial;
                CreatePart("Turret Barrel", PrimitiveType.Cylinder,
                    new Vector3(side * .23f, -.05f, .7f),
                    new Vector3(.12f, .54f, .12f), head).transform.localRotation =
                    Quaternion.Euler(90f, 0f, 0f);
                var muzzle = CreatePart("Barrel Muzzle", PrimitiveType.Cylinder,
                    new Vector3(side * .23f, -.05f, 1.22f),
                    new Vector3(.17f, .08f, .17f), head);
                muzzle.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                if (armorMaterial != null)
                    muzzle.GetComponent<Renderer>().sharedMaterial = armorMaterial;
                var indicator = CreatePart("Charge Indicator", PrimitiveType.Sphere,
                    new Vector3(side * .65f, .04f, -.06f),
                    new Vector3(.11f, .11f, .11f), head);
                if (accentMaterial != null)
                    indicator.GetComponent<Renderer>().sharedMaterial = accentMaterial;
            }
            var lens = CreatePart("Turret Target Lens", PrimitiveType.Sphere,
                new Vector3(0f, .04f, .37f), new Vector3(.16f, .16f, .16f), head);
            if (accentMaterial != null) lens.GetComponent<Renderer>().sharedMaterial = accentMaterial;

            var beam = new GameObject("Turret Shot", typeof(LineRenderer));
            beam.transform.SetParent(transform, false);
            tracer = beam.GetComponent<LineRenderer>();
            tracer.useWorldSpace = true;
            tracer.positionCount = 2;
            tracer.widthMultiplier = .055f;
            tracerMaterial = new Material(Shader.Find("Sprites/Default"));
            tracer.material = tracerMaterial;
            tracer.startColor = new Color(.2f, 1f, 1f);
            tracer.endColor = new Color(.8f, 1f, 1f);
            tracer.enabled = false;
        }

        private GameObject CreatePart(string label, PrimitiveType primitive, Vector3 position,
            Vector3 scale, Transform parent)
        {
            var part = GameObject.CreatePrimitive(primitive);
            part.name = label;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            if (bodyMaterial != null) part.GetComponent<Renderer>().sharedMaterial = bodyMaterial;
            var collider = part.GetComponent<Collider>();
            if (collider != null)
            {
                if (Application.isPlaying) Destroy(collider);
                else DestroyImmediate(collider);
            }
            return part;
        }

        private void OnDestroy()
        {
            if (bodyMaterial != null) Destroy(bodyMaterial);
            if (accentMaterial != null) Destroy(accentMaterial);
            if (armorMaterial != null) Destroy(armorMaterial);
            if (tracerMaterial != null) Destroy(tracerMaterial);
        }
    }
}
