using System.Text;
using UnityEditor;
using UnityEngine;

namespace VRRange.EditorTools
{
    /// <summary>
    /// Отладочный дамп: иерархии моделей и префабов в текстовый файл (Library/VRRangeDump.txt).
    /// Нужен для проверки масштабов, pivot'ов и состава рига без открытия редактора.
    /// </summary>
    public static class DevDump
    {
        [MenuItem("Tools/VRRange/Debug/Dump Asset Info")]
        public static void Run()
        {
            var sb = new StringBuilder();
            sb.AppendLine("ActiveBuildTarget: " + EditorUserBuildSettings.activeBuildTarget);
            DumpModel(sb, "Assets/Assets/aks-74u.fbx", true);
            DumpModel(sb, "Assets/Assets/Assaut_poligon.fbx", false);
            DumpModel(sb, "Assets/Assets/Case.fbx", false);
            DumpModel(sb, "Assets/Samples/XR Hands/1.8.1/HandVisualizer/Models/RightHand.fbx", false);
            DumpModel(sb, "Assets/Samples/XR Hands/1.8.1/HandVisualizer/Models/LeftHand.fbx", false);
            DumpModel(sb, "Assets/Samples/XR Interaction Toolkit/3.5.1/Starter Assets/DemoAssets/Prefabs/Interactables/Blaser.prefab", false);
            DumpBoltVerts(sb);
            System.IO.File.WriteAllText("Library/VRRangeDump.txt", sb.ToString());
            Debug.Log("[VRRange] Dump written");
        }

        static void DumpModel(StringBuilder sb, string path, bool verts)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            sb.AppendLine("===== MODEL " + path);
            if (asset == null) { sb.AppendLine("  NOT FOUND"); return; }
            var go = Object.Instantiate(asset);
            go.transform.position = Vector3.zero;
            go.transform.rotation = Quaternion.identity;
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
            {
                var line = new StringBuilder();
                line.Append(new string(' ', Depth(t, go.transform) * 2));
                line.Append(t.name).Append(" lp=").Append(V(t.localPosition)).Append(" le=").Append(V(t.localEulerAngles)).Append(" ls=").Append(V(t.localScale));
                line.Append(" wp=").Append(V(t.position)).Append(" fwd=").Append(V(t.forward)).Append(" up=").Append(V(t.up)).Append(" right=").Append(V(t.right));
                var r = t.GetComponent<Renderer>();
                if (r != null)
                {
                    line.Append(" | wb c=").Append(V(r.bounds.center)).Append(" s=").Append(V(r.bounds.size));
                    var mf = t.GetComponent<MeshFilter>();
                    var mesh = mf != null ? mf.sharedMesh : (r as SkinnedMeshRenderer)?.sharedMesh;
                    if (mesh != null) line.Append(" mesh=").Append(mesh.name).Append(" mb c=").Append(V(mesh.bounds.center)).Append(" s=").Append(V(mesh.bounds.size)).Append(" sub=").Append(mesh.subMeshCount);
                    line.Append(" mats=");
                    foreach (var m in r.sharedMaterials) line.Append(m != null ? m.name : "null").Append(',');
                }
                sb.AppendLine(line.ToString());
            }
            Object.DestroyImmediate(go);
        }

        static void DumpBoltVerts(StringBuilder sb)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Assets/aks-74u.fbx");
            var go = Object.Instantiate(asset);
            foreach (var name in new[] { "aks74u bolt", "aks74u selector", "aks74u grip", "aks74u dust cover", "aks74u receiver", "ak74 30rnd bakelite mag", "aks74u trigga" })
            {
                var t = go.transform.Find(name);
                var mesh = t.GetComponent<MeshFilter>().sharedMesh;
                var v = mesh.vertices;
                sb.AppendLine("== VERTS " + name + " count=" + v.Length);
                // Гистограмма по X (модельное пространство): для каждого среза — min/max Y и Z.
                float minX = float.MaxValue, maxX = float.MinValue;
                var w = new Vector3[v.Length];
                for (int i = 0; i < v.Length; i++) { w[i] = t.TransformPoint(v[i]); minX = Mathf.Min(minX, w[i].x); maxX = Mathf.Max(maxX, w[i].x); }
                int bins = 16;
                for (int b = 0; b < bins; b++)
                {
                    float x0 = minX + (maxX - minX) * b / bins, x1 = minX + (maxX - minX) * (b + 1) / bins;
                    float y0 = float.MaxValue, y1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue; int n = 0;
                    foreach (var p in w) if (p.x >= x0 && p.x <= x1) { n++; y0 = Mathf.Min(y0, p.y); y1 = Mathf.Max(y1, p.y); z0 = Mathf.Min(z0, p.z); z1 = Mathf.Max(z1, p.z); }
                    if (n > 0) sb.AppendLine($"  x[{x0:F2}..{x1:F2}] n={n} y[{y0:F3}..{y1:F3}] z[{z0:F3}..{z1:F3}]");
                }
            }
            Object.DestroyImmediate(go);
        }

        static void DumpPrefab(StringBuilder sb, string path)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            sb.AppendLine("===== PREFAB " + path);
            if (asset == null) { sb.AppendLine("  NOT FOUND"); return; }
            foreach (var t in asset.GetComponentsInChildren<Transform>(true))
            {
                var line = new StringBuilder();
                line.Append(new string(' ', Depth(t, asset.transform) * 2)).Append(t.name).Append(t.gameObject.activeSelf ? "" : " (inactive)").Append(" lp=").Append(V(t.localPosition)).Append(" : ");
                foreach (var c in t.GetComponents<Component>())
                {
                    if (c == null || c is Transform) continue;
                    line.Append(c.GetType().Name);
                    if (c is Behaviour b && !b.enabled) line.Append("(off)");
                    line.Append(", ");
                }
                sb.AppendLine(line.ToString());
            }
        }

        static int Depth(Transform t, Transform root)
        {
            int d = 0;
            while (t != root && t != null) { d++; t = t.parent; }
            return d;
        }

        static string V(Vector3 v) => $"({v.x:F3},{v.y:F3},{v.z:F3})";
    }
}
