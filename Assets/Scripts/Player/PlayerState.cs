using System;
using System.Collections.Generic;
using Interfaces;
using Unity.Cinemachine;
using Unity.Netcode;
using UnityEngine;

namespace Player
{
    public class PlayerState : NetworkBehaviour, IInputLockable, IHuntable
    {
        public event Action<Vector2> OnPlayerMovement;
        public event Action<Vector2> OnPlayerMovementInput;
        public event Action<bool> OnRunEvent;
        public event Action<bool> OnCrouchEvent;
        public event Action OnInteract;
        // Id of the item in the hand, -1 when it is empty.
        public event Action<int> OnHoldItem;
        public event Action<bool> OnPlayerDead;
        public event Action<bool> OnPlayerLocked;
        public event Action OnPlayerWon;
        public event Action OnVictoryTriggered;
        public event Action OnGameOverTriggered;
        
        [SerializeField] private PlayerMovement playerMovement;
        [SerializeField] private PlayerRun playerRun;
        [SerializeField] private PlayerCrouch playerCrouch;
        [SerializeField] private PlayerInventory playerInventory;
        [SerializeField] private PlayerInteractor playerInteractor;
        [SerializeField] private PlayerDead playerDead;
        [SerializeField] private PlayerCamera playerCamera;
        [SerializeField] private PlayerCameraOffset playerCameraOffset;
        [SerializeField] private PlayerInfos playerInfos;

        
        public bool IsDead => playerDead.IsDead;
        public bool IsCrouching { get; private set; }
        public bool IsInputLocked => _isInputLocked;

        // The one place that says what may stop a sprint; add new blockers here, not in PlayerRun.
        public bool CanRun => !IsCrouching;
        public CinemachineCamera PlayerCinemachineCamera => playerCamera.playerCinemachineCamera;
        public bool HasEscapedServerSide { get; set; }
        public bool HasWon { get; private set; }
        
        public PlayerInfos PlayerInfos => playerInfos;

        // Same test PlayerSpectator already uses to decide who is still worth watching.
        public bool IsHuntable => !IsDead && !HasWon;

        /// <summary>
        /// Dead or already out of the building: no longer part of what happens inside it. Their voice
        /// reaches neither the monster nor the players still playing.
        /// </summary>
        public bool IsOutOfPlay => IsDead || HasWon || HasEscapedServerSide;
        public Vector3 HuntablePosition => transform.position;
        
        private readonly HashSet<InputLockReason> _inputLockReasons = new();
        private bool _isInputLocked;
        private Vector2 _movementInput;
        
        
        public override void OnNetworkSpawn()
        {
            Physics.SyncTransforms();
            playerDead.OnDeathEvent += PlayerDead_OnDeathEvent;

            if (IsOwner)
            {
                playerMovement.OnPlayerMovement += PlayerMovement_OnPlayerMovement;
                playerMovement.OnPlayerMovementInput += PlayerMovement_OnPlayerMovementInput;

                playerRun.OnRunEvent += PlayerRun_OnRunEvent;
                playerCrouch.OnCrouchEvent += PlayerCrouch_OnCrouchEvent;
                
                playerInteractor.OnInteractRequested += PlayerInteractor_OnInteractRequested;
                playerInventory.OnHeldItemChanged += PlayerInventory_OnHeldItemChanged;
                
               
                playerDead.OnRagdollSpawned += PlayerDead_OnRagdollSpawned;
            }
        }
        
        
        private void PlayerMovement_OnPlayerMovement(Vector2 playerVelocity)
        {
            OnPlayerMovement?.Invoke(playerVelocity);
        }
        
        private void PlayerMovement_OnPlayerMovementInput(Vector2 playerInput)
        {
            OnPlayerMovementInput?.Invoke(playerInput);
        }

        private void PlayerRun_OnRunEvent(bool isRunning)
        {
            OnRunEvent?.Invoke(isRunning);
        }
        
        private void PlayerCrouch_OnCrouchEvent(bool isCrouching)
        {
            IsCrouching = isCrouching;
            OnCrouchEvent?.Invoke(isCrouching);
        }
        
        private void PlayerInteractor_OnInteractRequested()
        {
            OnInteract?.Invoke();
        }
        
        private void PlayerInventory_OnHeldItemChanged(int itemId)
        {
            OnHoldItem?.Invoke(itemId);
        }
        
        private void PlayerDead_OnDeathEvent(bool isDead)
        {
            OnPlayerDead?.Invoke(isDead);

            if (isDead && IsOwner) 
            {
                NotifyDeathServerRpc();
            }
        }
        
        private void PlayerDead_OnRagdollSpawned(Transform ragdollBone)
        {
            playerCameraOffset.SetDeathCameraBone(ragdollBone);
        }


        public void SetInputLocked(InputLockReason reason, bool locked)
        {
            if (!IsOwner) return;

            if (locked)
            {
                _inputLockReasons.Add(reason);
            }
            else
            {
                _inputLockReasons.Remove(reason);
            }

            _isInputLocked = _inputLockReasons.Count > 0;
            OnPlayerLocked?.Invoke(_isInputLocked);
        }
        
        /// <summary>Owner-side: whether this particular reason is holding the input.</summary>
        public bool HasInputLock(InputLockReason reason) => _inputLockReasons.Contains(reason);

        public void SetSpectatorMode(bool isSpectating) => playerCamera.SetSpectatorMode(isSpectating);
        
        
        [Rpc(SendTo.ClientsAndHost)]
        public void HidePlayerRpc()
        {
            foreach (var playerRenderer in GetComponentsInChildren<Renderer>())
            {
                playerRenderer.enabled = false;
            }

            foreach (var playerColliders in GetComponentsInChildren<Collider>())
            {
                playerColliders.enabled = false;
            }

            // With its colliders off the body had no floor left and gravity took it (and the camera
            // parked on it) out of the world before the Win scene loaded. It stays where it escaped.
            // Frozen rather than kinematic: movement still writes its velocity, which a kinematic
            // body warns about every physics step.
            if (TryGetComponent(out Rigidbody body))
            {
                body.useGravity = false;
                body.constraints = RigidbodyConstraints.FreezeAll;

                if (!body.isKinematic)
                {
                    body.linearVelocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                }
            }
        }
        
        [Rpc(SendTo.ClientsAndHost)]
        public void WinRpc()
        {
            HasWon = true;

            if (IsOwner)
            {
                SetSpectatorMode(true);
            }

            OnPlayerWon?.Invoke();
        }
        
        public void TriggerVictoryLocally()
        {
            SetSpectatorMode(false);
            SetInputLocked(InputLockReason.EndGame, true);
            OnVictoryTriggered?.Invoke();
        }
        
        [Rpc(SendTo.Server)]
        private void NotifyDeathServerRpc()
        {
            // In a match the director decides (an escape elsewhere makes this a victory, not a game over).
            if (MatchEndDirector.TryEvaluateServer()) return;

            if (AllPlayersDead())
            {
                BroadcastGameOverRpc();
            }
        }
        
        private bool AllPlayersDead()
        {
            foreach (ulong clientId in NetworkManager.Singleton.ConnectedClientsIds)
            {
                NetworkObject playerObj = NetworkManager.Singleton.SpawnManager.GetPlayerNetworkObject(clientId);
                if (playerObj == null) continue;
                if (!playerObj.TryGetComponent(out PlayerState ps)) continue;
                if (ps.IsDead || ps.HasEscapedServerSide) continue;
                return false;
            }
            return true;
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void BroadcastGameOverRpc()
        {
            NetworkObject localPlayerObj = NetworkManager.Singleton.LocalClient?.PlayerObject;
            if (localPlayerObj != null && localPlayerObj.TryGetComponent(out PlayerState ps))
            {
                ps.TriggerGameOverLocally();
            }
        }

        public void TriggerGameOverLocally()
        {
            SetInputLocked(InputLockReason.EndGame, true);
            OnGameOverTriggered?.Invoke();
        }
        
        public void SetOcclusionVisible(bool visible) => playerCamera.SetOcclusionRenderersVisible(visible);
        
        public override void OnNetworkDespawn()
        {
            playerDead.OnDeathEvent -= PlayerDead_OnDeathEvent;

            if (IsOwner)
            {
                playerMovement.OnPlayerMovement -= PlayerMovement_OnPlayerMovement;
                playerMovement.OnPlayerMovementInput -= PlayerMovement_OnPlayerMovementInput;
                playerRun.OnRunEvent -= PlayerRun_OnRunEvent;
                playerCrouch.OnCrouchEvent -= PlayerCrouch_OnCrouchEvent;
        
                playerInteractor.OnInteractRequested -= PlayerInteractor_OnInteractRequested;
                playerInventory.OnHeldItemChanged -= PlayerInventory_OnHeldItemChanged;
        
                playerDead.OnRagdollSpawned -= PlayerDead_OnRagdollSpawned;
            }

        }
        
    }
}