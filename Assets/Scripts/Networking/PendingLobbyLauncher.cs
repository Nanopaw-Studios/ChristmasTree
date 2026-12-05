using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChristmasTree.Networking
{
    public enum PendingLobbyAction
    {
        None,
        HostSteam,
        HostLocal,
        JoinSteam,
        JoinLocal
    }

    public static class PendingLobbyLauncher
    {
        private static PendingLobbyAction _pendingAction;
        private static string _pendingScene;
        private static string _pendingArg;
        private static bool _subscribed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _pendingAction = PendingLobbyAction.None;
            _pendingScene = null;
            _pendingArg = null;
            if (_subscribed)
            {
                SceneManager.sceneLoaded -= OnSceneLoaded;
                _subscribed = false;
            }
        }

        public static void Launch(string targetSceneName, PendingLobbyAction action, string addressOrCode = null)
        {
            if (action == PendingLobbyAction.None)
                return;

            string activeScene = SceneManager.GetActiveScene().name;
            if (string.IsNullOrEmpty(targetSceneName) || string.Equals(activeScene, targetSceneName, StringComparison.OrdinalIgnoreCase))
            {
                SteamLobbyManager manager = FindLobbyManager();
                if (manager != null)
                    ExecuteAction(manager, action, addressOrCode);
                return;
            }

            _pendingAction = action;
            _pendingScene = targetSceneName;
            _pendingArg = addressOrCode;

            if (!_subscribed)
            {
                SceneManager.sceneLoaded += OnSceneLoaded;
                _subscribed = true;
            }

            SceneManager.LoadScene(targetSceneName);
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (_pendingAction == PendingLobbyAction.None ||
                !string.Equals(scene.name, _pendingScene, StringComparison.OrdinalIgnoreCase))
                return;

            PendingLobbyAction action = _pendingAction;
            string arg = _pendingArg;
            _pendingAction = PendingLobbyAction.None;
            _pendingScene = null;
            _pendingArg = null;

            SteamLobbyManager manager = FindLobbyManager();
            if (manager != null)
                manager.StartCoroutine(ExecuteAfterFrame(manager, action, arg));
        }

        private static IEnumerator ExecuteAfterFrame(SteamLobbyManager manager, PendingLobbyAction action, string arg)
        {
            yield return null;
            if (manager != null)
                ExecuteAction(manager, action, arg);
        }

        private static SteamLobbyManager FindLobbyManager()
        {
            if (SteamLobbyManager.Instance != null)
                return SteamLobbyManager.Instance;
            return UnityEngine.Object.FindAnyObjectByType<SteamLobbyManager>();
        }

        private static void ExecuteAction(SteamLobbyManager manager, PendingLobbyAction action, string arg)
        {
            switch (action)
            {
                case PendingLobbyAction.HostSteam:
                    manager.HostSteamLobby();
                    break;
                case PendingLobbyAction.HostLocal:
                    manager.HostLocal();
                    break;
                case PendingLobbyAction.JoinSteam:
                    manager.JoinSteamByCode(arg);
                    break;
                case PendingLobbyAction.JoinLocal:
                    manager.JoinLocal(arg);
                    break;
            }
        }
    }
}
