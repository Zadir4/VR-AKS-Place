using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace VRRange.EditorTools
{
    /// <summary>Общие утилиты сборки: дочерние объекты, проставление сериализованных полей, габариты по вершинам.</summary>
    public static class EU
    {
        public static GameObject Child(Transform parent, string name, int layer = -1)
        {
            var go = new GameObject(name);
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
                go.layer = layer >= 0 ? layer : parent.gameObject.layer;
            }
            else if (layer >= 0) go.layer = layer;
            return go;
        }

        public static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform c in go.transform) SetLayerRecursive(c.gameObject, layer);
        }

        static SerializedProperty Prop(SerializedObject so, string name)
        {
            var p = so.FindProperty(name);
            if (p == null) Debug.LogError($"[VRRange] Поле '{name}' не найдено в {so.targetObject.GetType().Name}");
            return p;
        }

        public static void Ref(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            var p = Prop(so, field);
            if (p == null) return;
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void Refs(Object target, string field, IList<Object> values)
        {
            var so = new SerializedObject(target);
            var p = Prop(so, field);
            if (p == null) return;
            p.arraySize = values.Count;
            for (int i = 0; i < values.Count; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void Float(Object target, string field, float value)
        {
            var so = new SerializedObject(target);
            var p = Prop(so, field);
            if (p == null) return;
            p.floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void Int(Object target, string field, int value)
        {
            var so = new SerializedObject(target);
            var p = Prop(so, field);
            if (p == null) return;
            if (p.propertyType == SerializedPropertyType.Enum) p.enumValueIndex = value;
            else p.intValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void Bool(Object target, string field, bool value)
        {
            var so = new SerializedObject(target);
            var p = Prop(so, field);
            if (p == null) return;
            p.boolValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void Vec3(Object target, string field, Vector3 value)
        {
            var so = new SerializedObject(target);
            var p = Prop(so, field);
            if (p == null) return;
            p.vector3Value = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Габариты вершин мешей (MeshFilter/SkinnedMeshRenderer) в локальных координатах space.</summary>
        public static Bounds VertexBounds(Transform space, IEnumerable<GameObject> objects, System.Func<Vector3, bool> filter = null)
        {
            bool init = false;
            var b = new Bounds();
            foreach (var go in objects)
            {
                if (go == null) continue;
                var mf = go.GetComponent<MeshFilter>();
                var mesh = mf != null ? mf.sharedMesh : null;
                if (mesh == null) continue;
                var verts = mesh.vertices;
                var tr = go.transform;
                foreach (var v in verts)
                {
                    var p = space.InverseTransformPoint(tr.TransformPoint(v));
                    if (filter != null && !filter(p)) continue;
                    if (!init) { b = new Bounds(p, Vector3.zero); init = true; }
                    else b.Encapsulate(p);
                }
            }
            return b;
        }

        public static Bounds VertexBounds(Transform space, params GameObject[] objects) => VertexBounds(space, (IEnumerable<GameObject>)objects);

        /// <summary>BoxCollider по габаритам (в координатах host) с запасом pad (в метрах мира).</summary>
        public static BoxCollider Box(GameObject host, Bounds localBounds, float padWorld = 0f, bool trigger = false)
        {
            var c = host.AddComponent<BoxCollider>();
            var s = host.transform.lossyScale;
            var pad = new Vector3(padWorld / Mathf.Abs(s.x), padWorld / Mathf.Abs(s.y), padWorld / Mathf.Abs(s.z)) * 2f;
            c.center = localBounds.center;
            c.size = localBounds.size + pad;
            c.isTrigger = trigger;
            return c;
        }

        /// <summary>
        /// Читаемая копия меша для MeshCollider (только позиции и треугольники) — исходный FBX не меняется,
        /// а в сборке не требуется Read/Write у оригинала.
        /// </summary>
        public static Mesh CollisionCopy(Mesh src)
        {
            string path = $"{P.Meshes}/Colliders/COL_{Sanitize(src.name)}.asset";
            P.EnsureFolder(P.Meshes + "/Colliders");
            var m = new Mesh { name = "COL_" + src.name };
            m.indexFormat = src.indexFormat;
            m.vertices = src.vertices;
            var tris = new List<int>();
            for (int i = 0; i < src.subMeshCount; i++) tris.AddRange(src.GetTriangles(i));
            m.triangles = tris.ToArray();
            m.RecalculateBounds();
            return P.CreateOrReplace(m, path);
        }

        public static string Sanitize(string s)
        {
            foreach (var ch in System.IO.Path.GetInvalidFileNameChars()) s = s.Replace(ch, '_');
            return s.Replace(' ', '_');
        }

        /// <summary>Сохранить объект сцены как префаб (с сохранением GUID) и удалить временный объект.</summary>
        public static GameObject SavePrefab(GameObject go, string path)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path, out bool ok);
            if (!ok) Debug.LogError("[VRRange] Не удалось сохранить префаб " + path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        public static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform c in root)
            {
                var r = FindDeep(c, name);
                if (r != null) return r;
            }
            return null;
        }
    }
}
