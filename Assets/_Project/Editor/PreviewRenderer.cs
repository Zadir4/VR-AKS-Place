using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRRange.EditorTools
{
    /// <summary>Отладочные рендеры (batchmode с графикой): проверка компоновки сцены и префабов без шлема.</summary>
    public static class PreviewRenderer
    {
        public const string OutDir = "Library/VRRangePreview";

        public static void Shot(string file, Vector3 pos, Vector3 lookAt, float fov = 60f, int w = 1280, int h = 720, float near = 0.01f, Color? clear = null)
        {
            Directory.CreateDirectory(OutDir);
            var go = new GameObject("PreviewCam");
            var cam = go.AddComponent<Camera>();
            cam.transform.position = pos;
            cam.transform.rotation = Quaternion.LookRotation(lookAt - pos, Mathf.Abs(Vector3.Dot((lookAt - pos).normalized, Vector3.up)) > 0.99f ? Vector3.forward : Vector3.up);
            cam.fieldOfView = fov;
            cam.nearClipPlane = near;
            cam.farClipPlane = 2000f;
            if (clear.HasValue)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = clear.Value;
            }
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;

            var req = new RenderPipeline.StandardRequest { destination = rt };
            if (RenderPipeline.SupportsRenderRequest(cam, req)) RenderPipeline.SubmitRenderRequest(cam, req);
            else cam.Render();

            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(OutDir, file), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(go);
        }
    }
}
