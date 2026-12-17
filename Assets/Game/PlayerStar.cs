using UnityEngine;
using EchoLocation.Core;

namespace EchoLocation.Game
{
    // The player's look: a small bright dot that pulses like a star in the
    // night sky, with a soft halo, and a fading tail of light while it moves.
    // No body, no legs, no walk animation. Built entirely at runtime by
    // PlayerController.Awake, so the scenes need no rebuild.
    public class PlayerStar : MonoBehaviour
    {
        // World-unit sizes. The collider (TuningAsset.playerRadius, 0.15)
        // matches the bright dot, not the halo: with a 0.3 collider the
        // player stopped visibly short of every wall and object (Gor,
        // 17 Dec). The halo is light and may spill over a wall.
        public float coreRadius = 0.11f;
        public float glowRadius = 0.45f;
        public float pulsePeriod = 1.8f;

        // Tail of light left behind while moving.
        public float trailSeconds = 0.45f;
        public float trailStartAlpha = 0.75f;

        // Any single-frame jump longer than this is a teleport (spawn,
        // respawn, test setup), not movement: clear the tail instead of
        // drawing a streak across the room.
        public float teleportDistance = 1f;

        private SpriteRenderer _core;
        private SpriteRenderer _glow;
        private TrailRenderer _trail;
        private Vector3 _lastPosition;

        public void Awake()
        {
            _glow = MakeChild("Glow", ProceduralSprites.SoftGlow(), glowRadius * 2f, 9);
            _core = MakeChild("Core", ProceduralSprites.SoftDot(), coreRadius * 2f, 11);

            _trail = gameObject.GetComponent<TrailRenderer>();
            if (_trail == null) _trail = gameObject.AddComponent<TrailRenderer>();
            _trail.time = trailSeconds;
            _trail.minVertexDistance = 0.02f;
            _trail.numCapVertices = 4;
            _trail.widthMultiplier = coreRadius * 2f;
            _trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(trailStartAlpha, 0f), new GradientAlphaKey(0f, 1f) });
            _trail.colorGradient = gradient;
            // Reuse the sprite's own default material (built-in Sprites-Default):
            // already in every build, so no Shader.Find and no new .mat asset.
            _trail.sharedMaterial = _core.sharedMaterial;
            _trail.sortingOrder = 8;
            _trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _trail.receiveShadows = false;
            _trail.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            _trail.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

            _lastPosition = transform.position;
        }

        // Call after moving the player without walking (e.g. to the spawn
        // point) so no tail is drawn from the old position.
        public void ResetTrail()
        {
            _lastPosition = transform.position;
            if (_trail != null) _trail.Clear();
        }

        public void Update()
        {
            float b = StarPulse.Brightness(Time.time, pulsePeriod);

            float coreScale = coreRadius * 2f * (0.9f + 0.2f * b);
            _core.transform.localScale = new Vector3(coreScale, coreScale, 1f);
            _core.color = new Color(1f, 1f, 1f, 0.8f + 0.2f * b);

            float glowScale = glowRadius * 2f * (0.75f + 0.35f * b);
            _glow.transform.localScale = new Vector3(glowScale, glowScale, 1f);
            _glow.color = new Color(1f, 1f, 1f, 0.25f + 0.45f * b);
        }

        public void LateUpdate()
        {
            var p = transform.position;
            if ((p - _lastPosition).sqrMagnitude > teleportDistance * teleportDistance)
            {
                _trail.Clear();
            }
            _lastPosition = p;
        }

        private SpriteRenderer MakeChild(string childName, Sprite sprite, float diameter, int sortingOrder)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            go.transform.localScale = new Vector3(diameter, diameter, 1f);
            go.layer = gameObject.layer;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = Color.white;
            sr.sortingOrder = sortingOrder;
            return sr;
        }
    }
}
