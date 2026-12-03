using Components;
using Enums;
using Unity.Netcode;
using UnityEngine;

namespace Player
{
    /// <summary>
    /// Makes a dead player's body something the stream can film, so the chat reacts with the
    /// <see cref="RecordableTarget.PlayerDead"/> lines.
    /// </summary>
    /// <remarks>
    /// <para>On death the living body is hidden, its colliders switched off and every child moved to
    /// the DeadPlayer layer, so the player's own <see cref="RecordableIdentifier"/> can no longer be
    /// seen. What lies on the floor is a ragdoll created locally on each machine, without a
    /// NetworkObject and with physics that settle a little differently on every peer.</para>
    /// <para>So the server waits for its ragdoll to settle, measures where it lies and shares that
    /// point. Every peer - late joiners too - then places the same small trigger there, on the
    /// Recordable layer, carrying a PlayerDead identifier. Because it has no NetworkObject the vision
    /// sensor names it by position, and the identical position on every peer is what lets the
    /// filming player's machine resolve it.</para>
    /// </remarks>
    public class DeadBodyRecordable : NetworkBehaviour
    {
        [SerializeField] private PlayerDead playerDead;

        [Tooltip("The living player's identifier. Viewing time, audience and cooldowns are copied from it.")]
        [SerializeField] private RecordableIdentifier livingIdentifier;

        [Tooltip("Seconds the server waits for the ragdoll to stop before measuring where it lies.")]
        [SerializeField, Min(0f)] private float settleDelay = 1.5f;

        [Tooltip("Smallest radius of the filmable area around the body, in metres.")]
        [SerializeField, Min(0.1f)] private float minRadius = 0.4f;

        [Tooltip("Largest radius of the filmable area around the body, in metres.")]
        [SerializeField, Min(0.1f)] private float maxRadius = 0.9f;

        // Declared before _placed on purpose: a client reads them in this order, so the point and
        // size are already in when _placed's callback creates the marker.
        private readonly NetworkVariable<Vector3> _bodyCentre = new();
        private readonly NetworkVariable<float> _bodyRadius = new();
        private readonly NetworkVariable<bool> _placed = new();

        private GameObject _marker;
        private Transform _ragdollHead;

        public override void OnNetworkSpawn()
        {
            if (playerDead == null) playerDead = GetComponent<PlayerDead>();

            _placed.OnValueChanged += Placed_OnValueChanged;

            if (IsServer && playerDead != null)
            {
                playerDead.OnRagdollSpawned += PlayerDead_OnRagdollSpawned;
                playerDead.OnDeathEvent += PlayerDead_OnDeathEvent;
            }

            if (_placed.Value) CreateMarker();
        }

        public override void OnNetworkDespawn()
        {
            _placed.OnValueChanged -= Placed_OnValueChanged;

            if (playerDead != null)
            {
                playerDead.OnRagdollSpawned -= PlayerDead_OnRagdollSpawned;
                playerDead.OnDeathEvent -= PlayerDead_OnDeathEvent;
            }

            DestroyMarker();
        }

        public override void OnDestroy()
        {
            DestroyMarker();
            base.OnDestroy();
        }

        private void PlayerDead_OnRagdollSpawned(Transform headBone)
        {
            _ragdollHead = headBone;
        }

        private void PlayerDead_OnDeathEvent(bool isDead)
        {
            if (!IsServer || !isDead || _placed.Value) return;

            CancelInvoke(nameof(MeasureBody));
            Invoke(nameof(MeasureBody), settleDelay);
        }

        /// <summary>Server only: where the ragdoll came to rest, shared with every peer.</summary>
        private void MeasureBody()
        {
            if (!IsServer || !IsSpawned || _placed.Value) return;

            Bounds bounds = new Bounds(transform.position + Vector3.up * 0.3f, Vector3.one * (minRadius * 2f));

            if (_ragdollHead != null)
            {
                Collider[] colliders = _ragdollHead.root.GetComponentsInChildren<Collider>();
                bool any = false;

                foreach (Collider part in colliders)
                {
                    if (part == null || !part.enabled) continue;

                    if (!any)
                    {
                        bounds = part.bounds;
                        any = true;
                    }
                    else
                    {
                        bounds.Encapsulate(part.bounds);
                    }
                }

                if (!any) bounds.center = _ragdollHead.position;
            }

            float radius = Mathf.Clamp(Mathf.Max(bounds.extents.x, bounds.extents.z), minRadius, maxRadius);

            _bodyCentre.Value = bounds.center;
            _bodyRadius.Value = radius;
            _placed.Value = true;

            // The server's own value-changed callback is not guaranteed to run for its own write.
            CreateMarker();
        }

        private void Placed_OnValueChanged(bool previous, bool current)
        {
            if (current) CreateMarker();
            else DestroyMarker();
        }

        private void CreateMarker()
        {
            if (_marker != null) return;

            int layer = LayerMask.NameToLayer("Recordable");

            _marker = new GameObject($"DeadBody_{OwnerClientId}");
            _marker.layer = layer < 0 ? 0 : layer;
            _marker.transform.position = _bodyCentre.Value;

            SphereCollider area = _marker.AddComponent<SphereCollider>();
            area.isTrigger = true;
            area.radius = _bodyRadius.Value > 0f ? _bodyRadius.Value : minRadius;

            // Set before its Start runs, which is when it registers under its position.
            RecordableIdentifier identifier = _marker.AddComponent<RecordableIdentifier>();
            identifier.targetType = RecordableTarget.PlayerDead;

            if (livingIdentifier != null)
            {
                identifier.minimumViewTime = livingIdentifier.minimumViewTime;
                identifier.audienceGain = livingIdentifier.audienceGain;
                identifier.reviewCooldown = livingIdentifier.reviewCooldown;
                identifier.canBeReviewed = livingIdentifier.canBeReviewed;
                identifier.canBeReviewedForChat = livingIdentifier.canBeReviewedForChat;
                identifier.chatCooldown = livingIdentifier.chatCooldown;
            }
        }

        private void DestroyMarker()
        {
            if (_marker == null) return;

            Destroy(_marker);
            _marker = null;
        }
    }
}
