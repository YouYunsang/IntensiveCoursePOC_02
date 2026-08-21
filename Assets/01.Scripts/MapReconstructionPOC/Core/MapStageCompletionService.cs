using System.Collections.Generic;
using UnityEngine;

namespace MapReconstruction.Poc
{
    /// <summary>
    /// Stage 클리어 또는 다음 Stage 진입 처리 결과를 ViewModel에 전달합니다.
    /// </summary>
    public sealed class MapStageCompletionResult
    {
        public bool Succeeded { get; }
        public bool AdvancedToNextStage { get; }
        public bool AllStagesCompleted { get; }
        public bool AwaitingContinue { get; }
        public string CompletedStageName { get; }
        public string CurrentStageName { get; }
        public string SnapshotId { get; }
        public string ErrorMessage { get; }

        /// <summary>
        /// Stage 완료, Modal 대기, Stage 이동 결과를 하나의 불변 결과로 구성합니다.
        /// </summary>
        public MapStageCompletionResult(
            bool succeeded,
            bool advancedToNextStage,
            bool allStagesCompleted,
            bool awaitingContinue,
            string completedStageName,
            string currentStageName,
            string snapshotId,
            string errorMessage)
        {
            Succeeded = succeeded;
            AdvancedToNextStage = advancedToNextStage;
            AllStagesCompleted = allStagesCompleted;
            AwaitingContinue = awaitingContinue;
            CompletedStageName = completedStageName;
            CurrentStageName = currentStageName;
            SnapshotId = snapshotId;
            ErrorMessage = errorMessage;
        }
    }

    /// <summary>
    /// 정답 성공 시 클리어 Snapshot과 다음 Stage 기준 지도를 확정하고,
    /// 사용자가 Modal 버튼을 눌렀을 때만 실제 Stage 전환을 수행합니다.
    /// </summary>
    public sealed class MapStageCompletionService
    {
        private readonly MapGridModel _gridModel;
        private readonly MapPlacementRepository _repository;
        private readonly MapSnapshotService _snapshotService;
        private readonly MapTimeService _timeService;
        private readonly MapStageService _stageService;
        private readonly MapStageBaselineService _baselineService;
        private readonly MapStageFlowService _flowService;

        /// <summary>
        /// Stage 완료에 필요한 현재 지도 데이터, 누적 기준 상태, 진행 서비스를 주입받습니다.
        /// </summary>
        public MapStageCompletionService(
            MapGridModel gridModel,
            MapPlacementRepository repository,
            MapSnapshotService snapshotService,
            MapTimeService timeService,
            MapStageService stageService,
            MapStageBaselineService baselineService,
            MapStageFlowService flowService)
        {
            _gridModel = gridModel;
            _repository = repository;
            _snapshotService = snapshotService;
            _timeService = timeService;
            _stageService = stageService;
            _baselineService = baselineService;
            _flowService = flowService;
        }

        /// <summary>
        /// 현재 정답 지도를 Snapshot으로 보존하고 Cleared 상태 및 다음 Stage 기준 지도를 확정한 뒤 Modal 대기 상태로 전환합니다.
        /// </summary>
        public MapStageCompletionResult CompleteCurrentStage()
        {
            MapStageDefinitionSO completedStage = _stageService.CurrentStage;
            int completedStageIndex = _stageService.CurrentStageIndex;

            if (completedStage == null)
                return CreateFailure("현재 Stage 정보를 찾을 수 없습니다.");

            if (_flowService.IsAwaitingContinue)
            {
                return new MapStageCompletionResult(
                    true,
                    false,
                    _stageService.AreAllStagesCleared,
                    true,
                    completedStage.DisplayName,
                    completedStage.DisplayName,
                    null,
                    null);
            }

            if (_stageService.IsCurrentStageCleared)
                return CreateFailure("현재 Stage는 이미 클리어 처리되었습니다.");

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

            _baselineService.CaptureCurrent(_gridModel, _repository);

            if (!_flowService.TryEnterAwaitingContinue())
                return CreateFailure("Stage 클리어 확인 상태로 전환하지 못했습니다.");

            return new MapStageCompletionResult(
                true,
                false,
                _stageService.AreAllStagesCleared,
                true,
                completedStage.DisplayName,
                completedStage.DisplayName,
                snapshot.SnapshotId,
                null);
        }

        /// <summary>
        /// Clear Modal의 버튼을 눌렀을 때만 다음 Stage로 이동하며 마지막 Stage면 전체 완료 상태로 확정합니다.
        /// </summary>
        public MapStageCompletionResult ContinueAfterClear()
        {
            MapStageDefinitionSO completedStage = _stageService.CurrentStage;

            if (completedStage == null || !_flowService.IsAwaitingContinue || !_stageService.IsCurrentStageCleared)
                return CreateFailure("다음 Stage로 진행할 수 있는 상태가 아닙니다.");

            if (!_stageService.HasNextStage)
            {
                if (!_flowService.TryCompleteAllStages())
                    return CreateFailure("전체 완료 상태로 전환하지 못했습니다.");

                return new MapStageCompletionResult(
                    true,
                    false,
                    true,
                    false,
                    completedStage.DisplayName,
                    completedStage.DisplayName,
                    null,
                    null);
            }

            string completedStageName = completedStage.DisplayName;

            if (!_stageService.TryAdvanceAfterClear())
                return CreateFailure("다음 Stage를 시작하지 못했습니다. 현재 클리어 상태는 유지됩니다.");

            if (!_flowService.TryResumePlaying())
                return CreateFailure("다음 Stage는 적용되었지만 플레이 상태 전환에 실패했습니다.");

            return new MapStageCompletionResult(
                true,
                true,
                false,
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
                _flowService.IsAwaitingContinue,
                _stageService.CurrentStage?.DisplayName ?? string.Empty,
                _stageService.CurrentStage?.DisplayName ?? string.Empty,
                null,
                errorMessage);
        }
    }
}
