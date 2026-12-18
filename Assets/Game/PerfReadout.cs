using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace EchoLocation.Game
{
    // A small frame-time readout for finding lag on a phone (Gor, 18 Dec:
    // "it starts to lag when I pass more levels", which the test runner
    // can't reproduce). Hidden by default; tap the level name at the top
    // left three times to show or hide it. It stays on across levels for
    // the rest of the session. Shows frames per second and the slowest
    // frame over the last two seconds, memory in use, and how long the
    // app has been running.
    public class PerfReadout : MonoBehaviour, IPointerClickHandler
    {
        private const float Window = 2f;
        private const float TapWindow = 1.2f;

        public static bool Shown { get; private set; }

        private Text _text;
        private int _taps;
        private float _firstTapAt;
        private int _frames;
        private float _worst;
        private float _windowStart;

        public static PerfReadout Attach(Text tapTarget, RectTransform parent)
        {
            if (tapTarget == null || parent == null) return null;
            tapTarget.raycastTarget = true;
            var readout = tapTarget.gameObject.AddComponent<PerfReadout>();
            readout._text = SonarStyle.MakeText(parent, "PerfReadout", new Vector2(1f, 1f), new Vector2(-50f, -50f), new Vector2(700f, 50f), TextAnchor.MiddleRight);
            var r = readout._text.rectTransform;
            r.pivot = new Vector2(1f, 0.5f);
            SonarStyle.Label(readout._text, 24, SonarStyle.Muted, 0f);
            readout._text.raycastTarget = false;
            readout._text.gameObject.SetActive(Shown);
            readout._windowStart = Time.unscaledTime;
            return readout;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            float now = Time.unscaledTime;
            if (_taps == 0 || now - _firstTapAt > TapWindow)
            {
                _taps = 0;
                _firstTapAt = now;
            }
            _taps++;
            if (_taps < 3) return;
            _taps = 0;
            Shown = !Shown;
            if (_text != null) _text.gameObject.SetActive(Shown);
        }

        public void Update()
        {
            if (!Shown || _text == null) return;
            _frames++;
            _worst = Mathf.Max(_worst, Time.unscaledDeltaTime);
            float elapsed = Time.unscaledTime - _windowStart;
            if (elapsed < Window) return;
            float fps = _frames / elapsed;
            long mb = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1024 * 1024);
            long heap = System.GC.GetTotalMemory(false) / (1024 * 1024);
            int minutes = Mathf.FloorToInt(Time.realtimeSinceStartup / 60f);
            _text.text = $"{fps:F0} FPS  WORST {_worst * 1000f:F0} MS  MEM {mb}+{heap} MB  {minutes} MIN";
            _frames = 0;
            _worst = 0f;
            _windowStart = Time.unscaledTime;
        }
    }
}
