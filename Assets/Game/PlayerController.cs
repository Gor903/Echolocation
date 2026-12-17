using UnityEngine;
using EchoLocation.Core;

namespace EchoLocation.Game
{
    [RequireComponent(typeof(Rigidbody2D))]
    public class PlayerController : MonoBehaviour
    {
        public TuningAsset tuning;
        public IInputSource InputSource { get; set; }

        private Rigidbody2D _rb;
        private VoiceCooldown _cooldown;
        private readonly RaycastHit2D[] _castHits = new RaycastHit2D[4];
        private ContactFilter2D _contactFilter;
        private float _lastBumpAt = -999f;
        public AudioSource bumpAudio;

        public System.Action OnVoice;

        // findings.txt rule 6: only one wave active at a time, with a gap
        // after it fades. Wired from GameBootstrap to WaveSystem.VoiceBlockedUntil -
        // a Func, not a serialized reference, so it needs no scene rebuild.
        public System.Func<float> VoiceBlockedUntil;

        // The room's edges (walls, objects, closed doors), wired from
        // GameBootstrap. When set, movement is resolved against them with
        // Core.PlayerMotion instead of a physics cast: the cast missed an
        // edge the circle was already touching, so the player could slip
        // through a thin wall (Gor, 17 Dec).
        public System.Func<RoomSegments> Walls;

        public void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _rb.bodyType = RigidbodyType2D.Kinematic;
            _rb.gravityScale = 0f;

            var collider = gameObject.GetComponent<CircleCollider2D>();
            if (collider == null) collider = gameObject.AddComponent<CircleCollider2D>();
            collider.radius = tuning.playerRadius;
            gameObject.layer = Layers.Player;

            // The player is drawn as a small pulsing star with a tail of
            // light (PlayerStar), added here so no scene rebuild is needed.
            if (GetComponent<PlayerStar>() == null)
            {
                gameObject.AddComponent<PlayerStar>();
            }

            _cooldown = new VoiceCooldown(tuning.voiceCooldown);
            _contactFilter = SurfacesFilter();

            if (InputSource == null)
            {
                InputSource = new InputSystemSource();
            }
        }

        public void FixedUpdate()
        {
            var axis = InputSource.MoveAxis;
            if (axis.sqrMagnitude > 1f) axis.Normalize();
            var delta = axis * tuning.moveSpeed * Time.fixedDeltaTime;

            var walls = Walls != null ? Walls() : null;
            if (walls != null)
            {
                if (delta.sqrMagnitude <= 0f) return;
                var from = _rb.position.ToCore();
                var moved = PlayerMotion.Move(from, delta.ToCore(), walls.All, tuning.playerRadius, out bool touched);
                // Bump only when walking into the wall, not sliding along it.
                if (touched && Vec2.Distance(from, moved) < 0.5f * delta.magnitude) PlayBump();
                _rb.MovePosition(moved.ToUnity());
                return;
            }

            var target = _rb.position + delta;
            var hits = _castHits;
            int count = _rb.Cast(delta.normalized, _contactFilter, hits, delta.magnitude + tuning.playerRadius);
            bool blocked = false;
            for (int i = 0; i < count; i++)
            {
                if (hits[i].distance <= delta.magnitude)
                {
                    blocked = true;
                    PlayBump();
                    break;
                }
            }

            _rb.MovePosition(blocked ? _rb.position : target);
        }

        public void Update()
        {
            if (!InputSource.VoicePressedThisFrame) return;
            float blockedUntil = VoiceBlockedUntil != null ? VoiceBlockedUntil() : float.NegativeInfinity;
            if (_cooldown.TryPress(ClockDriver.EchoClock.Now, blockedUntil))
            {
                OnVoice?.Invoke();
            }
        }

        private void PlayBump()
        {
            if (ClockDriver.EchoClock.Now - _lastBumpAt < 0.3f) return;
            _lastBumpAt = ClockDriver.EchoClock.Now;
            if (bumpAudio != null) bumpAudio.Play();
        }

        private static ContactFilter2D SurfacesFilter()
        {
            var f = new ContactFilter2D();
            f.SetLayerMask(Layers.SurfacesMask);
            f.useLayerMask = true;
            f.useTriggers = false;
            return f;
        }
    }
}
