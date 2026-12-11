using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.OpenXR;

namespace VRRange.EditorTools
{
    /// <summary>Отладка: какие OpenXR-фичи включены и какие настройки URP/качества у Android.</summary>
    public static class XRCheck
    {
        [MenuItem("Tools/VRRange/Debug/Dump XR & Quality Settings")]
        public static void Dump()
        {
            var sb = new StringBuilder();
            foreach (var g in new[] { BuildTargetGroup.Android, BuildTargetGroup.Standalone })
            {
                var s = OpenXRSettings.GetSettingsForBuildTargetGroup(g);
                sb.AppendLine($"== OpenXR {g}: renderMode={s.renderMode} depthSubmission={s.depthSubmissionMode} foveation={s.foveatedRenderingApi}");
                foreach (var f in s.GetFeatures().OrderBy(f => f.name))
                    sb.AppendLine($"   [{(f.enabled ? "x" : " ")}] {f.name} ({f.GetType().Name})");
            }
            var names = QualitySettings.names;
            sb.AppendLine("Quality levels: " + string.Join(", ", names));
            foreach (var kv in QualitySettings.GetActiveQualityLevelsForPlatform("Android").Select(i => i))
                sb.AppendLine("Android active level idx " + kv);
            for (int i = 0; i < names.Length; i++)
            {
                var rp = QualitySettings.GetRenderPipelineAssetAt(i) as UniversalRenderPipelineAsset;
                if (rp == null) continue;
                sb.AppendLine($"[{i}] {names[i]} -> {rp.name}: msaa={rp.msaaSampleCount} hdr={rp.supportsHDR} renderScale={rp.renderScale} shadowDist={rp.shadowDistance} cascades={rp.shadowCascadeCount} mainShadowRes={rp.mainLightShadowmapResolution} addLights={rp.additionalLightsRenderingMode} softShadows={rp.supportsSoftShadows} depthTex={rp.supportsCameraDepthTexture} opaqueTex={rp.supportsCameraOpaqueTexture} srpBatcher={rp.useSRPBatcher}");
            }
            sb.AppendLine($"Default Android quality: {QualitySettings.GetQualityLevel()}");
            sb.AppendLine($"Player: gfx={string.Join(",", PlayerSettings.GetGraphicsAPIs(BuildTarget.Android))} backend={PlayerSettings.GetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android)} arch={PlayerSettings.Android.targetArchitectures} minSdk={PlayerSettings.Android.minSdkVersion} targetSdk={PlayerSettings.Android.targetSdkVersion} id={PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android)} tex={EditorUserBuildSettings.androidBuildSubtarget} staticBatching / colorSpace={PlayerSettings.colorSpace} stereo?");
            System.IO.File.WriteAllText("Library/VRRangeXR.txt", sb.ToString());
            Debug.Log("[VRRange] XR dump written");
        }
    }
}
