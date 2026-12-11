using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace VRRange
{
    /// <summary>
    /// Поза хвата: насколько согнут каждый палец (0 — прямой, 1 — полностью сжат).
    /// Ассеты поз: Assets/_Project/ScriptableObjects/HandPoses/.
    /// </summary>
    [CreateAssetMenu(menuName = "VRRange/Hand Pose", fileName = "HandPose")]
    public class HandPose : ScriptableObject
    {
        [Range(0f, 1f)] public float thumb = 0.6f;
        [Range(0f, 1f)] public float index = 0.8f;
        [Range(0f, 1f)] public float middle = 0.8f;
        [Range(0f, 1f)] public float ring = 0.8f;
        [Range(0f, 1f)] public float little = 0.8f;

        [Tooltip("Указательный палец следует за аналоговым курком (для пистолетной рукояти)")]
        public bool indexFollowsTrigger;
        [Tooltip("Сгиб указательного при полностью нажатом курке")]
        [Range(0f, 1f)] public float indexTriggerPulled = 0.75f;

        public float Get(int finger)
        {
            switch (finger)
            {
                case 0: return thumb;
                case 1: return index;
                case 2: return middle;
                case 3: return ring;
                default: return little;
            }
        }
    }

    /// <summary>
    /// Интерактивный объект, задающий позу руки, которая его держит.
    /// anchor — «виртуальная поза контроллера» на детали: рука визуально прилипает к ней.
    /// </summary>
    public interface IHandPoseSource
    {
        bool TryGetHandPose(IXRSelectInteractor interactor, out HandPose pose, out Transform anchor);
    }
}
