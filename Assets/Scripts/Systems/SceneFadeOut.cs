using System.Threading.Tasks;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Systems
{
    /// <summary>
    /// The fade out (clear to black) of the scene's FadeScreen (SceneTransition) before leaving it.
    /// Only MainMenu, Lobby and Game have a FadeScreen; anywhere else this does nothing and waits for
    /// nothing.
    /// </summary>
    public static class SceneFadeOut
    {
        // A client does not choose when the host moves it to another scene: the load starts the
        // moment the host asks. Its fade has to be over before the new scene shows up, or the
        // screen jumps from half dark to black.
        private const float FollowHostMaxDuration = 1f;

        private static NetworkManager _hooked;

        /// <summary>Starts the fade out and finishes when the screen is black.</summary>
        public static Task FadeOutAsync()
        {
            SceneTransition transition = Find();
            if (transition == null) return Task.CompletedTask;

            if (!transition.IsFadingOut) transition.PlayFadeOut();

            return Task.Delay(Mathf.RoundToInt(transition.FadeDuration * 1000f));
        }

        private static SceneTransition Find()
        {
            // Switched off once its fade in is over, so the inactive ones count too.
            SceneTransition[] all = Object.FindObjectsByType<SceneTransition>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Scene active = SceneManager.GetActiveScene();

            foreach (SceneTransition transition in all)
            {
                if (transition.gameObject.scene == active) return transition;
            }

            return null;
        }

        // ---- Clients: the host loads the next scene for them ----

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _hooked = null;
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            HookNetworkManager();
        }

        // The NetworkManager is born in the Bootstrap scene, after the first scene load.
        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => HookNetworkManager();

        private static void HookNetworkManager()
        {
            NetworkManager networkManager = NetworkManager.Singleton;
            if (networkManager == null || networkManager == _hooked) return;

            if (_hooked != null) _hooked.OnClientStarted -= OnClientStarted;

            _hooked = networkManager;
            networkManager.OnClientStarted += OnClientStarted;
        }

        private static void OnClientStarted()
        {
            NetworkManager networkManager = NetworkManager.Singleton;

            // The host waits for its own fade before it loads (HostGameManager, PlayersReady).
            if (networkManager == null || networkManager.IsServer || networkManager.SceneManager == null) return;

            // A new NetworkSceneManager comes with every start.
            networkManager.SceneManager.OnSceneEvent -= OnSceneEvent;
            networkManager.SceneManager.OnSceneEvent += OnSceneEvent;
        }

        private static void OnSceneEvent(SceneEvent sceneEvent)
        {
            // Synchronize: joining a host that is already in its scene. Load: the host changed scene.
            if (sceneEvent.SceneEventType != SceneEventType.Load &&
                sceneEvent.SceneEventType != SceneEventType.Synchronize) return;

            SceneTransition transition = Find();

            // Already going black (Lobby -> Game starts it on every client before the load).
            if (transition == null || transition.IsFadingOut) return;

            transition.PlayFadeOut(Mathf.Min(transition.FadeDuration, FollowHostMaxDuration));
        }
    }
}
