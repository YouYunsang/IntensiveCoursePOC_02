#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace MapReconstruction.Poc.Editor
{
    /// <summary>
    /// 선형 Stage 진행 규칙이 이전 Stage 재진입 없이 순서대로 동작하는지 빠르게 검사합니다.
    /// </summary>
    public static class MapStageProgressSelfCheck
    {
        private const int TEST_STAGE_COUNT = 5;

        /// <summary>
        /// 메뉴에서 5 Stage 진행 상태 전이를 검증하고 결과를 Console에 출력합니다.
        /// </summary>
        [MenuItem("Tools/Map Reconstruction POC/Run Stage Progress Self Check")]
        public static void Run()
        {
            MapStageProgressService progressService = new MapStageProgressService(TEST_STAGE_COUNT);
            bool passed = ValidateInitialState(progressService)
                && ValidateSequentialClear(progressService)
                && progressService.AreAllStagesCleared();

            if (passed)
            {
                Debug.Log("[Map Reconstruction POC] Stage Progress Self Check PASS - 순차 해금, 이전 Stage 재진입 차단, 전체 클리어 상태가 정상입니다.");
                return;
            }

            Debug.LogError("[Map Reconstruction POC] Stage Progress Self Check FAIL - Stage 진행 상태 전이를 확인하세요.");
        }

        /// <summary>
        /// 첫 Stage만 Available이고 나머지는 Locked인지 확인합니다.
        /// </summary>
        private static bool ValidateInitialState(MapStageProgressService progressService)
        {
            if (progressService.GetState(0) != MapStageProgressState.Available)
                return false;

            for (int i = 1; i < TEST_STAGE_COUNT; i++)
            {
                if (progressService.GetState(i) != MapStageProgressState.Locked)
                    return false;
            }

            return !progressService.TryMarkCleared(1);
        }

        /// <summary>
        /// 각 Stage를 순서대로 클리어했을 때 다음 Stage만 해금되고 과거 Stage는 재진입 불가인지 확인합니다.
        /// </summary>
        private static bool ValidateSequentialClear(MapStageProgressService progressService)
        {
            for (int stageIndex = 0; stageIndex < TEST_STAGE_COUNT; stageIndex++)
            {
                if (!progressService.CanEnter(stageIndex))
                    return false;

                if (!progressService.TryMarkCleared(stageIndex))
                    return false;

                if (!progressService.IsCleared(stageIndex) || progressService.CanEnter(stageIndex))
                    return false;

                int nextStageIndex = stageIndex + 1;

                if (nextStageIndex < TEST_STAGE_COUNT && !progressService.CanEnter(nextStageIndex))
                    return false;
            }

            return true;
        }
    }
}
#endif
