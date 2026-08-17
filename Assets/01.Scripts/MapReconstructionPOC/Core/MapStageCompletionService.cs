using System.Collections.Generic;
using UnityEngine;

namespace MapReconstruction.Poc
{
    /// <summary>
    /// Stage 클리어 처리 결과를 ViewModel에 전달합니다.
    /// </summary>
    public sealed class MapStageCompletionResult
    {
        public bool Succeeded { get; }
        public bool AdvancedToNextStage { get; }
        public bool AllStagesCompleted { get; }
        public string CompletedStageName { get; }
        public string CurrentStageName { get; }
        public string SnapshotId { get; }
        public string ErrorMessage { get; }

        /// <summary>
        /// Stage 완료, 자동 이동, Snapshot 저장 결과를 하나의 불변 결과로 구성합니다.
        /// </summary>
        public MapStageCompletionResult(
            bool succeeded,
            bool advancedToNextStage,
            bool allStagesCompleted,
            string completedStageName,
            string currentStageName,
            string snapshotId,
            string errorMessage)
        {
            Succeeded = succeeded;
            AdvancedToNextStage = advancedToNextStage;
            AllStagesCompleted = allStagesCompleted;
            CompletedStageName = completedStageName;
            CurrentStageName = currentStageName;
            SnapshotId = snapshotId;
            ErrorMessage = errorMessage;
        }
    }

    /// <summary>
    /// 정답 검증 성공 이후의 Stage 클리어 Snapshot 보존과 다음 Stage 자동 이동을 원자적인 흐름으로 조율합니다.
    /// </summary>
    public sealed class MapStageCompletionService
    {
        private readonly MapGridModel _gridModel;
        private readonly MapPlacementRepository _repository;
        private readonly MapSnapshotService _snapshotService;
        private readonly MapTimeService _timeService;
        private readonly MapStageService _stageService;

        /// <summary>
        /// Stage 완료에 필요한 현재 지도 데이터와 진행 서비스를 주입받습니다.
        /// </summary>
        public MapStageCompletionService(
            MapGridModel gridModel,
            MapPlacementRepository repository,
            MapSnapshotService snapshotService,
            MapTimeService timeService,
            MapStageService stageService)
        {
            _gridModel = gridModel;
            _repository = repository;
            _snapshotService = snapshotService;
            _timeService = timeService;
            _stageService = stageService;
        }

        /// <summary>
        /// 현재 Stage의 클리어 지도를 먼저 Snapshot으로 보존한 뒤 진행 상태를 확정하고 다음 Stage로 자동 이동합니다.
        /// </summary>
        public MapStageCompletionResult CompleteCurrentStage()
        {
            MapStageDefinitionSO completedStage = _stageService.CurrentStage;
            int completedStageIndex = _stageService.CurrentStageIndex;

            if (completedStage == null)
                return CreateFailure("현재 Stage 정보를 찾을 수 없습니다.");

            if (_stageService.IsCurrentStageCleared)
                return CompleteAlreadyClearedStage(completedStage.DisplayName);

            List<Vector2Int> activeCells = _gridModel.CreateActiveCellSnapshot();
            List<MapPlacementRecord> placements = _repository.CreateSnapshot();

            if (!_snapshotService.TryCaptureStageClear(
                    completedStage.Id,
                    completedStageIndex + 1,
                    completedStage.DisplayName,
                    activeCells,
                    _timeService.TimeOfDay,
                    placements,
                    out MapSnapshotData snapshot))
            {
                return CreateFailure("Stage 클리어 지도를 Snapshot으로 보존하지 못했습니다. Stage 진행은 변경하지 않았습니다.");
            }

            if (!_stageService.TryMarkCurrentStageCleared())
                return CreateFailure("Stage 진행 상태를 Cleared로 전환하지 못했습니다.");

            if (!_stageService.HasNextStage)
            {
                return new MapStageCompletionResult(
                    true,
                    false,
                    _stageService.AreAllStagesCleared,
                    completedStage.DisplayName,
                    completedStage.DisplayName,
                    snapshot.SnapshotId,
                    null);
            }

            if (!_stageService.TryAdvanceAfterClear())
            {
                return new MapStageCompletionResult(
                    false,
                    false,
                    false,
                    completedStage.DisplayName,
                    completedStage.DisplayName,
                    snapshot.SnapshotId,
                    "Stage는 클리어 처리되었지만 다음 Stage 초기화에 실패했습니다. 다시 검증하면 전환을 재시도합니다.");
            }

            return new MapStageCompletionResult(
                true,
                true,
                false,
                completedStage.DisplayName,
                _stageService.CurrentStage?.DisplayName ?? string.Empty,
                snapshot.SnapshotId,
                null);
        }

        /// <summary>
        /// 이미 Cleared인 Stage에서 전환 실패 후 다시 검증한 경우 Snapshot 중복 생성 없이 다음 Stage 이동만 재시도합니다.
        /// </summary>
        private MapStageCompletionResult CompleteAlreadyClearedStage(string completedStageName)
        {
            if (!_stageService.HasNextStage)
            {
                return new MapStageCompletionResult(
                    true,
                    false,
                    _stageService.AreAllStagesCleared,
                    completedStageName,
                    completedStageName,
                    null,
                    null);
            }

            if (!_stageService.TryAdvanceAfterClear())
                return CreateFailure("다음 Stage 초기화에 실패했습니다. 현재 클리어 상태는 유지됩니다.");

            return new MapStageCompletionResult(
                true,
                true,
                false,
                completedStageName,
                _stageService.CurrentStage?.DisplayName ?? string.Empty,
                null,
                null);
        }

        /// <summary>
        /// 실패 결과를 일관된 형식으로 생성합니다.
        /// </summary>
        private MapStageCompletionResult CreateFailure(string errorMessage)
        {
            return new MapStageCompletionResult(
                false,
                false,
                false,
                _stageService.CurrentStage?.DisplayName ?? string.Empty,
                _stageService.CurrentStage?.DisplayName ?? string.Empty,
                null,
                errorMessage);
        }
    }
}
