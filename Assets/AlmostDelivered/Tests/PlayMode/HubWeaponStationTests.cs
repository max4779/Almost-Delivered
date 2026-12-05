using System.Collections;
using AlmostDelivered.Frontend;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AlmostDelivered.Tests.PlayMode
{
    public sealed class HubWeaponStationTests
    {
        private sealed class MemoryStore : IPlayerTraitStore
        {
            public PlayerTraitProgress Load(string accountId) => new PlayerTraitProgress();
            public void Save(string accountId, PlayerTraitProgress progress) { }
        }

        private GameObject player;
        private GameObject stationObject;
        private GameObject promptObject;
        private GameObject labelObject;
        private GameObject menuObject;
        private GameObject cameraObject;

        [TearDown]
        public void TearDown()
        {
            PlayerWeaponLoadout.Select(PlayerWeaponType.Ranged);
            if (player != null) Object.DestroyImmediate(player);
            if (stationObject != null) Object.DestroyImmediate(stationObject);
            if (promptObject != null) Object.DestroyImmediate(promptObject);
            if (labelObject != null) Object.DestroyImmediate(labelObject);
            if (menuObject != null) Object.DestroyImmediate(menuObject);
            if (cameraObject != null) Object.DestroyImmediate(cameraObject);
        }

        [Test]
        public void StationChangesWeaponOnlyWhenPlayerIsNearby()
        {
            player = new GameObject("Player", typeof(CharacterController), typeof(HubPlayerController));
            player.AddComponent<PlayerTraitProfile>().BindLocalAccount("test-local", new MemoryStore());
            var visual = new GameObject("VisualRoot").transform;
            visual.SetParent(player.transform, false);
            var ranged = new GameObject("RangedWeapon").transform;
            ranged.SetParent(visual, false);
            var melee = new GameObject("MeleeWeapon").transform;
            melee.SetParent(visual, false);
            melee.gameObject.SetActive(false);
            stationObject = new GameObject("Station", typeof(BoxCollider), typeof(HubWeaponStation));
            promptObject = new GameObject("Prompt", typeof(TextMesh));
            labelObject = new GameObject("Selection", typeof(TextMesh));
            menuObject = new GameObject("Weapon Menu");
            var station = stationObject.GetComponent<HubWeaponStation>();
            cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(QuarterViewCamera));
            cameraObject.tag = "MainCamera";
            var follow = cameraObject.GetComponent<QuarterViewCamera>();
            follow.Target = player.transform;
            station.Configure(promptObject.GetComponent<TextMesh>(), labelObject.GetComponent<TextMesh>());
            station.ConfigureMenu(menuObject, null, null, null);

            Assert.That(station.Select(PlayerWeaponType.Melee), Is.False);
            stationObject.SendMessage("OnTriggerEnter", player.GetComponent<CharacterController>());
            Assert.That(station.CanSelect, Is.True);
            Assert.That(station.OpenMenu(), Is.True);
            Assert.That(follow.IsStationViewActive, Is.True);
            Assert.That(player.GetComponent<HubPlayerController>().IsInputLocked, Is.True);
            Assert.That(station.Select(PlayerWeaponType.Melee), Is.True);
            Assert.That(PlayerWeaponLoadout.Selected, Is.EqualTo(PlayerWeaponType.Melee));
            Assert.That(ranged.gameObject.activeSelf, Is.False);
            Assert.That(melee.gameObject.activeSelf, Is.True);
            Assert.That(labelObject.GetComponent<TextMesh>().text, Does.Contain("근접"));
            station.CloseMenu();
            Assert.That(follow.IsStationViewActive, Is.False);
            Assert.That(station.IsMenuOpen, Is.False);
            Assert.That(player.GetComponent<HubPlayerController>().IsInputLocked, Is.False);
            Assert.That(station.Select(PlayerWeaponType.Ranged), Is.False);
            stationObject.SendMessage("OnTriggerExit", player.GetComponent<CharacterController>());
            Assert.That(station.CanSelect, Is.False);
        }

        [Test]
        public void SelectionRequiresPlayerCenterInsideColoredFloorBounds()
        {
            player = new GameObject("Player", typeof(CharacterController), typeof(HubPlayerController));
            player.AddComponent<PlayerTraitProfile>().BindLocalAccount("test-local", new MemoryStore());
            stationObject = new GameObject("Station", typeof(BoxCollider), typeof(HubWeaponStation));
            stationObject.transform.position = new Vector3(11.5f, 1.5f, .8f);
            stationObject.GetComponent<BoxCollider>().size = new Vector3(6.5f, 3f, 7f);
            var station = stationObject.GetComponent<HubWeaponStation>();
            var controller = player.GetComponent<CharacterController>();

            player.transform.position = new Vector3(8.3f, 1f, .8f);
            Physics.SyncTransforms();
            stationObject.SendMessage("OnTriggerEnter", controller);
            Assert.That(station.CanSelect, Is.True);

            player.transform.position = new Vector3(8.2f, 1f, .8f);
            Physics.SyncTransforms();
            Assert.That(station.CanSelect, Is.False);
        }

        [UnityTest]
        public IEnumerator CargoLoadoutPreviewsSelectionAndChargesOnlyOnBatchPurchase()
        {
            var previous = SceneManager.GetActiveScene();
            yield return SceneManager.LoadSceneAsync(GameSceneFlow.DepartureHubScene,
                LoadSceneMode.Additive);
            var hub = SceneManager.GetSceneByName(GameSceneFlow.DepartureHubScene);
            SceneManager.SetActiveScene(hub);
            yield return null;
            try
            {
                RemoteTraitSync.ResetAfterAccountChange();
                var station = Object.FindObjectOfType<HubWeaponStation>();
                var actor = Object.FindObjectOfType<HubPlayerController>();
                Assert.That(station, Is.Not.Null);
                Assert.That(actor, Is.Not.Null);
                var profile = actor.GetComponent<PlayerTraitProfile>();
                profile.BindLocalAccount("hub-upgrade-test", new MemoryStore());
                Assert.That(profile.SetCredits(70), Is.True);
                var cargoArea = GameObject.Find("Crew Trait Trigger").GetComponent<HubAreaStation>();
                var bounds = cargoArea.GetComponent<Collider>().bounds;
                actor.transform.position = new Vector3(bounds.center.x, 1f, bounds.center.z);
                Physics.SyncTransforms();
                cargoArea.SendMessage("OnTriggerEnter", actor.GetComponent<CharacterController>());
                Assert.That(cargoArea.AreaType, Is.EqualTo(HubAreaType.CargoPreparation));
                var originalMask = Camera.main.cullingMask;
                Assert.That(cargoArea.Open(), Is.True);
                Assert.That(station.IsCargoMenuOpen, Is.True);
                Assert.That(Camera.main.cullingMask, Is.EqualTo(1 << 29));
                var previewModel = GameObject.Find("Cargo Preview Model");
                Assert.That(previewModel, Is.Not.Null);
                Assert.That(previewModel.transform.position.x, Is.EqualTo(9f).Within(.1f));
                Assert.That(previewModel.layer, Is.EqualTo(29));
                Assert.That(station.ToggleSupport("support.turret"), Is.True);
                Assert.That(station.AdjustSupport("support.turret", 1), Is.True);
                var secondTurret = previewModel.transform.Find("Cargo Turret Mount 1");
                Assert.That(secondTurret.gameObject.activeSelf, Is.True);
                Assert.That(station.AdjustSupport("support.turret", 1), Is.False);
                Assert.That(station.AdjustSupport("support.turret", -1), Is.True);
                Assert.That(secondTurret.gameObject.activeSelf, Is.False);
                Assert.That(station.ToggleSupport("support.cargo_shield"), Is.True);
                Assert.That(station.ToggleSupport("support.shield"), Is.True);
                Assert.That(GameObject.Find("Personal Shield Preview").activeSelf, Is.True);
                Assert.That(station.BuyFuelPack(), Is.True);
                Assert.That(station.AdjustFuelPack(-1), Is.True);
                Assert.That(station.AdjustFuelPack(1), Is.True);
                Assert.That(profile.Progress.credits, Is.EqualTo(70));
                Assert.That(GameObject.Find("Cargo Turret Mount 0").activeSelf, Is.True);
                Assert.That(GameObject.Find("Cargo Shield Preview").activeSelf, Is.True);
                Assert.That(station.BuyCurrentUpgrades(), Is.True);
                Assert.That(profile.Progress.credits, Is.Zero);
                Assert.That(profile.Progress.preparedTurrets, Is.EqualTo(1));
                Assert.That(profile.Progress.preparedCargoShields, Is.EqualTo(1));
                Assert.That(profile.Progress.preparedShields, Is.EqualTo(1));
                Assert.That(profile.Progress.preparedFuelPack, Is.True);
                cargoArea.Close();
                Assert.That(Camera.main.cullingMask, Is.EqualTo(originalMask));
                Assert.That(previewModel.transform.position.x, Is.GreaterThan(10000f));
                profile.TakePreparedSupport(out var turrets, out var shields,
                    out var cargoShields, out var fuelPack);
                Assert.That(turrets, Is.EqualTo(1));
                Assert.That(shields, Is.EqualTo(1));
                Assert.That(cargoShields, Is.EqualTo(1));
                Assert.That(fuelPack, Is.True);
                Assert.That(profile.Progress.preparedTurrets, Is.Zero);
            }
            finally
            {
                RemoteTraitSync.ResetAfterAccountChange();
                SceneManager.SetActiveScene(previous);
            }
            yield return SceneManager.UnloadSceneAsync(hub);
        }
    }
}
