using System.Collections;
using AlmostDelivered.Frontend;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AlmostDelivered.Tests.PlayMode
{
    public sealed class HubTraitMenuTests
    {
        private sealed class MemoryStore : IPlayerTraitStore
        {
            private PlayerTraitProgress saved = new PlayerTraitProgress();
            public PlayerTraitProgress Load(string accountId) => saved.Copy();
            public void Save(string accountId, PlayerTraitProgress progress) => saved = progress.Copy();
        }

        [UnityTest]
        public IEnumerator EquipmentOpensTraitsAndCargoAreaHasItsOwnInteraction()
        {
            var previous = SceneManager.GetActiveScene();
            yield return SceneManager.LoadSceneAsync(GameSceneFlow.DepartureHubScene, LoadSceneMode.Additive);
            var hub = SceneManager.GetSceneByName(GameSceneFlow.DepartureHubScene);
            SceneManager.SetActiveScene(hub);
            yield return null;
            GameObject remote = null;
            try
            {
                var player = Object.FindObjectOfType<HubPlayerController>();
                var menu = Object.FindObjectOfType<HubTraitMenu>();
                Assert.That(player, Is.Not.Null);
                Assert.That(menu, Is.Not.Null);
                var profile = player.GetComponent<PlayerTraitProfile>();
                Assert.That(profile, Is.Not.Null);
                Assert.That(profile.AccountId, Is.Not.Empty);
                Assert.That(profile.IsLocalOwner, Is.True);
                var floors = new[] { "Gate Zone Floor", "Equipment Zone Floor",
                    "Terminal Zone Floor", "Crew Zone Floor" };
                var triggers = new[] { "Deployment Gate Trigger", "Weapon Station Trigger",
                    "Mission Terminal Trigger", "Crew Trait Trigger" };
                for (var area = 0; area < floors.Length; area++)
                {
                    var floor = GameObject.Find(floors[area]);
                    var trigger = GameObject.Find(triggers[area]);
                    Assert.That(floor, Is.Not.Null);
                    Assert.That(trigger, Is.Not.Null);
                    Assert.That(floor.GetComponent<Collider>(), Is.Null);
                    Assert.That(floor.transform.position.y, Is.EqualTo(.025f).Within(.001f));
                    Assert.That(floor.GetComponent<Renderer>().enabled, Is.False,
                        "Interaction zones use painted lines instead of filled floor panels.");
                }
                Assert.That(GameObject.Find("Deployment Gate Trigger").transform.position.x,
                    Is.EqualTo(HubDepartureFlow.PortalCenter.x).Within(.01f));
                profile.BindLocalAccount("hub-ui-test", new MemoryStore());
                Assert.That(GameObject.Find("Open Traits"), Is.Null);
                menu.Open();
                Assert.That(menu.IsOpen, Is.False);
                var equipment = GameObject.Find("Weapon Station Trigger").GetComponent<HubWeaponStation>();
                var equipmentBounds = equipment.GetComponent<Collider>().bounds;
                player.transform.position = new Vector3(equipmentBounds.center.x, 1f,
                    equipmentBounds.center.z);
                Physics.SyncTransforms();
                equipment.SendMessage("OnTriggerEnter", player.GetComponent<CharacterController>());
                Assert.That(equipment.CanSelect, Is.True);
                remote = new GameObject("Remote Test Player", typeof(CharacterController),
                    typeof(HubPlayerController), typeof(PlayerTraitProfile));
                remote.transform.position = new Vector3(11f, 1f, .8f);
                remote.GetComponent<PlayerTraitProfile>().BindRemoteAccount("remote-test", new PlayerTraitProgress());
                yield return null;
                equipment.SendMessage("OnTriggerEnter", remote.GetComponent<CharacterController>());
                Assert.That(remote.GetComponent<PlayerTraitProfile>().IsLocalOwner, Is.False);
                Assert.That(equipment.CanSelect, Is.True,
                    "A remote player entering the same area must not replace the local player.");
                Assert.That(equipment.OpenMenu(), Is.True);
                equipment.OpenTraitMenu();
                Assert.That(menu.IsOpen, Is.True);
                Assert.That(GameObject.Find("Trait Card survival.syringe_pocket"), Is.Not.Null);
                Assert.That(player.IsInputLocked, Is.True);
                Assert.That(profile.Progress.AvailablePoints, Is.EqualTo(1));
                Assert.That(profile.Progress.CanInvest("combat.counter"), Is.False);
                menu.Invest0();
                Assert.That(profile.Progress.Rank("combat.cargo_fire"), Is.EqualTo(1));
                Assert.That(profile.Progress.AvailablePoints, Is.Zero);
                Assert.That(profile.Progress.CanInvest("combat.counter"), Is.False);
                menu.ResetTraits();
                Assert.That(profile.Progress.Rank("combat.cargo_fire"), Is.Zero);
                menu.Close();
                Assert.That(menu.IsOpen, Is.False);
                Assert.That(player.IsInputLocked, Is.False);

                var crew = GameObject.Find("Crew Trait Trigger").GetComponent<HubAreaStation>();
                var crewBounds = crew.GetComponent<Collider>().bounds;
                player.transform.position = new Vector3(crewBounds.center.x, 1f, crewBounds.center.z);
                Physics.SyncTransforms();
                crew.SendMessage("OnTriggerEnter", player.GetComponent<CharacterController>());
                Assert.That(crew.AreaType, Is.EqualTo(HubAreaType.CargoPreparation));
                Assert.That(crew.Open(), Is.True);
                Assert.That(crew.IsMenuOpen, Is.True);
                crew.Close();
                Assert.That(player.IsInputLocked, Is.False);
                var terminal = GameObject.Find("Mission Terminal Trigger").GetComponent<HubAreaStation>();
                var terminalBounds = terminal.GetComponent<Collider>().bounds;
                player.transform.position = new Vector3(terminalBounds.center.x, 1f,
                    terminalBounds.center.z);
                Physics.SyncTransforms();
                terminal.SendMessage("OnTriggerEnter", player.GetComponent<CharacterController>());
                Assert.That(terminal.CanInteract, Is.True);
                Assert.That(terminal.Open(), Is.True);
                Assert.That(terminal.IsMenuOpen, Is.True);
                terminal.Close();
                Assert.That(player.IsInputLocked, Is.False);
            }
            finally
            {
                if (remote != null) Object.DestroyImmediate(remote);
                SceneManager.SetActiveScene(previous);
            }
            yield return SceneManager.UnloadSceneAsync(hub);
        }
    }
}
