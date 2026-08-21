#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace MapReconstruction.Poc.Editor
{
    /// <summary>
    /// 단서 Journal이 획득한 Stage만 페이지로 탐색하고 검증 강조를 유지하는지 검사합니다.
    /// </summary>
    public static class MapClueJournalSelfCheck
    {
        private const string STAGE_CATALOG_PATH = "Assets/07.Data/MapReconstructionPOC/POC/StageCatalog.asset";
        private const string SETTINGS_PATH = "Assets/07.Data/MapReconstructionPOC/POC/MapPocSettings.asset";
        private const string PLACEABLE_CATALOG_PATH = "Assets/07.Data/MapReconstructionPOC/POC/PlaceableCatalog.asset";

        /// <summary>
        /// 메뉴에서 첫 페이지, Stage 전환, 이전 페이지 복귀, 잠긴 페이지 차단, 검증 강조를 한 번에 확인합니다.
        /// </summary>
        [MenuItem("Tools/Map Reconstruction POC/Run Clue Journal Self Check")]
        public static void Run()
        {
            MapStageCatalogSO stageCatalog = AssetDatabase.LoadAssetAtPath<MapStageCatalogSO>(STAGE_CATALOG_PATH);
            MapPocSettingsSO settings = AssetDatabase.LoadAssetAtPath<MapPocSettingsSO>(SETTINGS_PATH);
            MapPlaceableCatalogSO placeableCatalog = AssetDatabase.LoadAssetAtPath<MapPlaceableCatalogSO>(PLACEABLE_CATALOG_PATH);

            if (!TryCreateStageService(stageCatalog, settings, placeableCatalog, out MapStageService stageService))
            {
                Debug.LogError("[Clue Journal Check] 테스트용 Stage Service를 구성하지 못했습니다.");
                return;
            }

            MapClueJournalViewModel journal = new MapClueJournalViewModel(stageService);
            bool passed = ValidateFirstPage(stageService, journal)
                && ValidateHighlight(stageService, journal)
                && ValidateSecondPage(stageService, journal);

            if (passed)
            {
                Debug.Log("[Map Reconstruction POC] Clue Journal Self Check PASS - Stage 페이지, Scroll용 단서 분리, 검증 강조, 잠긴 페이지 차단이 정상입니다.");
                return;
            }

            Debug.LogError("[Map Reconstruction POC] Clue Journal Self Check FAIL - Console의 선행 오류를 확인하세요.");
        }

        /// <summary>
        /// 프로젝트 SO를 사용해 실제 Runtime과 같은 의존성 방향으로 Stage Service를 구성합니다.
        /// </summary>
        private static bool TryCreateStageService(
            MapStageCatalogSO stageCatalog,
            MapPocSettingsSO settings,
            MapPlaceableCatalogSO placeableCatalog,
            out MapStageService stageService)
        {
            stageService = null;

            if (stageCatalog == null || settings == null || placeableCatalog == null || stageCatalog.Count < 2)
                return false;

            MapEventHub eventHub = new MapEventHub();
            MapGridModel gridModel = new MapGridModel(settings);
            MapPlacementRepository repository = new MapPlacementRepository(gridModel, placeableCatalog);
            MapStageBaselineService baselineService = new MapStageBaselineService();
            MapEditService editService = new MapEditService(
                gridModel,
                repository,
                placeableCatalog,
                new MapCommandHistory(),
                eventHub,
                baselineService);
            MapValidationService validationService = new MapValidationService(repository, null);
            MapTimeService timeService = new MapTimeService(eventHub);
            MapStageProgressService progressService = new MapStageProgressService(stageCatalog.Count);
            stageService = new MapStageService(
                stageCatalog,
                gridModel,
                repository,
                editService,
                validationService,
                timeService,
                eventHub,
                progressService,
                baselineService);
            return stageService.Initialize();
        }

        /// <summary>
        /// 첫 Stage에서는 첫 페이지 하나만 획득되어 이전/다음 페이지가 모두 잠겨 있는지 검사합니다.
        /// </summary>
        private static bool ValidateFirstPage(MapStageService stageService, MapClueJournalViewModel journal)
        {
            if (!stageService.TryGetStage(0, out MapStageDefinitionSO firstStage))
                return false;

            if (journal.PageStageNumber != 1
                || journal.AvailablePageCount != 1
                || journal.CanSelectPreviousPage
                || journal.CanSelectNextPage
                || journal.PageEntries.Count != firstStage.Clues.Count)
            {
                Debug.LogError("[Clue Journal Check] Stage 1 초기 페이지 상태가 예상과 다릅니다.");
                return false;
            }

            return true;
        }

        /// <summary>
        /// 누락 Solution과 연결된 현재 Stage 단서가 Journal 페이지에서 붉은 강조 대상으로 계산되는지 검사합니다.
        /// </summary>
        private static bool ValidateHighlight(MapStageService stageService, MapClueJournalViewModel journal)
        {
            if (!stageService.TryGetStage(0, out MapStageDefinitionSO firstStage))
                return false;

            string relatedSolutionId = FindFirstRelatedSolutionId(firstStage);

            if (string.IsNullOrWhiteSpace(relatedSolutionId))
            {
                Debug.LogError("[Clue Journal Check] Stage 1에서 검증 Highlight를 테스트할 RelatedSolutionId를 찾지 못했습니다.");
                return false;
            }

            journal.ApplyValidationResult(new MapValidationResult(
                new List<string>(),
                new List<string> { relatedSolutionId }));

            for (int i = 0; i < journal.PageEntries.Count; i++)
            {
                if (journal.PageEntries[i].IsHighlighted)
                    return true;
            }

            Debug.LogError("[Clue Journal Check] 누락 Solution과 연결된 단서가 강조되지 않았습니다.");
            return false;
        }

        /// <summary>
        /// Stage 2 획득 후 자동으로 두 번째 페이지가 열리고 Stage 3은 아직 접근할 수 없는지 검사합니다.
        /// </summary>
        private static bool ValidateSecondPage(MapStageService stageService, MapClueJournalViewModel journal)
        {
            if (!stageService.TryMarkCurrentStageCleared() || !stageService.TryAdvanceAfterClear())
            {
                Debug.LogError("[Clue Journal Check] Stage 2 전환 준비에 실패했습니다.");
                return false;
            }

            journal.FollowCurrentStage();

            if (!stageService.TryGetStage(1, out MapStageDefinitionSO secondStage)
                || journal.PageStageNumber != 2
                || journal.AvailablePageCount != 2
                || !journal.CanSelectPreviousPage
                || journal.CanSelectNextPage
                || journal.PageEntries.Count != secondStage.Clues.Count)
            {
                Debug.LogError("[Clue Journal Check] Stage 2 Journal 페이지 상태가 예상과 다릅니다.");
                return false;
            }

            if (!journal.TrySelectPreviousPage()
                || journal.PageStageNumber != 1
                || journal.CanSelectPreviousPage
                || !journal.CanSelectNextPage
                || !journal.TrySelectNextPage()
                || journal.PageStageNumber != 2
                || journal.TrySelectNextPage())
            {
                Debug.LogError("[Clue Journal Check] 이전/다음 페이지 탐색 또는 잠긴 Stage 차단이 예상과 다릅니다.");
                return false;
            }

            return true;
        }

        /// <summary>
        /// Stage 단서 중 검증 Highlight 테스트에 사용할 첫 RelatedSolutionId를 찾습니다.
        /// </summary>
        private static string FindFirstRelatedSolutionId(MapStageDefinitionSO stage)
        {
            for (int clueIndex = 0; clueIndex < stage.Clues.Count; clueIndex++)
            {
                ClueDefinitionSO clue = stage.Clues[clueIndex];

                if (clue != null && clue.RelatedSolutionIds.Count > 0)
                    return clue.RelatedSolutionIds[0];
            }

            return null;
        }
    }
}
#endif
