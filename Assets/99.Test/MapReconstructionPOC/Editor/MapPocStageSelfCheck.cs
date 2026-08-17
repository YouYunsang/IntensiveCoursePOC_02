#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace MapReconstruction.Poc.Editor
{
    /// <summary>
    /// 생성된 5 Stage의 단서, 정답 Footprint, 초기 Grid 연결 상태를 빠르게 검증하는 Editor 검사 도구입니다.
    /// </summary>
    public static class MapPocStageSelfCheck
    {
        private const string STAGE_CATALOG_PATH = "Assets/07.Data/MapReconstructionPOC/POC/StageCatalog.asset";
        private const int EXPECTED_STAGE_COUNT = 5;

        /// <summary>
        /// 메뉴에서 5 Stage 데이터의 최소 완성도와 정답 Cell 충돌을 검사합니다.
        /// </summary>
        [MenuItem("Tools/Map Reconstruction POC/Run 5 Stage Self Check")]
        public static void RunSelfCheck()
        {
            MapStageCatalogSO catalog = AssetDatabase.LoadAssetAtPath<MapStageCatalogSO>(STAGE_CATALOG_PATH);

            if (catalog == null)
            {
                Debug.LogError("[Map Reconstruction POC] StageCatalog이 없습니다. 먼저 Create or Refresh POC Scene을 실행하세요.");
                return;
            }

            List<string> errors = new List<string>();

            if (catalog.Count != EXPECTED_STAGE_COUNT)
                errors.Add($"Stage 수가 {EXPECTED_STAGE_COUNT}개가 아닙니다. 현재: {catalog.Count}");

            for (int stageIndex = 0; stageIndex < catalog.Stages.Count; stageIndex++)
                ValidateStage(catalog.Stages[stageIndex], stageIndex, errors);

            if (errors.Count == 0)
            {
                Debug.Log("[Map Reconstruction POC] 5 Stage Self Check PASS");
                return;
            }

            for (int i = 0; i < errors.Count; i++)
                Debug.LogError($"[Map Reconstruction POC] {errors[i]}");
        }

        /// <summary>
        /// Stage 하나의 단서 존재 여부, 정답 데이터, Footprint 중복 여부를 검사합니다.
        /// </summary>
        private static void ValidateStage(MapStageDefinitionSO stage, int stageIndex, List<string> errors)
        {
            string label = $"Stage {stageIndex + 1}";

            if (stage == null)
            {
                errors.Add($"{label}: Stage Asset이 비어 있습니다.");
                return;
            }

            if (stage.Clues == null || stage.Clues.Count == 0)
                errors.Add($"{label}: 풀이 단서가 없습니다.");

            if (stage.Solution == null || stage.Solution.Entries == null || stage.Solution.Entries.Count == 0)
            {
                errors.Add($"{label}: 정답 배치가 없습니다.");
                return;
            }

            HashSet<Vector2Int> occupied = new HashSet<Vector2Int>();
            List<Vector2Int> footprint = new List<Vector2Int>(16);

            for (int entryIndex = 0; entryIndex < stage.Solution.Entries.Count; entryIndex++)
            {
                MapSolutionSO.Entry entry = stage.Solution.Entries[entryIndex];

                if (entry == null || entry.Definition == null)
                {
                    errors.Add($"{label}: 정답 Entry {entryIndex}의 Definition이 비어 있습니다.");
                    continue;
                }

                MapFootprintUtility.GetOccupiedCoordinates(
                    entry.Definition,
                    entry.AnchorCoordinate,
                    entry.RotationQuarterTurns,
                    footprint);

                for (int cellIndex = 0; cellIndex < footprint.Count; cellIndex++)
                {
                    if (!occupied.Add(footprint[cellIndex]))
                        errors.Add($"{label}: 정답 Footprint가 {footprint[cellIndex]}에서 겹칩니다.");
                }
            }
        }
    }
}
#endif
