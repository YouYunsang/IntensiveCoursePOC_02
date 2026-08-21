#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace MapReconstruction.Poc.Editor
{
    /// <summary>
    /// 다섯 Stage가 하나의 누적 지도 Solution으로 이어지고 Grid 가장자리 제거 규칙이 유지되는지 검사합니다.
    /// </summary>
    public static class MapCumulativeStageSelfCheck
    {
        private const string STAGE_CATALOG_PATH = "Assets/07.Data/MapReconstructionPOC/POC/StageCatalog.asset";
        private const string SETTINGS_PATH = "Assets/07.Data/MapReconstructionPOC/POC/MapPocSettings.asset";
        private const int EXPECTED_STAGE_COUNT = 5;

        /// <summary>
        /// 메뉴에서 누적 Solution, 배치 충돌, Grid 가장자리 제거 규칙을 한 번에 검증합니다.
        /// </summary>
        [MenuItem("Tools/Map Reconstruction POC/Run Cumulative Map Self Check")]
        public static void Run()
        {
            MapStageCatalogSO stageCatalog = AssetDatabase.LoadAssetAtPath<MapStageCatalogSO>(STAGE_CATALOG_PATH);
            MapPocSettingsSO settings = AssetDatabase.LoadAssetAtPath<MapPocSettingsSO>(SETTINGS_PATH);

            bool passed = ValidateStageCatalog(stageCatalog)
                && ValidateCumulativeSolutions(stageCatalog)
                && ValidateSolutionFootprints(stageCatalog)
                && ValidateGridEdgeRemoval(settings)
                && ValidateStageFlow();

            if (passed)
            {
                Debug.Log("[Map Reconstruction POC] Cumulative Map Self Check PASS - 누적 Solution, 비중복 Footprint, Grid 가장자리 제거 규칙이 정상입니다.");
                return;
            }

            Debug.LogError("[Map Reconstruction POC] Cumulative Map Self Check FAIL - Console의 선행 오류를 확인하세요.");
        }

        /// <summary>
        /// Stage Catalog가 다섯 개의 유효 Stage를 순서대로 보유하는지 검사합니다.
        /// </summary>
        private static bool ValidateStageCatalog(MapStageCatalogSO stageCatalog)
        {
            if (stageCatalog == null || stageCatalog.Count != EXPECTED_STAGE_COUNT)
            {
                Debug.LogError($"[Cumulative Map Check] Stage Catalog가 없거나 Stage 수가 {EXPECTED_STAGE_COUNT}개가 아닙니다.");
                return false;
            }

            for (int i = 0; i < stageCatalog.Count; i++)
            {
                if (!stageCatalog.TryGetStage(i, out MapStageDefinitionSO stage) || stage.Solution == null)
                {
                    Debug.LogError($"[Cumulative Map Check] Stage {i + 1} 데이터가 유효하지 않습니다.");
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// 다음 Stage Solution이 이전 Stage의 모든 정답 요소를 동일한 ID, 정의, 좌표, 회전으로 포함하는지 검사합니다.
        /// </summary>
        private static bool ValidateCumulativeSolutions(MapStageCatalogSO stageCatalog)
        {
            for (int stageIndex = 1; stageIndex < stageCatalog.Count; stageIndex++)
            {
                stageCatalog.TryGetStage(stageIndex - 1, out MapStageDefinitionSO previousStage);
                stageCatalog.TryGetStage(stageIndex, out MapStageDefinitionSO currentStage);
                IReadOnlyList<MapSolutionSO.Entry> previousEntries = previousStage.Solution.Entries;
                IReadOnlyList<MapSolutionSO.Entry> currentEntries = currentStage.Solution.Entries;

                if (currentEntries.Count <= previousEntries.Count)
                {
                    Debug.LogError($"[Cumulative Map Check] Stage {stageIndex + 1} Solution이 이전 Stage보다 확장되지 않았습니다.");
                    return false;
                }

                for (int previousIndex = 0; previousIndex < previousEntries.Count; previousIndex++)
                {
                    MapSolutionSO.Entry previous = previousEntries[previousIndex];
                    bool found = false;

                    for (int currentIndex = 0; currentIndex < currentEntries.Count; currentIndex++)
                    {
                        MapSolutionSO.Entry current = currentEntries[currentIndex];

                        if (current.SolutionId == previous.SolutionId
                            && current.Definition == previous.Definition
                            && current.AnchorCoordinate == previous.AnchorCoordinate
                            && current.RotationQuarterTurns == previous.RotationQuarterTurns)
                        {
                            found = true;
                            break;
                        }
                    }

                    if (!found)
                    {
                        Debug.LogError($"[Cumulative Map Check] Stage {stageIndex + 1}에서 이전 정답 '{previous.SolutionId}'가 변경되거나 누락되었습니다.");
                        return false;
                    }
                }
            }

            return true;
        }

        /// <summary>
        /// 각 누적 Solution의 실제 Footprint가 서로 겹치지 않는지 검사합니다.
        /// </summary>
        private static bool ValidateSolutionFootprints(MapStageCatalogSO stageCatalog)
        {
            List<Vector2Int> occupiedCoordinates = new List<Vector2Int>(16);

            for (int stageIndex = 0; stageIndex < stageCatalog.Count; stageIndex++)
            {
                stageCatalog.TryGetStage(stageIndex, out MapStageDefinitionSO stage);
                HashSet<Vector2Int> occupied = new HashSet<Vector2Int>();
                IReadOnlyList<MapSolutionSO.Entry> entries = stage.Solution.Entries;

                for (int entryIndex = 0; entryIndex < entries.Count; entryIndex++)
                {
                    MapSolutionSO.Entry entry = entries[entryIndex];

                    if (entry.Definition == null)
                    {
                        Debug.LogError($"[Cumulative Map Check] Stage {stageIndex + 1}의 '{entry.SolutionId}' Definition이 비어 있습니다.");
                        return false;
                    }

                    MapFootprintUtility.GetOccupiedCoordinates(
                        entry.Definition,
                        entry.AnchorCoordinate,
                        entry.RotationQuarterTurns,
                        occupiedCoordinates);

                    for (int coordinateIndex = 0; coordinateIndex < occupiedCoordinates.Count; coordinateIndex++)
                    {
                        if (!occupied.Add(occupiedCoordinates[coordinateIndex]))
                        {
                            Debug.LogError($"[Cumulative Map Check] Stage {stageIndex + 1} Solution의 {occupiedCoordinates[coordinateIndex]} Cell이 중복 점유됩니다.");
                            return false;
                        }
                    }
                }
            }

            return true;
        }

        /// <summary>
        /// 확장 Cell은 가장자리에서 제거할 수 있고 내부 Cell이나 연결을 끊는 Cell은 제거할 수 없는지 검사합니다.
        /// </summary>
        private static bool ValidateGridEdgeRemoval(MapPocSettingsSO settings)
        {
            if (settings == null)
            {
                Debug.LogError("[Cumulative Map Check] MapPocSettings.asset을 찾을 수 없습니다.");
                return false;
            }

            MapGridModel gridModel = new MapGridModel(settings);
            List<Vector2Int> initialCells = new List<Vector2Int>();

            for (int y = -1; y <= 1; y++)
            {
                for (int x = -1; x <= 1; x++)
                    initialCells.Add(new Vector2Int(x, y));
            }

            if (!gridModel.TrySetActiveCells(initialCells)
                || !gridModel.TryAddAdjacentCell(new Vector2Int(2, 0))
                || !gridModel.TryAddAdjacentCell(new Vector2Int(3, 0)))
            {
                Debug.LogError("[Cumulative Map Check] Grid 확장 테스트 준비에 실패했습니다.");
                return false;
            }

            if (!gridModel.CanRemoveEdgeCell(new Vector2Int(3, 0))
                || gridModel.CanRemoveEdgeCell(Vector2Int.zero)
                || !gridModel.TryRemoveEdgeCell(new Vector2Int(3, 0)))
            {
                Debug.LogError("[Cumulative Map Check] Grid 가장자리 제거 규칙이 예상과 다릅니다.");
                return false;
            }

            return true;
        }
        /// <summary>
        /// 정답 성공 후 즉시 이동하지 않고 Modal 대기 상태를 거친 뒤 명시적 Continue에서만 플레이가 재개되는지 검사합니다.
        /// </summary>
        private static bool ValidateStageFlow()
        {
            MapStageFlowService flowService = new MapStageFlowService();
            flowService.ResetSession();

            if (!flowService.CanEditMap
                || !flowService.TryEnterAwaitingContinue()
                || !flowService.IsAwaitingContinue
                || flowService.CanEditMap
                || !flowService.TryResumePlaying()
                || !flowService.CanEditMap
                || !flowService.TryEnterAwaitingContinue()
                || !flowService.TryCompleteAllStages()
                || !flowService.IsCompleted
                || flowService.CanEditMap)
            {
                Debug.LogError("[Cumulative Map Check] Stage Clear Modal Flow 상태 전이가 예상과 다릅니다.");
                return false;
            }

            return true;
        }

    }
}
#endif
