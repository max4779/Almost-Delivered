using System.Collections;
using AlmostDelivered.Combat;
using AlmostDelivered.Gameplay.Payload;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AlmostDelivered.Tests.PlayMode
{
    public sealed class CargoTrailerConvoyTests
    {
        [UnityTest]
        public IEnumerator RecoveredCargoAddsSeparateModulesThatFollowTheRoute()
        {
            var root = new GameObject("Trailer test root");
            try
            {
                var player = new GameObject("Player", typeof(ActorHealth), typeof(CombatTeam));
                player.transform.SetParent(root.transform, false);
                player.GetComponent<CombatTeam>().Team = CombatTeamId.Player;
                var cargo = new GameObject("Payload");
                cargo.transform.SetParent(root.transform, false);
                var mission = new GameObject("Mission", typeof(PayloadMissionController));
                mission.transform.SetParent(root.transform, false);
                var controller = mission.GetComponent<PayloadMissionController>();
                controller.Configure(true, 427, new Rect(-70f, -70f, 140f, 140f),
                    player.transform, cargo.transform, null, null, 10f, 0f, 4.5f);
                var convoy = cargo.AddComponent<CargoTrailerConvoy>();
                convoy.Configure(controller);
                var firstLoad = new GameObject("First bonus cargo");
                var secondLoad = new GameObject("Second bonus cargo");
                convoy.Attach(firstLoad);
                convoy.Attach(secondLoad);

                Assert.That(convoy.AttachedCount, Is.EqualTo(2));
                var first = cargo.transform.Find("Cargo Trailer 1");
                var second = cargo.transform.Find("Cargo Trailer 2");
                Assert.That(firstLoad.transform.IsChildOf(first), Is.True);
                Assert.That(secondLoad.transform.IsChildOf(second), Is.True);
                foreach (var collider in first.GetComponentsInChildren<Collider>())
                    Assert.That(collider.enabled, Is.False);
                foreach (var collider in second.GetComponentsInChildren<Collider>())
                    Assert.That(collider.enabled, Is.False);

                player.transform.position = cargo.transform.position;
                controller.Tick(1f);
                convoy.RefreshPose();
                Assert.That(controller.Snapshot.RouteDistance, Is.EqualTo(10f));
                var route = controller.RoutePlan;
                AssertPlanarPosition(first.position, route.EvaluateDistance(7.3f));
                AssertPlanarPosition(second.position, route.EvaluateDistance(4.6f));
                Assert.That(Vector3.Angle(first.forward, route.EvaluateDirection(7.3f)),
                    Is.LessThan(.1f));

                yield return new WaitForSeconds(.65f);
                Assert.That(firstLoad.transform.localPosition.y, Is.EqualTo(.62f).Within(.01f));
                Assert.That(secondLoad.transform.localPosition.y, Is.EqualTo(.62f).Within(.01f));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void AssertPlanarPosition(Vector3 actual, Vector3 expected)
        {
            Assert.That(actual.x, Is.EqualTo(expected.x).Within(.01f));
            Assert.That(actual.z, Is.EqualTo(expected.z).Within(.01f));
        }
    }
}
