using UnityEngine;
using UnityEngine.UI;

namespace AlmostDelivered.Frontend
{
    /// <summary>Keeps the title background and crew still while the cargo hovers.</summary>
    public sealed class FrontendTitleMotion : MonoBehaviour
    {
        private RectTransform cargo;
        private RawImage cargoGlow;
        private Image[] dust;
        private Vector2 cargoOrigin;
        private float elapsed;

        public void Configure(RectTransform cargoLayer, RawImage glow = null, Image[] particles = null)
        {
            cargo = cargoLayer;
            cargoGlow = glow;
            dust = particles;
            if (cargo != null) cargoOrigin = cargo.anchoredPosition;
        }

        private void Update()
        {
            elapsed += Mathf.Min(Time.unscaledDeltaTime, .05f);

            // The cargo visibly hovers in place. Its light breathes with the engine.
            var hover = Mathf.Sin(elapsed * 1.6f) * 9f;
            if (cargo != null)
            {
                cargo.anchoredPosition = cargoOrigin + Vector2.up * hover;
                cargo.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(elapsed * .8f) * .45f);
            }
            if (cargoGlow != null)
            {
                var pulse = .5f + .5f * Mathf.Sin(elapsed * 3.2f);
                cargoGlow.color = new Color(.19f, .95f, .91f, .08f + pulse * .09f);
                cargoGlow.rectTransform.anchoredPosition = Vector2.up * hover;
            }

            if (dust == null) return;
            for (var i = 0; i < dust.Length; i++)
            {
                var mote = dust[i];
                if (mote == null) continue;
                var phase = i * 2.39996f;
                mote.rectTransform.anchoredPosition = new Vector2(
                    Mathf.Sin(elapsed * (.19f + i % 4 * .025f) + phase) * 9f,
                    Mathf.Sin(elapsed * (.13f + i % 5 * .02f) + phase) * 17f);
                var alpha = .085f + .065f * (.5f + .5f * Mathf.Sin(elapsed * .7f + phase));
                mote.color = new Color(.72f, .88f, .89f, alpha);
            }
        }

    }
}
