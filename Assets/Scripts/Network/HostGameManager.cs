using System;
using System.Threading.Tasks;
using Components;
using Systems;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

namespace Network
{
    public class HostGameManager : IDisposable
    {
        public NetworkServer NetworkServer { get; private set; }
        
        private const int MAX_CONNECTIONS = 4;
        
        private Allocation _allocation;
        private string _joinCode;
        
        public async Task<string> StartHostAsync()
        {
            if (NetworkServer != null)
            {
                NetworkServer.Dispose();
                NetworkServer = null;
            }

            // A leftover session (LAN or a previous online attempt) makes StartHost() fail.
            await NetworkSession.EnsureStoppedAsync();

            MultiplayerModeManager.SetOnline();

            try
            {
                _allocation = await RelayService.Instance.CreateAllocationAsync(MAX_CONNECTIONS);
            }
            catch (Exception e)
            {
                Debug.LogError(e);
                ConnectionFeedback.Report("Não foi possível criar a sala no Relay. Verifique a conexão com a internet.");
                return null;
            }

            try
            {
                _joinCode = await RelayService.Instance.GetJoinCodeAsync(_allocation.AllocationId);
            }
            catch (Exception e)
            {
                Debug.LogError(e);
                ConnectionFeedback.Report("Não foi possível obter o código da sala.");
                return null;
            }

            if (NetworkManager.Singleton.TryGetComponent(out UnityTransport transport))
            {
                transport.SetRelayServerData(AllocationUtils.ToRelayServerData(_allocation, "dtls"));
            }
            
            NetworkServer = new NetworkServer(NetworkManager.Singleton);

            ConnectionPayload.ApplyTo(NetworkManager.Singleton);

            if (!NetworkManager.Singleton.StartHost())
            {
                Debug.LogError("HostGameManager: StartHost failed.");
                return null;
            }

            // The menu goes black first, like every scene with a FadeScreen; the Lobby fades back in.
            await SceneFadeOut.FadeOutAsync();
            Loader.LoadNetwork(Loader.Scene.Lobby);

            return _joinCode;
        }

        public async Task<bool> StartLanHostAsync()
        {
            // Dispose before EnsureStoppedAsync: NetworkServer.Dispose() shuts the NetworkManager
            // down when it is still listening, and that shutdown has to happen inside the wait
            // below so its disconnect callback is seen as part of this restart.
            if (NetworkServer != null)
            {
                NetworkServer.Dispose();
                NetworkServer = null;
            }

            // A leftover session (LAN or a previous online attempt) makes StartHost() fail.
            await NetworkSession.EnsureStoppedAsync();

            NetworkServer = new NetworkServer(NetworkManager.Singleton);

            ConnectionPayload.ApplyTo(NetworkManager.Singleton);

            if (!NetworkManager.Singleton.StartHost())
            {
                Debug.LogError($"HostGameManager: StartLanHost failed. {NetworkSession.DescribeState()}");
                return false;
            }

            // The menu goes black first, like every scene with a FadeScreen; the Lobby fades back in.
            await SceneFadeOut.FadeOutAsync();
            Loader.LoadNetwork(Loader.Scene.Lobby);
            return true;
        }

        public void Dispose()
        {
            NetworkServer?.Dispose();
            NetworkServer = null;

            _joinCode = null;
        }
        
    }
}

