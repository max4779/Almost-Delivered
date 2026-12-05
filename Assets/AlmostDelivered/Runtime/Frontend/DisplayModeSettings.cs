using System.Collections.Generic;
using UnityEngine;

namespace AlmostDelivered.Frontend
{
    public enum GameDisplayMode { Borderless, Windowed, Fullscreen }

    /// <summary>Saved display selection shared by the title, hub and mission menus.</summary>
    public static class DisplayModeSettings
    {
        private const string Preference = "AlmostDelivered.DisplayMode.v1";
        private const string OldFullscreenPreference = "AlmostDelivered.Fullscreen.v1";
        private const string WidthPreference = "AlmostDelivered.ResolutionWidth.v1";
        private const string HeightPreference = "AlmostDelivered.ResolutionHeight.v1";
        private const string AppliedPreference = "AlmostDelivered.DisplayApplied.v1";

        public static GameDisplayMode Selected
        {
            get
            {
                if (PlayerPrefs.HasKey(Preference))
                {
                    var saved = PlayerPrefs.GetInt(Preference);
                    if (saved >= 0 && saved <= (int)GameDisplayMode.Fullscreen)
                        return (GameDisplayMode)saved;
                }
                if (PlayerPrefs.HasKey(OldFullscreenPreference))
                    return PlayerPrefs.GetInt(OldFullscreenPreference) == 1
                        ? GameDisplayMode.Fullscreen : GameDisplayMode.Windowed;
                return FromUnityMode(Screen.fullScreenMode);
            }
        }

        public static string DisplayName(GameDisplayMode mode)
        {
            switch (mode)
            {
                case GameDisplayMode.Borderless: return "경계 없는 창 모드";
                case GameDisplayMode.Windowed: return "창 모드";
                default: return "전체 화면";
            }
        }

        public static Vector2Int SelectedResolution
        {
            get
            {
                var defaultWidth = Screen.currentResolution.width > 0
                    ? Screen.currentResolution.width : Screen.width;
                var defaultHeight = Screen.currentResolution.height > 0
                    ? Screen.currentResolution.height : Screen.height;
                var width = PlayerPrefs.GetInt(WidthPreference, defaultWidth);
                var height = PlayerPrefs.GetInt(HeightPreference, defaultHeight);
                return width >= 640 && height >= 360 ? new Vector2Int(width, height) :
                    new Vector2Int(1920, 1080);
            }
        }

        public static List<Vector2Int> AvailableResolutions()
        {
            var result = new List<Vector2Int>();
            foreach (var resolution in Screen.resolutions)
            {
                var size = new Vector2Int(resolution.width, resolution.height);
                if (size.x < 640 || size.y < 360 || result.Contains(size)) continue;
                result.Add(size);
            }
            var selected = SelectedResolution;
            if (!result.Contains(selected)) result.Add(selected);
            result.Sort((a, b) => b.x != a.x ? b.x.CompareTo(a.x) : b.y.CompareTo(a.y));
            return result;
        }

        public static FullScreenMode ToUnityMode(GameDisplayMode mode)
        {
            switch (mode)
            {
                case GameDisplayMode.Borderless: return FullScreenMode.FullScreenWindow;
                case GameDisplayMode.Windowed: return FullScreenMode.Windowed;
                default: return FullScreenMode.ExclusiveFullScreen;
            }
        }

        public static GameDisplayMode FromUnityMode(FullScreenMode mode)
        {
            if (mode == FullScreenMode.ExclusiveFullScreen) return GameDisplayMode.Fullscreen;
            if (mode == FullScreenMode.FullScreenWindow || mode == FullScreenMode.MaximizedWindow)
                return GameDisplayMode.Borderless;
            return GameDisplayMode.Windowed;
        }

        public static void ApplySaved()
        {
            if (!PlayerPrefs.HasKey(Preference) && !PlayerPrefs.HasKey(OldFullscreenPreference) &&
                !PlayerPrefs.HasKey(WidthPreference)) return;
#if !UNITY_EDITOR
            if (PlayerPrefs.GetInt(AppliedPreference, 0) != 1) return;
            var resolution = SelectedResolution;
            Screen.SetResolution(resolution.x, resolution.y, ToUnityMode(Selected));
#endif
        }

        public static void Select(GameDisplayMode mode)
        {
            SaveSelection(mode, SelectedResolution);
        }

        public static void SaveSelection(GameDisplayMode mode, Vector2Int resolution)
        {
            if (mode < GameDisplayMode.Borderless || mode > GameDisplayMode.Fullscreen ||
                resolution.x < 640 || resolution.y < 360) return;
            PlayerPrefs.SetInt(Preference, (int)mode);
            PlayerPrefs.SetInt(WidthPreference, resolution.x);
            PlayerPrefs.SetInt(HeightPreference, resolution.y);
#if !UNITY_EDITOR
            PlayerPrefs.SetInt(AppliedPreference, 1);
#endif
            PlayerPrefs.Save();
#if !UNITY_EDITOR
            Screen.SetResolution(resolution.x, resolution.y, ToUnityMode(mode));
#endif
        }
    }
}
