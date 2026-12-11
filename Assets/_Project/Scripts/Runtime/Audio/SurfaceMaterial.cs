using UnityEngine;

namespace VRRange
{
    /// <summary>
    /// Явная разметка поверхности на коллайдере (дерево, металл, бумага...).
    /// Без компонента тип определяется по имени PhysicMaterial или тегу, по умолчанию — песок.
    /// </summary>
    public class SurfaceMaterial : MonoBehaviour
    {
        public SurfaceType surface = SurfaceType.Sand;
    }
}
