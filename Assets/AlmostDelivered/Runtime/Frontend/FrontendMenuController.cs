using UnityEngine;
using AlmostDelivered.Networking;

namespace AlmostDelivered.Frontend
{
    public sealed class FrontendMenuController : MonoBehaviour
    {
        private void Awake()
        {
            // The old IMGUI connection panel is kept for prototype work, but the
            // title screen now owns all player-facing navigation.
            var debugLobby = GetComponent<NetworkLobbyMenu>();
            if (debugLobby != null) debugLobby.enabled = false;
            if (GetComponent<FrontendHomeScreen>() == null)
                gameObject.AddComponent<FrontendHomeScreen>();
        }

        public void StartGame()
        {
            StartHostedGame();
        }

        public void StartHostedGame()
        {
            var session = NetworkSession.Ensure();
            if (!session.StartHost())
                GetComponent<FrontendHomeScreen>()?.ShowNotice(session.Status);
        }

        public void StartSoloGame()
        {
            GameSceneFlow.LoadDepartureHub();
        }

        public void OpenAccount()
        {
            GetComponent<FrontendAccountPanel>()?.OpenLogin();
        }

        public void QuitGame()
        {
            GameSceneFlow.QuitGame();
        }
    }
}
