using System.Collections;
using AlmostDelivered.Frontend;
using AlmostDelivered.Networking;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace AlmostDelivered.Tests.PlayMode
{
    public sealed class NetworkSessionTests
    {
        [UnityTest]
        public IEnumerator HostLoadsSharedHubAndOwnsAnAvatar()
        {
            SceneManager.LoadScene(GameSceneFlow.FrontendScene);
            yield return null;

            var session = NetworkSession.Ensure();
            Assert.That(session.StartHost(27889), Is.True, session.Status);

            var deadline = Time.realtimeSinceStartup + 10f;
            while (Time.realtimeSinceStartup < deadline &&
                   SceneManager.GetActiveScene().name != GameSceneFlow.DepartureHubScene)
                yield return null;

            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(GameSceneFlow.DepartureHubScene));
            Assert.That(session.PlayerCount, Is.EqualTo(1));
            var avatar = Object.FindObjectOfType<NetworkPlayerAvatar>();
            Assert.That(avatar, Is.Not.Null);
            Assert.That(avatar.IsOwner, Is.True);
            Assert.That(PartyInviteCode.TryResolve(session.RoomCode, out _, out var roomPort), Is.True);
            Assert.That(roomPort, Is.EqualTo(27889));

            var pause = Object.FindObjectOfType<HubPauseMenu>();
            Assert.That(pause, Is.Not.Null);
            Assert.That(pause.Open(), Is.True);
            pause.ShowParty();
            Assert.That(GameObject.Find("Copy Room Code").GetComponent<Button>().interactable, Is.True);
            pause.ShowJoin();
            GameObject.Find("Room Code Input").GetComponent<InputField>().text = "잘못된 코드";
            pause.JoinRoom();
            Assert.That(session.Status, Is.EqualTo("방 코드를 확인해 주세요"));
            Assert.That(session.IsHost, Is.True);
            pause.Close();

            var flow = Object.FindObjectOfType<HubDepartureFlow>();
            Assert.That(flow, Is.Not.Null);
            flow.SelectCargoRecovery();
            deadline = Time.realtimeSinceStartup + 3f;
            while (session.SelectedMissionId == 0 && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(session.SelectedMissionId, Is.EqualTo(HubDepartureFlow.CargoRecoveryMission));
            var player = Object.FindObjectOfType<HubPlayerController>();
            var movement = player.GetComponent<CharacterController>();
            movement.enabled = false;
            var buttonPosition = flow.ReadyButton.transform.position;
            player.transform.position = new Vector3(buttonPosition.x, 1f, buttonPosition.z + .16f);
            movement.enabled = true;
            Physics.SyncTransforms();
            yield return new WaitForSeconds(.2f);
            Assert.That(flow.IsAtReadyButton, Is.True);
            flow.ToggleLocalReady();
            deadline = Time.realtimeSinceStartup + 3f;
            while (session.ReadyCount == 0 && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(session.ReadyCount, Is.EqualTo(1),
                "The hosted session must accept readiness at the visible button.");
            Assert.That(flow.IsOpen, Is.True);

            session.LoadSharedScene(GameSceneFlow.MissionPrototypeScene);
            deadline = Time.realtimeSinceStartup + 10f;
            while (Time.realtimeSinceStartup < deadline &&
                   SceneManager.GetActiveScene().name != GameSceneFlow.MissionPrototypeScene)
                yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(GameSceneFlow.MissionPrototypeScene));
            Assert.That(Object.FindObjectOfType<NetworkPlayerAvatar>(), Is.Not.Null);

            session.Disconnect();
            Object.Destroy(session.gameObject);
            yield return null;
            var loadedScene = SceneManager.GetActiveScene();
            var emptyScene = SceneManager.CreateScene("Network Test Cleanup");
            SceneManager.SetActiveScene(emptyScene);
            yield return SceneManager.UnloadSceneAsync(loadedScene);
        }
    }
}
