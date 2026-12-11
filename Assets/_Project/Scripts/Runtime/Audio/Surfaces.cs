using System.Collections.Generic;
using UnityEngine;

namespace VRRange
{
    /// <summary>Определение типа поверхности коллайдера с кэшированием (без GetComponent на каждый удар).</summary>
    public static class Surfaces
    {
        static readonly Dictionary<int, SurfaceType> Cache = new Dictionary<int, SurfaceType>(256);

        public static SurfaceType Resolve(Collider c)
        {
            if (c == null) return SurfaceType.Sand;
            int id = c.GetInstanceID();
            if (Cache.TryGetValue(id, out var s)) return s;
            s = Detect(c);
            Cache[id] = s;
            return s;
        }

        static readonly Dictionary<int, int> Own = new Dictionary<int, int>(128);

        /// <summary>
        /// Поверхность попадания в мишень: SurfaceMaterial на самом коллайдере (например, деревянная стойка)
        /// важнее материала мишени; иначе — материал мишени; без мишени — обычное определение.
        /// </summary>
        public static SurfaceType Resolve(Collider c, Target target)
        {
            if (target == null || c == null) return Resolve(c);
            int id = c.GetInstanceID();
            if (!Own.TryGetValue(id, out var own))
            {
                var sm = c.GetComponent<SurfaceMaterial>();
                own = sm != null ? (int)sm.surface : -1;
                Own[id] = own;
            }
            return own >= 0 ? (SurfaceType)own : target.surface;
        }

        static SurfaceType Detect(Collider c)
        {
            var sm = c.GetComponentInParent<SurfaceMaterial>();
            if (sm != null) return sm.surface;

            var pm = c.sharedMaterial;
            if (pm != null && TryParse(pm.name, out var byMat)) return byMat;
            if (TryParse(c.tag, out var byTag)) return byTag;
            return SurfaceType.Sand;
        }

        static bool TryParse(string name, out SurfaceType type)
        {
            type = SurfaceType.Sand;
            if (string.IsNullOrEmpty(name)) return false;
            var n = name.ToLowerInvariant();
            if (n.Contains("metal") || n.Contains("steel")) { type = SurfaceType.Metal; return true; }
            if (n.Contains("wood")) { type = SurfaceType.Wood; return true; }
            if (n.Contains("paper") || n.Contains("cardboard")) { type = SurfaceType.Paper; return true; }
            if (n.Contains("stone") || n.Contains("concrete")) { type = SurfaceType.Stone; return true; }
            if (n.Contains("sand")) { type = SurfaceType.Sand; return true; }
            return false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Cache.Clear();
            Own.Clear();
        }
    }
}
