using UnityEngine;

namespace MapReconstruction.Poc
{
    /// <summary>
    /// 하나의 누적 지도를 유지하면서 선형 Stage의 정답, 시간, 편집 기준 상태만 전환합니다.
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
        private readonly MapStageBaselineService _baselineService;

        private int _currentStageIndex;

        public int CurrentStageIndex => _currentStageIndex;
        public int StageCount => _stageCatalog.Count;
        public bool HasNextStage => _currentStageIndex >= 0 && _currentStageIndex < StageCount - 1;
        public bool IsCurrentStageCleared => _progressService.IsCleared(_currentStageIndex);
        public bool AreAllStagesCleared => _progressService.AreAllStagesCleared();
        public MapStageDefinitionSO CurrentStage => _stageCatalog.TryGetStage(_currentStageIndex, out MapStageDefinitionSO stage) ? stage : null;

        /// <summary>
        /// Stage Catalog, 누적 지도 서비스, 세션 진행 상태를 주입받습니다.
        /// </summary>
        public MapStageService(
            MapStageCatalogSO stageCatalog,
            MapGridModel gridModel,
            MapPlacementRepository repository,
            MapEditService editService,
            MapValidationService validationService,
            MapTimeService timeService,
            MapEventHub eventHub,
            MapStageProgressService progressService,
            MapStageBaselineService baselineService)
        {
            _stageCatalog = stageCatalog;
            _gridModel = gridModel;
            _repository = repository;
            _editService = editService;
            _validationService = validationService;
            _timeService = timeService;
            _eventHub = eventHub;
            _progressService = progressService;
            _baselineService = baselineService;
            _currentStageIndex = -1;
        }

        /// <summary>
        /// 새 Play Session의 진행 상태를 초기화하고 첫 Stage만 빈 3x3 지도에서 시작합니다.
        /// </summary>
        public bool Initialize()
        {
            _progressService.ResetSession();

            if (!TryApplyFirstStage())
                return false;

            _baselineService.CaptureCurrent(_gridModel, _repository);
            return true;
        }

        /// <summary>
        /// UI의 누적 단서 Journal이 과거 Stage 데이터까지 읽을 수 있도록 Stage를 안전하게 조회합니다.
        /// </summary>
        public bool TryGetStage(int stageIndex, out MapStageDefinitionSO stage)
        {
            return _stageCatalog.TryGetStage(stageIndex, out stage);
        }

        /// <summary>
        /// 현재 Stage를 Cleared로 확정하고 다음 Stage 하나만 해금합니다.
        /// </summary>
        public bool TryMarkCurrentStageCleared()
        {
            return _progressService.TryMarkCleared(_currentStageIndex);
        }

        /// <summary>
        /// 현재 Stage가 Cleared일 때만 기존 지도는 유지한 채 바로 다음 Stage의 정답과 시간으로 전환합니다.
        /// </summary>
        public bool TryAdvanceAfterClear()
        {
            if (!IsCurrentStageCleared || !HasNextStage)
                return false;

            int nextStageIndex = _currentStageIndex + 1;

            if (!_progressService.CanEnter(nextStageIndex))
                return false;

            return TryApplyCumulativeStage(nextStageIndex);
        }

        /// <summary>
        /// 현재 Stage에서 추가한 변경만 폐기하고 이전 Stage 클리어 당시 누적 지도로 되돌립니다.
        /// </summary>
        public bool ResetCurrentStage()
        {
            if (_currentStageIndex < 0 || _currentStageIndex >= StageCount || IsCurrentStageCleared)
                return false;

            if (!_baselineService.TryRestore(_gridModel, _repository))
            {
                Debug.LogError("[MapStageService] 현재 Stage 기준 지도를 복원하지 못했습니다.");
                return false;
            }

            MapStageDefinitionSO stage = CurrentStage;

            if (stage == null)
                return false;

            _editService.ClearHistory();
            _validationService.SetSolution(stage.Solution);
            _timeService.SetTime(stage.InitialTimeOfDay);
            _eventHub.RaiseGridChanged();
            _eventHub.RaisePlacementsChanged();
            _eventHub.RaiseStageChanged(stage);
            return true;
        }

        /// <summary>
        /// 첫 Stage에서만 Stage 데이터의 초기 Grid를 적용하고 Repository를 비웁니다.
        /// </summary>
        private bool TryApplyFirstStage()
        {
            if (!_stageCatalog.TryGetStage(0, out MapStageDefinitionSO stage)
                || !_progressService.CanEnter(0))
            {
                return false;
            }

            if (!_gridModel.TrySetActiveCells(stage.InitialActiveCells))
            {
                Debug.LogError($"[MapStageService] {stage.DisplayName}의 초기 Grid가 유효하지 않습니다.");
                return false;
            }

            _currentStageIndex = 0;
            _repository.Clear();
            _editService.ClearHistory();
            _validationService.SetSolution(stage.Solution);
            _timeService.SetTime(stage.InitialTimeOfDay);
            _eventHub.RaiseGridChanged();
            _eventHub.RaisePlacementsChanged();
            _eventHub.RaiseStageChanged(stage);
            return true;
        }

        /// <summary>
        /// Stage 2 이후에는 Grid와 Placement를 초기화하지 않고 새 누적 Solution과 기본 시간만 적용합니다.
        /// </summary>
        private bool TryApplyCumulativeStage(int stageIndex)
        {
            if (!_stageCatalog.TryGetStage(stageIndex, out MapStageDefinitionSO stage)
                || !_progressService.CanEnter(stageIndex))
            {
                return false;
            }

            _currentStageIndex = stageIndex;
            _editService.ClearHistory();
            _validationService.SetSolution(stage.Solution);
            _timeService.SetTime(stage.InitialTimeOfDay);
            _eventHub.RaiseStageChanged(stage);
            return true;
        }
    }
}
