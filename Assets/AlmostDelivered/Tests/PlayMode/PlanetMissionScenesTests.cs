using System.Collections;
using AlmostDelivered.Frontend;
using AlmostDelivered.Gameplay.Payload;
using AlmostDelivered.MapGeneration;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AlmostDelivered.Tests.PlayMode
{
    public sealed class PlanetMissionScenesTests
    {
        [UnityTest]
        public IEnumerator EachPlanetHasItsOwnGeneratedEscortMap()
        {
            var previous = SceneManager.GetActiveScene();
            foreach (var planet in MissionPlanetCatalog.All)
            {
                yield return SceneManager.LoadSceneAsync(planet.SceneName, LoadSceneMode.Additive);
                var scene = SceneManager.GetSceneByName(planet.SceneName);
                SceneManager.SetActiveScene(scene);
                yield return null;
                try
                {
                    var root = scene.GetRootGameObjects()[0];
                    var theme = root.GetComponent<MissionEnvironmentThemeApplier>();
                    var map = root.GetComponentInChildren<MissionMapGenerator>();
                    var mission = root.GetComponentInChildren<PayloadMissionController>();
                    var waves = root.GetComponentInChildren<PayloadWaveSpawner>();
                    var sides = root.GetComponentInChildren<SideMissionDirector>();
                    Assert.That(theme, Is.Not.Null, planet.Name);
                    Assert.That(theme.Theme.DisplayName, Is.EqualTo(planet.Name));
                    Assert.That(map.Theme, Is.EqualTo(theme.Theme.MapTheme));
                    Assert.That(map.GeneratedRoot, Is.Not.Null);
                    Assert.That(map.GeneratedRoot.Find("Blocking Obstacles").childCount,
                        Is.GreaterThan(100));
                    Assert.That(mission.RoutePlan, Is.Not.Null);
                    Assert.That(mission.RoutePlan.TotalLength, Is.GreaterThan(250f));
                    Assert.That(sides.Count, Is.EqualTo(2));
                    Assert.That(waves.PlanetId, Is.EqualTo(planet.Id));
                }
                finally
                {
                    SceneManager.SetActiveScene(previous);
                }
                yield return SceneManager.UnloadSceneAsync(scene);
            }
        }
    }
}
