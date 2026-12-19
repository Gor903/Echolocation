using UnityEngine;
using UnityEngine.SceneManagement;

namespace EchoLocation.Game
{
    // Development builds only (the "diag" test builds, 19 Dec): every two
    // seconds logs one "[diag]" line to logcat with frame rate, Unity's own
    // frame timings (CPU main / render thread / GPU), and counts of things
    // that could pile up from level to level, so the lag Gor sees on his
    // phone can be read over USB. Never runs in a release build.
    public class DiagLog : MonoBehaviour
    {
        private const float Every = 2f;
        private readonly FrameTiming[] _timings = new FrameTiming[30];
        private float _since;
        private int _frames;
        private float _worst;
        private int _loads;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Start0()
        {
            if (!Debug.isDebugBuild) return;
            var go = new GameObject("DiagLog");
            DontDestroyOnLoad(go);
            go.AddComponent<DiagLog>();
        }

        public void Awake()
        {
            SceneManager.sceneLoaded += (s, m) => _loads++;
            _since = Time.realtimeSinceStartup;
        }

        public void Update()
        {
            FrameTimingManager.CaptureFrameTimings();
            _frames++;
            _worst = Mathf.Max(_worst, Time.unscaledDeltaTime);
            float now = Time.realtimeSinceStartup;
            if (now - _since < Every) return;

            uint n = FrameTimingManager.GetLatestTimings((uint)_timings.Length, _timings);
            double main = 0, render = 0, gpu = 0, frame = 0, present = 0;
            for (int i = 0; i < n; i++)
            {
                main += _timings[i].cpuMainThreadFrameTime;
                render += _timings[i].cpuRenderThreadFrameTime;
                gpu += _timings[i].gpuFrameTime;
                frame += _timings[i].cpuFrameTime;
                present += _timings[i].cpuMainThreadPresentWaitTime;
            }
            if (n > 0) { main /= n; render /= n; gpu /= n; frame /= n; present /= n; }

            int enabledActions = UnityEngine.InputSystem.InputSystem.ListEnabledActions().Count;
            int objects = FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
            int audio = FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
            int renderers = FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length;
            long mem = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1024 * 1024);
            long gfx = UnityEngine.Profiling.Profiler.GetAllocatedMemoryForGraphicsDriver() / (1024 * 1024);
            long heap = System.GC.GetTotalMemory(false) / (1024 * 1024);

            Debug.Log($"[diag] t {now:F0}s loads {_loads} level {(LevelSession.Count > 0 ? LevelSession.CurrentIndex + 1 : 0)} " +
                      $"fps {_frames / (now - _since):F1} worst {_worst * 1000f:F0}ms | " +
                      $"timing n{n} frame {frame:F1} main {main:F1} render {render:F1} gpu {gpu:F1} presentWait {present:F1} ms | " +
                      $"actions {enabledActions} objects {objects} audio {audio} renderers {renderers} | " +
                      $"mem {mem} gfx {gfx} heap {heap} MB | target {Application.targetFrameRate} vsync {QualitySettings.vSyncCount} " +
                      $"timeScale {Time.timeScale} refresh {Screen.currentResolution.refreshRateRatio.value:F0} clock {ClockDriver.EchoClock.Now:F0}");
            _since = now;
            _frames = 0;
            _worst = 0f;
        }
    }
}
