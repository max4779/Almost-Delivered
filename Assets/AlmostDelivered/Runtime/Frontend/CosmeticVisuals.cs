using UnityEngine;

namespace AlmostDelivered.Frontend
{
    /// <summary>Paints presentation meshes only; colliders and gameplay data remain untouched.</summary>
    public static class CosmeticVisuals
    {
        private static Texture2D stripe;
        private static Texture2D dots;
        private static Texture2D chevron;
        private static Texture2D hazard;

        public static void ApplyCharacter(GameObject actor, CosmeticLoadout loadout)
        {
            if (actor == null || loadout == null) return;
            var visual = actor.transform.Find("VisualRoot");
            if (visual == null) return;
            var color = CosmeticCatalog.Find(CosmeticCategory.CharacterColor,
                loadout.characterColorId)?.Tint ?? new Color(.05f, .55f, .62f);
            var pattern = Pattern(loadout.characterPatternId);
            foreach (var renderer in visual.GetComponentsInChildren<Renderer>(true))
            {
                switch (renderer.gameObject.name)
                {
                    case "Body":
                    case "Head":
                    case "LeftArm":
                    case "RightArm":
                        Paint(renderer, color, pattern);
                        break;
                }
            }
        }

        public static void ApplyCargo(GameObject cargo, CosmeticLoadout loadout)
        {
            if (cargo == null || loadout == null) return;
            var visual = cargo.transform.Find("VisualRoot");
            if (visual == null) return;
            var color = CosmeticCatalog.Find(CosmeticCategory.CargoColor,
                loadout.cargoColorId)?.Tint ?? new Color(.18f, .28f, .38f);
            var pattern = Pattern(loadout.cargoPatternId);
            foreach (var renderer in visual.GetComponentsInChildren<Renderer>(true))
            {
                var name = renderer.gameObject.name;
                if (name == "CargoHull" || name == "CargoCanister" || name.StartsWith("Thruster"))
                    Paint(renderer, color, pattern);
                else if (name == "ProwArmor")
                    Paint(renderer, color, Texture2D.whiteTexture);
            }
        }

        private static void Paint(Renderer renderer, Color tint, Texture texture)
        {
            var properties = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(properties);
            properties.SetColor("_Color", tint);
            properties.SetTexture("_MainTex", texture);
            renderer.SetPropertyBlock(properties);
        }

        private static Texture Pattern(string id)
        {
            if (id == "pattern.stripe") return stripe ?? (stripe = BuildPattern(false));
            if (id == "pattern.dot") return dots ?? (dots = BuildPattern(true));
            if (id == "pattern.chevron") return chevron ?? (chevron = BuildCargoPattern(false));
            if (id == "pattern.hazard") return hazard ?? (hazard = BuildCargoPattern(true));
            return Texture2D.whiteTexture;
        }

        private static Texture2D BuildCargoPattern(bool warning)
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = warning ? "Cargo warning bands" : "Cargo chevrons",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Point,
                hideFlags = HideFlags.DontSave
            };
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var marked = warning
                    ? ((x + y * 2) % 32) < 10
                    : (Mathf.Abs(x - 32) + y * 2) % 32 < 8;
                texture.SetPixel(x, y, marked ? new Color(.15f, .18f, .2f) : Color.white);
            }
            texture.Apply();
            return texture;
        }

        private static Texture2D BuildPattern(bool dotted)
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = dotted ? "Cosmetic dots" : "Cosmetic diagonal stripes",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Point,
                hideFlags = HideFlags.DontSave
            };
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var marked = dotted
                    ? Mathf.Pow((x % 16) - 8, 2) + Mathf.Pow((y % 16) - 8, 2) < 18
                    : ((x + y) % 22) < 7;
                texture.SetPixel(x, y, marked ? new Color(.46f, .5f, .51f) : Color.white);
            }
            texture.Apply();
            return texture;
        }
    }
}
