#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace MapReconstruction.Poc.Editor
{
    /// <summary>
    /// 현재 프로젝트가 POC 전제인 URP, DOTween, Input System 자산 구조를 갖췄는지 확인합니다.
    /// </summary>
    public static class MapPocProjectReadinessCheck
    {
        private const string PC_RP_ASSET_PATH = "Assets/Settings/PC_RPAsset.asset";
        private const string PC_RENDERER_PATH = "Assets/Settings/PC_Renderer.asset";
        private const string DOTWEEN_DLL_PATH = "Assets/Plugins/Demigiant/DOTween/DOTween.dll";
        private const string INPUT_ACTIONS_PATH = "Assets/InputSystem_Actions.inputactions";

        /// <summary>
        /// 첨부된 현재 Assets 구조에서 POC가 기대하는 핵심 자산의 존재 여부를 Console에 출력합니다.
        /// </summary>
        [MenuItem("Tools/Map Reconstruction POC/Check Project Readiness")]
        public static void CheckProjectReadiness()
        {
            bool success = true;
            success &= CheckAsset(PC_RP_ASSET_PATH, "PC URP Pipeline Asset");
            success &= CheckAsset(PC_RENDERER_PATH, "PC URP Renderer");
            success &= CheckAsset(DOTWEEN_DLL_PATH, "DOTween DLL");
            success &= CheckAsset(INPUT_ACTIONS_PATH, "Input System Actions");

            if (success)
                Debug.Log("[Map Reconstruction POC] Project Readiness PASS - 현재 Assets 구조와 POC 전제가 일치합니다.");
            else
                Debug.LogError("[Map Reconstruction POC] Project Readiness FAIL - 위 누락 자산을 확인하세요.");
        }

        /// <summary>
        /// 지정한 Unity Asset 경로가 실제로 로드 가능한지 검사합니다.
        /// </summary>
        private static bool CheckAsset(string assetPath, string label)
        {
            Object asset = AssetDatabase.LoadMainAssetAtPath(assetPath);

            if (asset != null)
            {
                Debug.Log($"[Map Reconstruction POC] OK: {label} -> {assetPath}");
                return true;
            }

            Debug.LogError($"[Map Reconstruction POC] MISSING: {label} -> {assetPath}");
            return false;
        }
    }
}
#endif
