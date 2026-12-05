using UnityEngine;

namespace AlmostDelivered.Frontend
{
    /// <summary>Applies one hub-wide visual theme without changing collision or station behavior.</summary>
    public sealed class HubThemeController : MonoBehaviour
    {
        public string ActiveThemeId { get; private set; } = "decor.standard";

        public void Apply(string themeId)
        {
            if (CosmeticCatalog.Find(CosmeticCategory.HubDecoration, themeId) == null)
                themeId = "decor.standard";
            ActiveThemeId = themeId;

            var variants = transform.Find("Base Themes");
            if (variants != null)
            {
                SetActive(variants, "Corporate Theme", themeId == "decor.standard");
                SetActive(variants, "Neon Theme", themeId == "decor.neon");
                SetActive(variants, "Garden Theme", themeId == "decor.garden");
            }

            var layout = transform.Find("Layout");
            if (layout == null) return;
            Color floor, wall, equipment, terminal, crew, appearance, light;
            float brightness;
            switch (themeId)
            {
                case "decor.neon":
                    floor = new Color(.17f, .20f, .27f);
                    wall = new Color(.17f, .15f, .27f);
                    equipment = new Color(.10f, .38f, .48f);
                    terminal = new Color(.38f, .17f, .46f);
                    crew = new Color(.17f, .39f, .39f);
                    appearance = new Color(.43f, .19f, .38f);
                    light = new Color(.53f, .77f, 1f);
                    brightness = .73f;
                    break;
                case "decor.garden":
                    floor = new Color(.34f, .43f, .34f);
                    wall = new Color(.31f, .44f, .32f);
                    equipment = new Color(.25f, .43f, .38f);
                    terminal = new Color(.35f, .38f, .33f);
                    crew = new Color(.28f, .52f, .33f);
                    appearance = new Color(.49f, .39f, .34f);
                    light = new Color(1f, .89f, .68f);
                    brightness = .85f;
                    break;
                default:
                    floor = new Color(.47f, .52f, .52f);
                    wall = new Color(.72f, .76f, .74f);
                    equipment = new Color(.16f, .34f, .34f);
                    terminal = new Color(.29f, .21f, .36f);
                    crew = new Color(.27f, .51f, .36f);
                    appearance = new Color(.46f, .29f, .36f);
                    light = new Color(.85f, .89f, .87f);
                    brightness = .9f;
                    break;
            }

            Tint(layout, "Floor", floor);
            Tint(layout, "North Wall", wall);
            Tint(layout, "West Wall", wall);
            Tint(layout, "East Wall", wall);
            TintZone(layout, "Equipment", equipment);
            TintZone(layout, "Mission", terminal);
            TintZone(layout, "Crew", crew);
            TintZone(layout, "Appearance", appearance);
            var sun = GameObject.Find("Hub Directional Light")?.GetComponent<Light>();
            if (sun != null)
            {
                sun.color = light;
                sun.intensity = brightness;
            }
            RenderSettings.ambientLight = themeId == "decor.neon"
                ? new Color(.18f, .21f, .3f)
                : themeId == "decor.garden" ? new Color(.35f, .41f, .31f)
                    : new Color(.32f, .35f, .34f);
        }

        private static void SetActive(Transform parent, string name, bool active)
        {
            var variant = parent.Find(name);
            if (variant != null) variant.gameObject.SetActive(active);
        }

        private static void Tint(Transform parent, string name, Color color)
        {
            var renderer = parent.Find(name)?.GetComponent<Renderer>();
            if (renderer == null) return;
            var properties = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(properties);
            properties.SetColor("_Color", color);
            renderer.SetPropertyBlock(properties);
        }

        private static void TintZone(Transform layout, string name, Color color)
        {
            var zone = layout.Find("Painted Station Zones/" + name);
            if (zone == null) return;
            foreach (var renderer in zone.GetComponentsInChildren<Renderer>())
            {
                var properties = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(properties);
                properties.SetColor("_Color", color);
                renderer.SetPropertyBlock(properties);
            }
        }
    }
}
