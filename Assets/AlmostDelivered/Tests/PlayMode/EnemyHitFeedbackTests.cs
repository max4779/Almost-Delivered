using System.Collections;
using AlmostDelivered.Combat;
using AlmostDelivered.Gameplay.Payload;
using AlmostDelivered.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AlmostDelivered.Tests.PlayMode
{
    public sealed class EnemyHitFeedbackTests
    {
        [UnityTest]
        public IEnumerator DamageFlashRestoresPlanetTint()
        {
            var enemy = new GameObject("Tinted Enemy", typeof(ActorHealth));
            var material = new Material(Shader.Find("Standard"));
            var visual = new GameObject("VisualRoot");
            visual.transform.SetParent(enemy.transform, false);
            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.transform.SetParent(visual.transform, false);
            var renderer = body.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            var original = new Color(.34f, .55f, .35f);
            var block = new MaterialPropertyBlock();
            block.SetColor("_Color", original);
            renderer.SetPropertyBlock(block);

            try
            {
                enemy.AddComponent<EnemyHitFeedback>().Bind(MissionMobArchetype.Melee);
                enemy.GetComponent<ActorHealth>().ApplyDamage(10f);
                yield return new WaitForSeconds(.2f);
                renderer.GetPropertyBlock(block);
                var restored = block.GetColor("_Color");
                Assert.That(restored.r, Is.EqualTo(original.r).Within(.001f));
                Assert.That(restored.g, Is.EqualTo(original.g).Within(.001f));
                Assert.That(restored.b, Is.EqualTo(original.b).Within(.001f));
            }
            finally
            {
                Object.DestroyImmediate(enemy);
                Object.DestroyImmediate(material);
            }
        }
    }
}
