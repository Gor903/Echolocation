using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace EchoLocation.EditorTools
{
    // Headless frame capture: scenes are never hand-authored, so this is also
    // how phase 4/8 prove the picture matches the design, not just the tests.
    public static class CaptureTool
    {
        public static void CIShot()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("CIShotCamera");
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 9f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 100f;
            camGo.transform.position = new Vector3(0, 0, -10);

            // Something non-black in frame proves the render path, not just the clear.
            var quadGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quadGo.transform.position = Vector3.zero;
            quadGo.GetComponent<Renderer>().sharedMaterial.color = Color.white;

            var rt = new RenderTexture(640, 360, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();

            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = null;
            rt.Release();

            var bytes = tex.EncodeToPNG();
            var outDir = Path.Combine(Application.dataPath, "..", "Logs");
            Directory.CreateDirectory(outDir);
            var outPath = Path.Combine(outDir, "shot.png");
            File.WriteAllBytes(outPath, bytes);

            Debug.Log($"CIShot wrote {bytes.Length} bytes to {outPath}");
            EditorApplication.Exit(0);
        }
    }
}
