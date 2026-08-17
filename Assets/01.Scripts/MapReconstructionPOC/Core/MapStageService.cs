using UnityEngine;

namespace MapReconstruction.Poc
{
    /// <summary>
    /// 다섯 POC 스테이지의 선택과 초기 지도 상태 적용을 한 곳에서 조율합니다.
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

        private int _currentStageIndex;

        public int CurrentStageIndex => _currentStageIndex;
        public int StageCount => _stageCatalog.Count;
        public MapStageDefinitionSO CurrentStage => _stageCatalog.TryGetStage(_currentStageIndex, out MapStageDefinitionSO stage) ? stage : null;

        /// <summary>
        /// Stage Catalog과 현재 지도 상태를 변경할 서비스들을 주입받습니다.
        /// </summary>
        public MapStageService(
            MapStageCatalogSO stageCatalog,
            MapGridModel gridModel,
            MapPlacementRepository repository,
            MapEditService editService,
            MapValidationService validationService,
            MapTimeService timeService,
            MapEventHub eventHub)
        {
            _stageCatalog = stageCatalog;
            _gridModel = gridModel;
            _repository = repository;
            _editService = editService;
            _validationService = validationService;
            _timeService = timeService;
            _eventHub = eventHub;
        }

        /// <summary>
        /// 첫 스테이지를 현재 문제로 설정하고 초기 상태를 적용합니다.
        /// </summary>
        public bool Initialize()
        {
            return TrySelectStage(0);
        }

        /// <summary>
        /// 지정 인덱스의 스테이지로 전환하면서 Grid, 배치, 시간, History를 초기화합니다.
        /// </summary>
        public bool TrySelectStage(int stageIndex)
        {
            if (!_stageCatalog.TryGetStage(stageIndex, out MapStageDefinitionSO stage))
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

        /// <summary>
        /// 현재 스테이지를 처음 상태로 다시 시작합니다.
        /// </summary>
        public bool ResetCurrentStage()
        {
            return TrySelectStage(_currentStageIndex);
        }

        /// <summary>
        /// 이전 스테이지로 순환하지 않고 한 단계 이동합니다.
        /// </summary>
        public bool TrySelectPreviousStage()
        {
            return TrySelectStage(Mathf.Max(0, _currentStageIndex - 1));
        }

        /// <summary>
        /// 다음 스테이지로 순환하지 않고 한 단계 이동합니다.
        /// </summary>
        public bool TrySelectNextStage()
        {
            return TrySelectStage(Mathf.Min(StageCount - 1, _currentStageIndex + 1));
        }
    }
}
