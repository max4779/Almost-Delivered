using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AlmostDelivered.Editor.Frontend
{
    [InitializeOnLoad]
    internal static class PrototypePlayModeStart
    {
        private const string TestModeKey = "AlmostDelivered.PlayModeTests";

        static PrototypePlayModeStart()
        {
            if (Application.isBatchMode)
                EditorSceneManager.playModeStartScene = null;
            EditorApplication.delayCall += SetFrontendAsPlayStart;
        }

        private static void SetFrontendAsPlayStart()
        {
            if (Application.isBatchMode || SessionState.GetBool(TestModeKey, false))
            {
                EditorSceneManager.playModeStartScene = null;
                return;
            }
            var frontend = AssetDatabase.LoadAssetAtPath<SceneAsset>(FrontendSceneBuilder.FrontendScenePath);
            if (frontend != null)
                EditorSceneManager.playModeStartScene = frontend;
        }

        [MenuItem("Almost Delivered/Tests/Use test runner start scene")]
        private static void EnableTestRunnerStart()
        {
            SessionState.SetBool(TestModeKey, true);
            SetFrontendAsPlayStart();
        }

        [MenuItem("Almost Delivered/Tests/Restore title play start")]
        private static void RestoreFrontendStart()
        {
            SessionState.SetBool(TestModeKey, false);
            SetFrontendAsPlayStart();
        }
    }
}
