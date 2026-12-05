using AlmostDelivered.Frontend;
using UnityEngine;

namespace AlmostDelivered.Gameplay.Payload
{
    /// <summary>Planet-specific field uniforms and equipment silhouettes on shared enemy roles.</summary>
    public static class MissionPlanetEnemyStyle
    {
        public static void Apply(Transform visual, MissionMobArchetype archetype, int planetId)
        {
            if (visual == null) return;
            var body = planetId == MissionPlanetCatalog.QuarryWorld
                ? new Color(.58f, .31f, .22f)
                : planetId == MissionPlanetCatalog.IcePortWorld
                    ? new Color(.67f, .79f, .83f)
                    : new Color(.34f, .55f, .35f);
            var armor = planetId == MissionPlanetCatalog.QuarryWorld
                ? new Color(.24f, .22f, .2f)
                : planetId == MissionPlanetCatalog.IcePortWorld
                    ? new Color(.14f, .27f, .34f)
                    : new Color(.28f, .39f, .25f);
            var accent = planetId == MissionPlanetCatalog.QuarryWorld
                ? new Color(.95f, .53f, .15f)
                : planetId == MissionPlanetCatalog.IcePortWorld
                    ? new Color(.32f, .86f, .96f)
                    : new Color(.67f, .83f, .39f);
            var block = new MaterialPropertyBlock();
            foreach (var renderer in visual.GetComponentsInChildren<Renderer>(true))
            {
                var name = renderer.gameObject.name;
                var color = name == "Body" || name == "Head" || name.Contains("Arm")
                    ? body
                    : name.Contains("Shield") || name.Contains("Leg") || name == "Cape"
                        ? armor : accent;
                block.SetColor("_Color", color);
                renderer.SetPropertyBlock(block);
            }

            var pivot = visual.Find("BodyPivot");
            if (pivot == null) return;
            var bodyRenderer = pivot.Find("Body")?.GetComponent<Renderer>();
            var material = bodyRenderer != null ? bodyRenderer.sharedMaterial : null;
            if (material == null) return;
            var chest = AddPart("Planet Chest Armor", pivot,
                new Vector3(0f, 1.04f, .25f),
                planetId == MissionPlanetCatalog.QuarryWorld
                    ? new Vector3(.73f, .55f, .16f) : new Vector3(.62f, .38f, .09f), material);
            Tint(chest, armor);
            var badge = AddPart("Planet Unit Badge", pivot,
                new Vector3(.18f, 1.2f, .34f), new Vector3(.16f, .14f, .035f), material);
            Tint(badge, accent);
            if (planetId == MissionPlanetCatalog.QuarryWorld)
            {
                Tint(AddPart("Mining Helmet", pivot, new Vector3(0f, 1.94f, 0f),
                    new Vector3(.66f, .15f, .54f), material), armor);
            }
            else if (planetId == MissionPlanetCatalog.IcePortWorld)
            {
                Tint(AddPart("Thermal Visor", pivot, new Vector3(0f, 1.72f, .28f),
                    new Vector3(.49f, .14f, .08f), material), accent);
            }

            if (archetype == MissionMobArchetype.Shield)
            {
                var shield = pivot.Find("LeftArmPivot/Shield Grip/Shield");
                if (shield != null)
                {
                    shield.localScale = planetId == MissionPlanetCatalog.QuarryWorld
                        ? new Vector3(1.88f, 1.42f, .22f)
                        : planetId == MissionPlanetCatalog.CivicWorld
                            ? new Vector3(1.45f, 1.2f, .14f)
                            : new Vector3(1.7f, 1.3f, .17f);
                    Tint(AddPart("Planet Shield Mark", shield.parent,
                        new Vector3(0f, .08f, .21f), new Vector3(.4f, .3f, .06f), material), accent);
                }
            }
            var weapon = pivot.Find("RightArmPivot/Weapon");
            if (archetype == MissionMobArchetype.Melee ||
                archetype == MissionMobArchetype.CargoSaboteur)
            {
                if (weapon != null)
                {
                    var tool = planetId == MissionPlanetCatalog.QuarryWorld
                        ? AddPart("Mining Hammer Head", weapon.parent,
                            new Vector3(.14f, -.45f, .75f), new Vector3(.64f, .24f, .23f), material)
                        : planetId == MissionPlanetCatalog.IcePortWorld
                            ? AddPart("Security Baton Coil", weapon.parent,
                                new Vector3(.14f, -.45f, .79f), new Vector3(.19f, .2f, .19f), material)
                            : AddPart("Pruning Blade", weapon.parent,
                                new Vector3(.14f, -.45f, .78f), new Vector3(.07f, .06f, .53f), material);
                    Tint(tool, accent);
                }
                return;
            }
            if (archetype != MissionMobArchetype.Ranged) return;
            var barrel = weapon?.Find("Carbine Barrel");
            if (barrel == null) return;
            barrel.localScale = planetId == MissionPlanetCatalog.QuarryWorld
                ? new Vector3(.14f, .48f, .14f)
                : planetId == MissionPlanetCatalog.IcePortWorld
                    ? new Vector3(.08f, .52f, .08f)
                    : new Vector3(.1f, .28f, .1f);
            var barrelRenderer = barrel.GetComponent<Renderer>();
            if (barrelRenderer != null) Tint(barrelRenderer.gameObject, accent);
            if (planetId == MissionPlanetCatalog.QuarryWorld)
                Tint(AddPart("Rivet Drum", weapon,
                    new Vector3(.14f, -.55f, .37f), new Vector3(.38f, .34f, .31f), material), armor);
            else if (planetId == MissionPlanetCatalog.IcePortWorld)
            {
                foreach (var side in new[] { -1f, 1f })
                    Tint(AddPart("Coil Rail", weapon,
                        new Vector3(.14f + side * .14f, -.33f, .73f),
                        new Vector3(.05f, .06f, .64f), material), accent);
            }
            else
                Tint(AddPart("Pneumatic Cell", weapon,
                    new Vector3(.14f, -.55f, .31f), new Vector3(.2f, .26f, .28f), material), armor);
        }

        private static GameObject AddPart(string name, Transform parent, Vector3 position,
            Vector3 scale, Material material)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.GetComponent<Renderer>().sharedMaterial = material;
            Object.Destroy(part.GetComponent<Collider>());
            return part;
        }

        private static void Tint(GameObject part, Color color)
        {
            var block = new MaterialPropertyBlock();
            block.SetColor("_Color", color);
            part.GetComponent<Renderer>().SetPropertyBlock(block);
        }
    }
}
