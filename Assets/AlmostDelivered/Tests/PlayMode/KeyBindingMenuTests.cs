using System.Collections;
using AlmostDelivered.Frontend;
using AlmostDelivered.Gameplay;
using AlmostDelivered.Networking;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace AlmostDelivered.Tests.PlayMode
{
    public sealed class KeyBindingMenuTests
    {
        [Test]
        public void HealDefaultsToQAndRemapPersistsWithoutTakingReservedKeys()
        {
            const string preference = "AlmostDelivered.Key.Heal";
            var existed = PlayerPrefs.HasKey(preference);
            var previous = PlayerPrefs.GetInt(preference);
            try
            {
                PlayerPrefs.DeleteKey(preference);
                Assert.That(PlayerInputBindings.GetKey(PlayerAction.Heal), Is.EqualTo(KeyCode.Q));
                Assert.That(PlayerInputBindings.TrySetKey(PlayerAction.Heal, KeyCode.E), Is.False);
                Assert.That(PlayerInputBindings.GetKey(PlayerAction.Heal), Is.EqualTo(KeyCode.Q));
                Assert.That(PlayerInputBindings.TrySetKey(PlayerAction.Heal, KeyCode.F10), Is.True);
                Assert.That(PlayerInputBindings.GetKey(PlayerAction.Heal), Is.EqualTo(KeyCode.F10));
            }
            finally
            {
                if (existed) PlayerPrefs.SetInt(preference, previous);
                else PlayerPrefs.DeleteKey(preference);
                PlayerPrefs.Save();
            }
        }

        [Test]
        public void SavedDisplayModeSupportsThreeChoicesAndLegacyFullscreen()
        {
            const string preference = "AlmostDelivered.DisplayMode.v1";
            const string oldPreference = "AlmostDelivered.Fullscreen.v1";
            const string widthPreference = "AlmostDelivered.ResolutionWidth.v1";
            const string heightPreference = "AlmostDelivered.ResolutionHeight.v1";
            var hadPreference = PlayerPrefs.HasKey(preference);
            var previous = PlayerPrefs.GetInt(preference);
            var hadOldPreference = PlayerPrefs.HasKey(oldPreference);
            var previousOld = PlayerPrefs.GetInt(oldPreference);
            var hadWidth = PlayerPrefs.HasKey(widthPreference);
            var previousWidth = PlayerPrefs.GetInt(widthPreference);
            var hadHeight = PlayerPrefs.HasKey(heightPreference);
            var previousHeight = PlayerPrefs.GetInt(heightPreference);
            var screenWidth = Screen.width;
            var screenHeight = Screen.height;
            try
            {
                PlayerPrefs.DeleteKey(preference);
                PlayerPrefs.SetInt(oldPreference, 1);
                Assert.That(DisplayModeSettings.Selected, Is.EqualTo(GameDisplayMode.Fullscreen));
                PlayerPrefs.SetInt(oldPreference, 0);
                Assert.That(DisplayModeSettings.Selected, Is.EqualTo(GameDisplayMode.Windowed));
                PlayerPrefs.SetInt(preference, (int)GameDisplayMode.Borderless);
                Assert.That(DisplayModeSettings.Selected, Is.EqualTo(GameDisplayMode.Borderless));
                Assert.That(DisplayModeSettings.ToUnityMode(GameDisplayMode.Borderless),
                    Is.EqualTo(FullScreenMode.FullScreenWindow));
                DisplayModeSettings.SaveSelection(GameDisplayMode.Windowed, new Vector2Int(1280, 720));
                Assert.That(DisplayModeSettings.SelectedResolution, Is.EqualTo(new Vector2Int(1280, 720)));
                Assert.That(DisplayModeSettings.Selected, Is.EqualTo(GameDisplayMode.Windowed));
                Assert.That(Screen.width, Is.EqualTo(screenWidth));
                Assert.That(Screen.height, Is.EqualTo(screenHeight));
            }
            finally
            {
                if (hadPreference) PlayerPrefs.SetInt(preference, previous);
                else PlayerPrefs.DeleteKey(preference);
                if (hadOldPreference) PlayerPrefs.SetInt(oldPreference, previousOld);
                else PlayerPrefs.DeleteKey(oldPreference);
                if (hadWidth) PlayerPrefs.SetInt(widthPreference, previousWidth);
                else PlayerPrefs.DeleteKey(widthPreference);
                if (hadHeight) PlayerPrefs.SetInt(heightPreference, previousHeight);
                else PlayerPrefs.DeleteKey(heightPreference);
                PlayerPrefs.Save();
            }
        }

        [UnityTest]
        public IEnumerator MissionEscMenuShowsResumeSettingsAndForfeit()
        {
            var previousEventSystem = EventSystem.current;
            var previousTimeScale = Time.timeScale;
            var hud = new GameObject("Mission HUD", typeof(RectTransform), typeof(Canvas),
                typeof(MissionHud));
            try
            {
                var menu = MissionPauseMenu.EnsureForScene();
                Assert.That(menu, Is.Not.Null);
                menu.Open();
                Assert.That(menu.IsOpen, Is.True);
                if (!NetworkSession.IsConnected || NetworkSession.Instance.PartySize <= 1)
                    Assert.That(Time.timeScale, Is.Zero, "Solo mission menu should pause combat.");
                Assert.That(GameObject.Find("Resume Mission").GetComponentInChildren<Text>().text,
                    Is.EqualTo("게임 재개"));
                Assert.That(GameObject.Find("Mission Settings").GetComponentInChildren<Text>().text,
                    Is.EqualTo("설정"));
                Assert.That(GameObject.Find("Forfeit Mission").GetComponentInChildren<Text>().text,
                    Is.EqualTo("미션 포기"));
                Assert.That(GameObject.Find("Quit Game"), Is.Null,
                    "The mission menu must not offer a game exit in co-op.");
                Assert.That(GameObject.Find("응급 주사 Key"), Is.Null,
                    "Key bindings belong to the settings page, not the initial ESC menu.");
                GameObject.Find("Mission Settings").GetComponent<Button>().onClick.Invoke();
                Assert.That(GameObject.Find("Mission Settings Panel").GetComponent<RectTransform>().sizeDelta.x,
                    Is.GreaterThanOrEqualTo(760f));
                Assert.That(GameObject.Find("Audio Category").GetComponent<Button>(), Is.Not.Null);
                Assert.That(GameObject.Find("Display Category").GetComponent<Button>(), Is.Not.Null);
                Assert.That(GameObject.Find("Controls Category").GetComponent<Button>(), Is.Not.Null);
                GameObject.Find("Audio Category").GetComponent<Button>().onClick.Invoke();
                Assert.That(GameObject.Find("Volume Down").GetComponent<Button>(), Is.Not.Null);
                GameObject.Find("Audio Back").GetComponent<Button>().onClick.Invoke();
                GameObject.Find("Display Category").GetComponent<Button>().onClick.Invoke();
                yield return null;
                Assert.That(GameObject.Find("Current Display Setting").GetComponent<Text>(), Is.Not.Null);
                var modeDropdown = GameObject.Find("Mode Dropdown").GetComponent<Dropdown>();
                Assert.That(modeDropdown.options.Count, Is.EqualTo(3));
                Assert.That(GameObject.Find("Resolution Dropdown").GetComponent<Dropdown>().options.Count,
                    Is.GreaterThanOrEqualTo(1));
                Assert.That(GameObject.Find("Apply Display").GetComponent<Button>(), Is.Not.Null);
                modeDropdown.Show();
                Assert.That(GameObject.Find("Dropdown List"), Is.Not.Null,
                    "Clicking the selector should expand an option list.");
                modeDropdown.Hide();
                GameObject.Find("Display Back").GetComponent<Button>().onClick.Invoke();
                GameObject.Find("Controls Category").GetComponent<Button>().onClick.Invoke();
                Assert.That(GameObject.Find("응급 주사 Key").GetComponent<Button>(), Is.Not.Null);
                Assert.That(GameObject.Find("Forfeit Mission"), Is.Null,
                    "The forfeit action belongs to the hidden main panel while settings are open.");
                GameObject.Find("Controls Back").GetComponent<Button>().onClick.Invoke();
                GameObject.Find("Settings Back").GetComponent<Button>().onClick.Invoke();
                Assert.That(GameObject.Find("Forfeit Mission").GetComponent<Button>(), Is.Not.Null);
                menu.Close();
                Assert.That(menu.IsOpen, Is.False);
                Assert.That(Time.timeScale, Is.EqualTo(previousTimeScale));
            }
            finally
            {
                Time.timeScale = previousTimeScale;
                Object.DestroyImmediate(hud);
                if (previousEventSystem == null && EventSystem.current != null)
                    Object.DestroyImmediate(EventSystem.current.gameObject);
            }
        }
    }
}
