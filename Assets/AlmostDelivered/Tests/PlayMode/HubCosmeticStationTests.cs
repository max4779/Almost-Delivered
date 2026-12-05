using System;
using System.Collections;
using AlmostDelivered.Frontend;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace AlmostDelivered.Tests.PlayMode
{
    public sealed class HubCosmeticStationTests
    {
        [Test]
        public void CosmeticChoicesStaySeparateForEachAccount()
        {
            var first = "cosmetic-test-a-" + Guid.NewGuid().ToString("N");
            var second = "cosmetic-test-b-" + Guid.NewGuid().ToString("N");
            var firstLoadout = CosmeticProfileStore.Load(first);
            Assert.That(CosmeticProfileStore.Equip(first, firstLoadout,
                CosmeticCategory.CharacterPattern, "pattern.stripe"), Is.True);
            Assert.That(CosmeticProfileStore.Load(first).characterPatternId, Is.EqualTo("pattern.stripe"));
            Assert.That(CosmeticProfileStore.Load(second).characterPatternId, Is.EqualTo("pattern.solid"));
            Assert.That(CosmeticProfileStore.Equip(first, firstLoadout,
                CosmeticCategory.CharacterColor, "unknown"), Is.False);
        }

        [UnityTest]
        public IEnumerator HubShowsCosmeticBayWithoutStaminaHud()
        {
            var previousAccount = LocalPlayerAccount.CurrentAccountId;
            LocalPlayerAccount.UseAuthenticatedAccount("cosmetic-scene-test-" + Guid.NewGuid().ToString("N"));
            var previous = SceneManager.GetActiveScene();
            yield return SceneManager.LoadSceneAsync(GameSceneFlow.DepartureHubScene, LoadSceneMode.Additive);
            var scene = SceneManager.GetSceneByName(GameSceneFlow.DepartureHubScene);
            SceneManager.SetActiveScene(scene);
            yield return null;
            try
            {
                var canvas = GameObject.Find("Hub Canvas");
                var hub = GameObject.Find("Departure Hub").transform;
                var cargoStaging = hub.Find("Layout/Cargo Staging");
                var cargoCollision = cargoStaging.Find("Cargo Staging Collision")?.GetComponent<BoxCollider>();
                Assert.That(cargoStaging.Find("Cargo Pallet").position.x, Is.LessThan(-7f));
                Assert.That(cargoCollision, Is.Not.Null);
                Assert.That(cargoCollision.isTrigger, Is.False);
                Assert.That(cargoCollision.enabled, Is.True);
                Assert.That(cargoCollision.bounds.size.y, Is.GreaterThan(1.5f));
                Assert.That(canvas.transform.Find("Player Stamina Bar"), Is.Null);
                var station = UnityEngine.Object.FindObjectOfType<HubCosmeticStation>();
                Assert.That(station, Is.Not.Null);
                Assert.That(GameObject.Find("Cargo Cosmetic Preview"), Is.Not.Null);
                var workshop = hub.Find("Stations/Appearance Workshop/Appearance Workshop Set");
                Assert.That(workshop, Is.Not.Null);
                Assert.That(workshop.Find("Stylist Counter Body"), Is.Not.Null);
                Assert.That(workshop.Find("Cargo Turntable Base"), Is.Not.Null);
                var stylist = hub.Find("Station Landmarks/Appearance Attendant");
                Assert.That(stylist.position.z, Is.LessThan(-8f));
                Assert.That(Quaternion.Angle(stylist.rotation, Quaternion.identity), Is.LessThan(1f));
                var player = UnityEngine.Object.FindObjectOfType<HubPlayerController>();
                for (var step = 0; step < 12; step++)
                {
                    player.Move(Vector2.left, .125f);
                    yield return new WaitForFixedUpdate();
                }
                Assert.That(station.CanInteract, Is.True);
                var originalMask = Camera.main.cullingMask;
                var actorBodyRenderer = player.transform.Find("VisualRoot/BodyPivot/Body")
                    .GetComponent<Renderer>();
                Assert.That(station.Open(), Is.True);
                Assert.That(player.IsInputLocked, Is.True);
                Assert.That(Camera.main.cullingMask, Is.EqualTo(1 << 30));
                Assert.That(stylist.gameObject.activeSelf, Is.False);
                Assert.That(actorBodyRenderer.enabled, Is.False);
                Assert.That(station.ActiveTab, Is.EqualTo(HubCosmeticStation.CosmeticTab.Player));
                Assert.That(canvas.GetComponentInChildren<RawImage>(true).texture, Is.Not.Null);
                var stage = GameObject.Find("Cosmetic Preview Stage").transform;
                Assert.That(stage.position.x, Is.LessThan(-9f));
                Assert.That(canvas.transform.Find("Cosmetic Overlay/3D Preview Frame")
                    .gameObject.activeSelf, Is.False);
                var playerPreview = stage.Find("Player 3D Preview");
                var beforeRotation = playerPreview.rotation;
                station.RotatePreview(40f);
                Assert.That(Quaternion.Angle(beforeRotation, playerPreview.rotation), Is.GreaterThan(1f));
                Assert.That(canvas.transform.Find("Cosmetic Overlay/Cosmetic Panel/Player Appearance Tab")
                    .GetComponentsInChildren<Slider>(true).Length, Is.Zero);
                station.SelectTab(HubCosmeticStation.CosmeticTab.Cargo);
                Assert.That(stage.Find("Cargo 3D Preview").gameObject.activeSelf, Is.True);
                Assert.That(canvas.transform.Find("Cosmetic Overlay/3D Preview Frame")
                    .gameObject.activeSelf, Is.False);
                Assert.That(station.Equip(CosmeticCategory.CargoPattern, "pattern.chevron"), Is.True);
                station.SelectTab(HubCosmeticStation.CosmeticTab.Hub);
                Assert.That(canvas.transform.Find("Cosmetic Overlay/3D Preview Frame")
                    .gameObject.activeSelf, Is.True);
                Assert.That(canvas.transform.Find("Cosmetic Overlay/3D Preview Frame/3D Preview")
                    .GetComponent<RawImage>().texture.name,
                    Is.EqualTo("Hub Full View Preview"));
                var hubCamera = GameObject.Find("Hub Full View Camera").GetComponent<Camera>();
                Assert.That(hubCamera.enabled, Is.True);
                Assert.That(hubCamera.transform.position, Is.EqualTo(new Vector3(0f, 38f, 0f)));
                Assert.That(Quaternion.Angle(hubCamera.transform.rotation,
                    Quaternion.Euler(90f, 0f, 0f)), Is.LessThan(.01f));
                Assert.That(hubCamera.orthographicSize, Is.EqualTo(18f).Within(.01f));
                Assert.That(station.Equip(CosmeticCategory.HubDecoration, "decor.neon"), Is.True);
                var themes = hub.Find("Base Themes");
                Assert.That(themes.Find("Neon Theme").gameObject.activeInHierarchy, Is.True);
                Assert.That(themes.Find("Corporate Theme").gameObject.activeInHierarchy, Is.False);
                Assert.That(station.transform.parent.Find("Neon Decoration"), Is.Null);
                var colorBlock = new MaterialPropertyBlock();
                hub.Find("Layout/Floor").GetComponent<Renderer>().GetPropertyBlock(colorBlock);
                Assert.That(colorBlock.GetColor("_Color").b, Is.EqualTo(.27f).Within(.01f));
                Assert.That(station.Equip(CosmeticCategory.HubDecoration, "decor.garden"), Is.True);
                Assert.That(themes.Find("Garden Theme").gameObject.activeInHierarchy, Is.True);
                Assert.That(themes.Find("Neon Theme").gameObject.activeInHierarchy, Is.False);
                hub.Find("Layout/North Wall").GetComponent<Renderer>().GetPropertyBlock(colorBlock);
                Assert.That(colorBlock.GetColor("_Color").g, Is.EqualTo(.44f).Within(.01f));
                station.SelectTab(HubCosmeticStation.CosmeticTab.Cargo);
                Assert.That(station.Equip(CosmeticCategory.CargoPattern, "pattern.dot"), Is.True);
                Assert.That(station.Equip(CosmeticCategory.CargoColor, "cargo.orange"), Is.True);
                Assert.That(station.Equip(CosmeticCategory.CharacterColor, "crew.mint"), Is.True);
                var body = player.transform.Find("VisualRoot/BodyPivot/Body")
                    .GetComponent<Renderer>();
                var block = new MaterialPropertyBlock();
                body.GetPropertyBlock(block);
                Assert.That(block.GetColor("_Color").g, Is.EqualTo(.73f).Within(.01f));
                var hull = GameObject.Find("Cargo Cosmetic Preview").transform
                    .Find("VisualRoot/BodyPivot/CargoHull").GetComponent<Renderer>();
                hull.GetPropertyBlock(block);
                Assert.That(block.GetColor("_Color").r, Is.EqualTo(.82f).Within(.01f));
                Assert.That(block.GetTexture("_MainTex"), Is.Not.EqualTo(Texture2D.whiteTexture));
                station.Close();
                Assert.That(player.IsInputLocked, Is.False);
                Assert.That(Camera.main.cullingMask, Is.EqualTo(originalMask));
                Assert.That(stylist.gameObject.activeSelf, Is.True);
                Assert.That(actorBodyRenderer.enabled, Is.True);
            }
            finally
            {
                SceneManager.SetActiveScene(previous);
                LocalPlayerAccount.UseAuthenticatedAccount(previousAccount);
            }
            yield return SceneManager.UnloadSceneAsync(scene);
        }

        [UnityTest]
        public IEnumerator MissionUsesTheSelectedCharacterAndCargoAppearance()
        {
            var previousAccount = LocalPlayerAccount.CurrentAccountId;
            var account = "cosmetic-mission-test-" + Guid.NewGuid().ToString("N");
            LocalPlayerAccount.UseAuthenticatedAccount(account);
            var loadout = CosmeticProfileStore.Load(account);
            CosmeticProfileStore.Equip(account, loadout, CosmeticCategory.CharacterColor, "crew.cocoa");
            CosmeticProfileStore.Equip(account, loadout, CosmeticCategory.CargoColor, "cargo.green");
            CosmeticProfileStore.Equip(account, loadout, CosmeticCategory.CargoPattern, "pattern.stripe");
            var previous = SceneManager.GetActiveScene();
            yield return SceneManager.LoadSceneAsync(GameSceneFlow.MissionPrototypeScene, LoadSceneMode.Additive);
            var scene = SceneManager.GetSceneByName(GameSceneFlow.MissionPrototypeScene);
            SceneManager.SetActiveScene(scene);
            yield return null;
            try
            {
                var player = UnityEngine.Object.FindObjectOfType<AlmostDelivered.Gameplay.MissionPlayerController>();
                var cargo = GameObject.Find("Payload");
                Assert.That(player, Is.Not.Null);
                Assert.That(cargo, Is.Not.Null);
                var block = new MaterialPropertyBlock();
                player.transform.Find("VisualRoot/BodyPivot/Body")
                    .GetComponent<Renderer>().GetPropertyBlock(block);
                Assert.That(block.GetColor("_Color").r, Is.EqualTo(.55f).Within(.01f));
                cargo.transform.Find("VisualRoot/BodyPivot/CargoHull")
                    .GetComponent<Renderer>().GetPropertyBlock(block);
                Assert.That(block.GetColor("_Color").g, Is.EqualTo(.58f).Within(.01f));
                Assert.That(block.GetTexture("_MainTex"), Is.Not.EqualTo(Texture2D.whiteTexture));
            }
            finally
            {
                SceneManager.SetActiveScene(previous);
                LocalPlayerAccount.UseAuthenticatedAccount(previousAccount);
            }
            yield return SceneManager.UnloadSceneAsync(scene);
        }
    }
}
