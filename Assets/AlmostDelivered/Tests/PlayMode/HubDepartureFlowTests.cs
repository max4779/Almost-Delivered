using System.Collections;
using AlmostDelivered.Frontend;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AlmostDelivered.Tests.PlayMode
{
    public sealed class HubDepartureFlowTests
    {
        [UnityTest]
        public IEnumerator SoloTeleporterOpensOnlyAfterMissionSelectionAndReadyButton()
        {
            var previous = SceneManager.GetActiveScene();
            yield return SceneManager.LoadSceneAsync(GameSceneFlow.DepartureHubScene,
                LoadSceneMode.Additive);
            var scene = SceneManager.GetSceneByName(GameSceneFlow.DepartureHubScene);
            SceneManager.SetActiveScene(scene);
            yield return null;
            try
            {
                var flow = Object.FindObjectOfType<HubDepartureFlow>();
                var trigger = GameObject.Find("Deployment Gate Trigger");
                Assert.That(flow, Is.Not.Null);
                Assert.That(trigger, Is.Not.Null);
                Assert.That(trigger.transform.position.x, Is.EqualTo(0f).Within(.01f));
                var button = GameObject.Find("Right side ready button");
                Assert.That(button.transform.position.x,
                    Is.EqualTo(HubDepartureFlow.ReadyButtonPosition.x).Within(.01f));
                Assert.That(button.transform.position.x, Is.LessThan(8f));
                Assert.That(trigger.GetComponent<BoxCollider>().size.x,
                    Is.EqualTo(HubDepartureFlow.PortalTriggerSize.x).Within(.01f));
                Assert.That(flow.IsOpen, Is.False);
                flow.ToggleLocalReady();
                Assert.That(flow.ReadyCount, Is.Zero,
                    "The ready button cannot bypass mission selection.");

                flow.SelectCargoRecovery();
                Assert.That(flow.SelectedMissionId, Is.EqualTo(HubDepartureFlow.CargoRecoveryMission));
                Assert.That(flow.IsOpen, Is.False);
                var player = Object.FindObjectOfType<HubPlayerController>();
                PlaceAtReadyButton(player);
                flow.ToggleLocalReady();
                Assert.That(flow.ReadyCount, Is.EqualTo(1));
                Assert.That(flow.IsOpen, Is.True);
                yield return null;
                var field = GameObject.Find("Teleport energy field");
                Assert.That(field, Is.Not.Null);
                Assert.That(field.transform.localScale.x, Is.EqualTo(6.3f).Within(.01f));
                Assert.That(field.transform.localScale.y, Is.EqualTo(7.6f).Within(.01f));
                Assert.That(field.activeSelf, Is.True);
                var ripples = field.GetComponent<PortalFieldRipple>();
                Assert.That(ripples, Is.Not.Null);
                yield return new WaitForSeconds(.05f);
                Assert.That(ripples.Opening, Is.GreaterThan(0f));
                PlaceAtReadyButton(player);
                flow.ToggleLocalReady();
                Assert.That(flow.IsOpen, Is.False);
                var oldButtonPosition = flow.ReadyButton.transform.position;
                flow.ReadyButton.transform.position += Vector3.right * 2f;
                Physics.SyncTransforms();
                Assert.That(flow.IsAtReadyButton, Is.False,
                    "Moving the console must also move its interaction area.");
                PlaceAtReadyButton(player);
                Assert.That(flow.IsAtReadyButton, Is.True);
                Assert.That(flow.ReadyButton.transform.position.x,
                    Is.GreaterThan(oldButtonPosition.x + 1.9f));
                Assert.That(trigger.transform.position.x,
                    Is.EqualTo(HubDepartureFlow.PortalCenter.x).Within(.01f));

                var missionPanel = GameObject.Find("Hub Canvas").transform
                    .Find("Mission Terminal Overlay/Mission Terminal Panel");
                Assert.That(missionPanel.Find("Planet Star Map/Planet 1"), Is.Not.Null);
                Assert.That(missionPanel.Find("Planet Star Map/Planet 2"), Is.Not.Null);
                Assert.That(missionPanel.Find("Planet Star Map/Planet 3"), Is.Not.Null);
                var planetPreview = missionPanel.Find("Planet Star Map/Planet 2");
                Assert.That(planetPreview.GetComponent<PlanetPreview3D>(), Is.Not.Null);
                Assert.That(planetPreview.GetComponent<UnityEngine.UI.RawImage>().texture,
                    Is.TypeOf<RenderTexture>());
                missionPanel.Find("Planet Star Map/Planet 2")
                    .GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                Assert.That(missionPanel.Find("Mission Terminal Briefing")
                    .GetComponent<UnityEngine.UI.Text>().text, Does.Contain("광산 해방단"));
                Assert.That(missionPanel.Find("Mission Terminal Briefing")
                    .GetComponent<UnityEngine.UI.Text>().text,
                    Does.Not.Contain(MissionPlanetCatalog.ById(MissionPlanetCatalog.QuarryWorld).RightsStatus));
                Assert.That(missionPanel.Find("Planet Star Map/Planet Label 2")
                    .GetComponent<UnityEngine.UI.Text>().text, Does.Contain("폐광 운송로"));
                Assert.That(Resources.Load<AudioClip>("Navigator/PlanetQuarry"), Is.Not.Null);
                missionPanel.Find("Confirm Planet Mission").GetComponent<UnityEngine.UI.Button>()
                    .onClick.Invoke();
                Assert.That(flow.SelectedMissionId, Is.EqualTo(MissionPlanetCatalog.QuarryWorld));
                Assert.That(flow.ReadyCount, Is.Zero);
                flow.SelectPlanetMission(MissionPlanetCatalog.IcePortWorld);
                Assert.That(flow.SelectedMissionId, Is.EqualTo(MissionPlanetCatalog.IcePortWorld));
                Assert.That(flow.IsOpen, Is.False);

                var terminal = GameObject.Find("Departure Hub").transform
                    .Find("Stations/Mission Terminal");
                var oldBase = terminal.Find("Terminal Base");
                if (oldBase != null) Assert.That(oldBase.gameObject.activeSelf, Is.False);
                var oldTable = terminal.Find("Briefing Table");
                if (oldTable != null) Assert.That(oldTable.gameObject.activeSelf, Is.False);
                Assert.That(terminal.Find("Terminal Stand"), Is.Not.Null);

                var hub = GameObject.Find("Departure Hub").transform;
                var layout = hub.Find("Layout");
                var stationNames = new[]
                {
                    "Equipment Zone Floor", "Terminal Zone Floor", "Crew Zone Floor",
                    "Appearance Zone Floor"
                };
                var paintNames = new[] { "Equipment", "Mission", "Crew", "Appearance" };
                var triggerPaths = new[]
                {
                    "Stations/Equipment Bay/Weapon Station Trigger",
                    "Stations/Mission Terminal/Mission Terminal Trigger",
                    "Stations/Crew Access Door/Crew Trait Trigger",
                    "Stations/Appearance Workshop/Cosmetic Station Trigger"
                };
                for (var i = 0; i < stationNames.Length; i++)
                {
                    var marking = layout.Find(stationNames[i]);
                    var triggerArea = hub.Find(triggerPaths[i])?.GetComponent<BoxCollider>();
                    Assert.That(marking, Is.Not.Null, stationNames[i]);
                    Assert.That(triggerArea, Is.Not.Null, triggerPaths[i]);
                    Assert.That(marking.GetComponent<Renderer>().enabled, Is.False, stationNames[i]);
                    Assert.That(marking.GetComponent<Collider>(), Is.Null, stationNames[i]);
                    Assert.That(marking.position.y, Is.LessThan(.05f), stationNames[i]);
                    Assert.That(marking.GetComponent<Renderer>().bounds.size.x,
                        Is.EqualTo(triggerArea.bounds.size.x).Within(.05f), stationNames[i]);
                    Assert.That(marking.GetComponent<Renderer>().bounds.size.z,
                        Is.EqualTo(triggerArea.bounds.size.z).Within(.05f), stationNames[i]);
                    var paint = layout.Find("Painted Station Zones/" + paintNames[i]);
                    Assert.That(paint, Is.Not.Null, paintNames[i]);
                    Assert.That(paint.childCount, Is.GreaterThanOrEqualTo(12));
                    foreach (Transform stroke in paint)
                    {
                        Assert.That(stroke.GetComponent<Collider>(), Is.Null);
                        Assert.That(stroke.position.y, Is.LessThan(.05f));
                    }
                }
                Assert.That(layout.Find("Gate Zone Floor").GetComponent<Renderer>().enabled,
                    Is.False, "The teleporter area must remain unmarked.");
                var landmarks = hub.Find("Station Landmarks");
                Assert.That(landmarks, Is.Not.Null);
                Assert.That(landmarks.Find("Equipment Attendant"), Is.Not.Null);
                Assert.That(landmarks.Find("Appearance Attendant"), Is.Not.Null);
                Assert.That(landmarks.Find("Mission Attendant"), Is.Null);
                Assert.That(landmarks.Find("Crew Attendant"), Is.Null);
                Assert.That(hub.Find("Stations/Mission Terminal/Mission Console Visual"), Is.Not.Null);
                Assert.That(hub.Find("Stations/Equipment Bay/Weapon Shop Visual"), Is.Not.Null);
            }
            finally
            {
                SceneManager.SetActiveScene(previous);
            }
            yield return SceneManager.UnloadSceneAsync(scene);
        }

        private static void PlaceAtReadyButton(HubPlayerController player)
        {
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            var button = Object.FindObjectOfType<HubReadyButton>();
            player.transform.position = new Vector3(button.transform.position.x, 1f,
                button.transform.position.z + .16f);
            controller.enabled = true;
            Physics.SyncTransforms();
        }
    }
}
