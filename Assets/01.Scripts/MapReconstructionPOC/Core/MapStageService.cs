using UnityEngine;

namespace MapReconstruction.Poc
{
    /// <summary>
    /// 선형 POC Stage의 현재 문제 적용과 다음 Stage 자동 전환을 조율합니다.
    /// 이전 Stage 또는 잠긴 Stage로의 임의 이동 경로는 제공하지 않습니다.
    /// </summary>
    public sealed class MapStageService
    {
        private readonly MapStageCatalogSO _stageCatalog;
        private readonly MapGridModel _gridModel;
        private readonly MapPlacementRepository _repository;
        private readonly MapEditService _editService;
        private readonly MapValidationService _validationService;
        private readonly MapTimeService _timeService;
        private readonly MapEventHub _eventHub;
        private readonly MapStageProgressService _progressService;

        private int _currentStageIndex;

        public int CurrentStageIndex => _currentStageIndex;
        public int StageCount => _stageCatalog.Count;
        public bool HasNextStage => _currentStageIndex >= 0 && _currentStageIndex < StageCount - 1;
        public bool IsCurrentStageCleared => _progressService.IsCleared(_currentStageIndex);
        public bool AreAllStagesCleared => _progressService.AreAllStagesCleared();
        public MapStageDefinitionSO CurrentStage => _stageCatalog.TryGetStage(_currentStageIndex, out MapStageDefinitionSO stage) ? stage : null;

        /// <summary>
        /// Stage Catalog, 지도 상태 서비스, 세션 진행 상태를 주입받습니다.
        /// </summary>
        public MapStageService(
            MapStageCatalogSO stageCatalog,
            MapGridModel gridModel,
            MapPlacementRepository repository,
            MapEditService editService,
            MapValidationService validationService,
            MapTimeService timeService,
            MapEventHub eventHub,
            MapStageProgressService progressService)
        {
            _stageCatalog = stageCatalog;
            _gridModel = gridModel;
            _repository = repository;
            _editService = editService;
            _validationService = validationService;
            _timeService = timeService;
            _eventHub = eventHub;
            _progressService = progressService;
            _currentStageIndex = -1;
        }

        /// <summary>
        /// 새 Play Session의 진행 상태를 초기화하고 첫 Stage만 시작합니다.
        /// </summary>
        public bool Initialize()
        {
            _progressService.ResetSession();
            return TryApplyStage(0);
        }

        /// <summary>
        /// 현재 Stage를 Cleared로 확정하고 다음 Stage 하나만 해금합니다.
        /// </summary>
        public bool TryMarkCurrentStageCleared()
        {
            return _progressService.TryMarkCleared(_currentStageIndex);
        }

        /// <summary>
        /// 현재 Stage가 Cleared일 때만 해금된 바로 다음 Stage로 이동합니다.
        /// </summary>
        public bool TryAdvanceAfterClear()
        {
            if (!IsCurrentStageCleared || !HasNextStage)
                return false;

            int nextStageIndex = _currentStageIndex + 1;

            if (!_progressService.CanEnter(nextStageIndex))
                return false;

            return TryApplyStage(nextStageIndex);
        }

        /// <summary>
        /// 현재 Stage만 처음 Grid와 빈 지도 상태로 다시 시작하며 세션 진행 상태는 변경하지 않습니다.
        /// </summary>
        public bool ResetCurrentStage()
        {
            if (_currentStageIndex < 0 || _currentStageIndex >= StageCount)
                return false;

            return TryApplyStage(_currentStageIndex, true);
        }

        /// <summary>
        /// 진입 가능한 Stage의 초기 Grid, 배치, 시간, History를 적용합니다.
        /// </summary>
        private bool TryApplyStage(int stageIndex, bool allowCurrentStageReset = false)
        {
            if (!_stageCatalog.TryGetStage(stageIndex, out MapStageDefinitionSO stage))
                return false;

            bool isCurrentStageReset = allowCurrentStageReset && stageIndex == _currentStageIndex;

            if (!isCurrentStageReset && !_progressService.CanEnter(stageIndex))
                return false;

            if (!_gridModel.TrySetActiveCells(stage.InitialActiveCells))
            {
                Debug.LogError($"[MapStageService] {stage.DisplayName}의 초기 Grid가 유효하지 않습니다.");
                return false;
            }

            _currentStageIndex = stageIndex;
            _repository.Clear();
            _editService.ClearHistory();
            _validationService.SetSolution(stage.Solution);
            _timeService.SetTime(stage.InitialTimeOfDay);
            _eventHub.RaiseGridChanged();
            _eventHub.RaisePlacementsChanged();
            _eventHub.RaiseStageChanged(stage);
            return true;
        }
    }
}
