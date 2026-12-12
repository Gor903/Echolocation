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
        private float _lastBumpAt = -999f;
        public AudioSource bumpAudio;

        public System.Action OnVoice;

        // findings.txt rule 6: only one wave active at a time, with a gap
        // after it fades. Wired from GameBootstrap to WaveSystem.VoiceBlockedUntil -
        // a Func, not a serialized reference, so it needs no scene rebuild.
        public System.Func<float> VoiceBlockedUntil;

        public void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _rb.bodyType = RigidbodyType2D.Kinematic;
            _rb.gravityScale = 0f;

            var collider = gameObject.GetComponent<CircleCollider2D>();
            if (collider == null) collider = gameObject.AddComponent<CircleCollider2D>();
            collider.radius = tuning.playerRadius;
            gameObject.layer = Layers.Player;

            if (GetComponent<SpriteRenderer>() == null)
            {
                var sr = gameObject.AddComponent<SpriteRenderer>();
                sr.sprite = ProceduralSprites.HeadAndShoulders();
                sr.color = Color.white;
                sr.sortingOrder = 10;
            }

            _cooldown = new VoiceCooldown(tuning.voiceCooldown);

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

            var target = _rb.position + delta;
            var hits = new RaycastHit2D[4];
            int count = _rb.Cast(delta.normalized, GetContactFilter(), hits, delta.magnitude + tuning.playerRadius);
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
            float blockedUntil = VoiceBlockedUntil != null ? VoiceBlockedUntil() : float.NegativeInfinity;
            if (InputSource.VoicePressedThisFrame && _cooldown.TryPress(ClockDriver.EchoClock.Now, blockedUntil))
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

        private ContactFilter2D GetContactFilter()
        {
            var f = new ContactFilter2D();
            f.SetLayerMask(Layers.SurfacesMask);
            f.useLayerMask = true;
            f.useTriggers = false;
            return f;
        }
    }
}
