using System;
using System.Collections.Generic;
using UnityEngine;

namespace MapReconstruction.Poc
{
    /// <summary>
    /// UI가 ScriptableObject를 직접 해석하지 않도록 배치 선택 정보만 노출합니다.
    /// </summary>
    public sealed class MapPlaceableOptionViewData
    {
        public string Id { get; }
        public string DisplayName { get; }
        public string CategoryName { get; }

        /// <summary>
        /// 배치물 선택 UI에 필요한 최소 표시 데이터를 구성합니다.
        /// </summary>
        public MapPlaceableOptionViewData(string id, string displayName, string categoryName)
        {
            Id = id;
            DisplayName = displayName;
            CategoryName = categoryName;
        }
    }

    /// <summary>
    /// 지도 Domain과 Runtime UI/마우스 상호작용 사이를 중재하는 MV ViewModel입니다.
    /// </summary>
    public sealed class MapPocViewModel : IDisposable
    {
        private readonly MapGridModel _gridModel;
        private readonly MapPlacementRepository _repository;
        private readonly MapPlaceableCatalogSO _catalog;
        private readonly MapEditService _editService;
        private readonly MapValidationService _validationService;
        private readonly MapSnapshotService _snapshotService;
        private readonly MapTimeService _timeService;
        private readonly MapStageService _stageService;
        private readonly MapStageCompletionService _stageCompletionService;
        private readonly MapStageBaselineService _baselineService;
        private readonly MapStageFlowService _flowService;
        private readonly MapEventHub _eventHub;
        private readonly MapClueJournalViewModel _clueJournal;
        private readonly List<MapPlaceableOptionViewData> _placeableOptions = new List<MapPlaceableOptionViewData>();
        private readonly List<string> _blockingIds = new List<string>(4);
        private readonly List<Vector2Int> _previewCells = new List<Vector2Int>(16);
        private readonly List<Vector2Int> _blockedCells = new List<Vector2Int>(16);

        private string _heldDefinitionId;
        private string _heldSourceInstanceId;
        private int _heldRotation;
        private Vector2Int? _heldTargetAnchor;
        private string _selectedPlacementId;
        private int _selectedSnapshotIndex = -1;
        private string _statusMessage = "배치물을 좌클릭으로 잡아 Grid까지 드래그하세요.";

        public event Action StateChanged;

        public IReadOnlyList<MapPlaceableOptionViewData> PlaceableOptions => _placeableOptions;
        public IReadOnlyList<MapClueJournalEntryViewData> CluePageEntries => _clueJournal.PageEntries;
        public int CluePageRevision => _clueJournal.Revision;
        public int CluePageStageNumber => _clueJournal.PageStageNumber;
        public string CluePageTitle => _clueJournal.PageTitle;
        public string CluePageStateLabel => _clueJournal.PageStateLabel;
        public bool CanSelectPreviousCluePage => _clueJournal.CanSelectPreviousPage;
        public bool CanSelectNextCluePage => _clueJournal.CanSelectNextPage;
        public float TimeOfDay => _timeService.TimeOfDay;
        public string StatusMessage => _statusMessage;
        public bool CanUndo => CanEditMap && _editService.CanUndo;
        public bool CanRedo => CanEditMap && _editService.CanRedo;
        public bool IsHoldingObject => !string.IsNullOrWhiteSpace(_heldDefinitionId);
        public bool HasSelectedPlacement => !string.IsNullOrWhiteSpace(_selectedPlacementId);
        public int SnapshotCount => _snapshotService.Snapshots.Count;
        public bool CanSaveSnapshot => CanEditMap && _snapshotService.HasCapacity;
        public bool CanDeleteSelectedSnapshot => CanEditMap && _snapshotService.CanDelete(_selectedSnapshotIndex);
        public bool CanLoadSelectedSnapshot => CanEditMap && _snapshotService.CanLoadForStage(_selectedSnapshotIndex, _stageService.CurrentStage?.Id);
        public bool CanEditMap => _flowService.CanEditMap;
        public bool IsMapInteractionBlocked => !_flowService.CanEditMap;
        public bool IsStageClearModalVisible => _flowService.IsAwaitingContinue;
        public string StageClearModalTitle => _stageService.HasNextStage ? "알맞은 지도를 제작했습니다." : "전체 지도 복원이 완료되었습니다.";
        public string StageClearModalMessage => BuildStageClearModalMessage();
        public string StageClearActionLabel => _stageService.HasNextStage ? "다음 스테이지로" : "확인";
        public MapGridBounds GridBounds => _gridModel.Bounds;
        public int ActiveGridCellCount => _gridModel.ActiveCellCount;
        public int CurrentStageNumber => _stageService.CurrentStageIndex + 1;
        public int StageCount => _stageService.StageCount;
        public string StageLabel => _stageService.CurrentStage != null
            ? $"STAGE {CurrentStageNumber}/{StageCount}  {_stageService.CurrentStage.DisplayName}"
            : "STAGE";
        public string StageObjective => _stageService.CurrentStage?.ObjectiveText ?? string.Empty;
        public string ModeLabel => BuildModeLabel();
        public string RotationLabel => IsHoldingObject ? $"들고 있는 오브젝트 회전: {_heldRotation * 90}°" : "회전: 오브젝트를 든 상태에서 우클릭 또는 R";
        public string SelectedPlacementLabel => BuildSelectedPlacementLabel();
        public string SnapshotLabel => BuildSnapshotLabel();
        public string TimeLabel => BuildTimeLabel();

        /// <summary>
        /// Domain/Application Service를 주입하고 현재 Stage의 UI 표시 데이터를 구성합니다.
        /// </summary>
        public MapPocViewModel(
            MapGridModel gridModel,
            MapPlacementRepository repository,
            MapPlaceableCatalogSO catalog,
            MapEditService editService,
            MapValidationService validationService,
            MapSnapshotService snapshotService,
            MapTimeService timeService,
            MapStageService stageService,
            MapStageCompletionService stageCompletionService,
            MapStageBaselineService baselineService,
            MapStageFlowService flowService,
            MapEventHub eventHub)
        {
            _gridModel = gridModel;
            _repository = repository;
            _catalog = catalog;
            _editService = editService;
            _validationService = validationService;
            _snapshotService = snapshotService;
            _timeService = timeService;
            _stageService = stageService;
            _stageCompletionService = stageCompletionService;
            _baselineService = baselineService;
            _flowService = flowService;
            _eventHub = eventHub;

            BuildPlaceableOptions();
            _clueJournal = new MapClueJournalViewModel(_stageService);

            if (_snapshotService.Snapshots.Count > 0)
                _selectedSnapshotIndex = 0;

            _eventHub.GridChanged += HandleGridChanged;
            _eventHub.PlacementsChanged += HandlePlacementsChanged;
            _eventHub.TimeChanged += HandleTimeChanged;
            _eventHub.ValidationCompleted += HandleValidationCompleted;
            _eventHub.StageChanged += HandleStageChanged;
        }

        /// <summary>
        /// ViewModel이 구독한 이벤트를 모두 해제합니다.
        /// </summary>
        public void Dispose()
        {
            _eventHub.GridChanged -= HandleGridChanged;
            _eventHub.PlacementsChanged -= HandlePlacementsChanged;
            _eventHub.TimeChanged -= HandleTimeChanged;
            _eventHub.ValidationCompleted -= HandleValidationCompleted;
            _eventHub.StageChanged -= HandleStageChanged;
        }

        /// <summary>
        /// UI 팔레트에서 좌클릭을 누른 순간 새 배치물을 마우스로 든 상태로 전환합니다.
        /// </summary>
        public void BeginNewPlacementDrag(string definitionId)
        {
            if (!CanEditMap || !_catalog.TryGetDefinition(definitionId, out _))
                return;

            EndHeldDragVisual();
            _heldDefinitionId = definitionId;
            _heldSourceInstanceId = null;
            _heldRotation = 0;
            _heldTargetAnchor = null;
            SetSelectedPlacement(null);
            _statusMessage = $"{GetDefinitionDisplayName(definitionId)}을 들었습니다. 좌클릭을 유지한 채 Grid 셀 위에서 놓으세요.";
            PublishHeldPreview(false, Vector2Int.zero);
            NotifyStateChanged();
        }
        /// <summary>
        /// 현재 Stage에서 편집 가능한 기존 배치물만 좌클릭 드래그로 들 수 있습니다.
        /// 이전 Stage에서 확정된 배치는 이동할 수 없습니다.
        /// </summary>
        public bool TryBeginExistingPlacementDrag(Vector2Int coordinate)
        {
            if (!CanEditMap || !_repository.TryGetAt(coordinate, out MapPlacementRecord placement))
                return false;

            if (_editService.IsPlacementLocked(placement.InstanceId))
            {
                _statusMessage = $"{GetDefinitionDisplayName(placement.DefinitionId)}은 이전 Stage에서 확정된 지도 요소라 수정할 수 없습니다.";
                SetSelectedPlacement(placement.InstanceId);
                NotifyStateChanged();
                return false;
            }

            EndHeldDragVisual();
            _heldDefinitionId = placement.DefinitionId;
            _heldSourceInstanceId = placement.InstanceId;
            _heldRotation = placement.RotationQuarterTurns;
            _heldTargetAnchor = placement.AnchorCoordinate;
            SetSelectedPlacement(placement.InstanceId);
            _statusMessage = $"{GetDefinitionDisplayName(placement.DefinitionId)}을 들었습니다. 목적 셀까지 드래그한 뒤 놓으세요.";
            PublishHeldPreview(true, placement.AnchorCoordinate);
            NotifyStateChanged();
            return true;
        }
        /// <summary>
        /// 드래그 중 현재 포인터 아래 Anchor를 갱신하고 예상 Footprint/충돌 하이라이트를 계산합니다.
        /// </summary>
        public void UpdateHeldTarget(Vector2Int coordinate, bool hasTarget)
        {
            if (!IsHoldingObject)
                return;

            if (!hasTarget)
            {
                if (_heldTargetAnchor.HasValue)
                {
                    _heldTargetAnchor = null;
                    PublishHeldPreview(false, Vector2Int.zero);
                }

                return;
            }

            if (_heldTargetAnchor.HasValue && _heldTargetAnchor.Value == coordinate)
                return;

            _heldTargetAnchor = coordinate;
            PublishHeldPreview(true, coordinate);
        }

        /// <summary>
        /// 현재 들고 있는 새/기존 오브젝트를 포인터 아래 셀에 Drop하고 성공 여부를 반환합니다.
        /// </summary>
        public bool DropHeldObject(Vector2Int coordinate)
        {
            if (!IsHoldingObject)
                return false;

            _heldTargetAnchor = coordinate;
            bool succeeded;
            string selectedAfterDrop = _heldSourceInstanceId;

            if (string.IsNullOrWhiteSpace(_heldSourceInstanceId))
            {
                succeeded = _editService.TryPlace(_heldDefinitionId, coordinate, _heldRotation, out selectedAfterDrop);
            }
            else if (_repository.TryGetById(_heldSourceInstanceId, out MapPlacementRecord source)
                && source.AnchorCoordinate == coordinate
                && source.RotationQuarterTurns == _heldRotation)
            {
                succeeded = true;
            }
            else
            {
                succeeded = _editService.TryMoveWithDisplacement(_heldSourceInstanceId, coordinate, _heldRotation);
            }

            string displayName = GetDefinitionDisplayName(_heldDefinitionId);
            EndHeldDragVisual();

            if (succeeded)
            {
                SetSelectedPlacement(selectedAfterDrop);
                _statusMessage = $"{displayName} 배치를 완료했습니다.";
            }
            else
            {
                _statusMessage = string.IsNullOrWhiteSpace(_heldSourceInstanceId)
                    ? $"{displayName}을 놓을 수 없습니다. 붉은 예상 셀을 확인하세요."
                    : $"{displayName} 이동에 실패했습니다. 충돌 오브젝트들을 옮길 수 있는 빈 공간이 부족합니다.";
            }

            ClearHeldState();
            NotifyStateChanged();
            return succeeded;
        }

        /// <summary>
        /// 오브젝트를 들고 있을 때 우클릭 또는 R 입력으로 프리뷰 회전을 90도 증가시킵니다.
        /// </summary>
        public void RotateHeldObject()
        {
            if (!IsHoldingObject)
                return;

            if (!_catalog.TryGetDefinition(_heldDefinitionId, out MapPlaceableDefinitionSO definition) || !definition.CanRotate)
            {
                _statusMessage = "이 배치물은 회전하지 않습니다.";
                NotifyStateChanged();
                return;
            }

            _heldRotation = MapFootprintUtility.NormalizeRotation(_heldRotation + 1);

            if (_heldTargetAnchor.HasValue)
                PublishHeldPreview(true, _heldTargetAnchor.Value);

            _statusMessage = $"들고 있는 {definition.DisplayName}을 {_heldRotation * 90}°로 회전했습니다.";
            NotifyStateChanged();
        }

        /// <summary>
        /// 드래그를 취소하고 기존 오브젝트는 원래 위치의 Presentation을 다시 표시합니다.
        /// </summary>
        public void CancelHeldObject()
        {
            if (!IsHoldingObject)
                return;

            EndHeldDragVisual();
            ClearHeldState();
            _statusMessage = "드래그를 취소했습니다.";
            NotifyStateChanged();
        }

        /// <summary>
        /// 우클릭한 좌표에 배치물이 있으면 현재 Stage 편집 가능 배치만 삭제합니다.
        /// </summary>
        public bool DeletePlacementAt(Vector2Int coordinate)
        {
            if (!CanEditMap || IsHoldingObject || !_repository.TryGetAt(coordinate, out MapPlacementRecord placement))
                return false;

            if (_editService.IsPlacementLocked(placement.InstanceId))
            {
                _statusMessage = $"{GetDefinitionDisplayName(placement.DefinitionId)}은 이전 Stage에서 확정되어 삭제할 수 없습니다.";
                NotifyStateChanged();
                return false;
            }

            bool succeeded = _editService.TryRemove(placement.InstanceId);

            if (succeeded)
            {
                if (_selectedPlacementId == placement.InstanceId)
                    SetSelectedPlacement(null);

                _statusMessage = $"{GetDefinitionDisplayName(placement.DefinitionId)}을 삭제했습니다.";
                NotifyStateChanged();
            }

            return succeeded;
        }

        /// <summary>
        /// 짧은 우클릭을 배치물 삭제 또는 현재 Stage에서 확장한 빈 외곽 Cell 제거로 해석합니다.
        /// </summary>
        public void HandleRightClickAt(Vector2Int coordinate)
        {
            if (!CanEditMap || IsHoldingObject)
                return;

            if (_repository.TryGetAt(coordinate, out _))
            {
                DeletePlacementAt(coordinate);
                return;
            }

            TryRemoveGridCellAt(coordinate);
        }

        /// <summary>
        /// 이전 Stage 기준 Cell이 아닌 비어 있는 가장자리 Cell만 우클릭으로 제거합니다.
        /// </summary>
        public bool TryRemoveGridCellAt(Vector2Int coordinate)
        {
            if (!CanEditMap || !_gridModel.Contains(coordinate))
                return false;

            if (_baselineService.IsCellLocked(coordinate))
            {
                _statusMessage = $"{coordinate} 셀은 이전 Stage에서 확정된 지도 영역이라 제거할 수 없습니다.";
                NotifyStateChanged();
                return false;
            }

            if (_repository.TryGetAt(coordinate, out _))
            {
                _statusMessage = "배치물이 있는 셀은 먼저 오브젝트를 제거해야 축소할 수 있습니다.";
                NotifyStateChanged();
                return false;
            }

            bool succeeded = _editService.TryRemoveGridCell(coordinate);
            _statusMessage = succeeded
                ? $"{coordinate} 외곽 셀을 제거했습니다."
                : "이 셀을 제거하면 지도가 끊어지거나 가장자리 셀이 아니어서 제거할 수 없습니다.";
            NotifyStateChanged();
            return succeeded;
        }
        /// <summary>
        /// + 마커가 있는 비활성 셀을 클릭하면 해당 좌표 하나만 Grid에 확장합니다.
        /// </summary>
        public bool TryExpandGridAt(Vector2Int coordinate)
        {
            if (!CanEditMap || !_gridModel.CanAddAdjacentCell(coordinate))
                return false;

            bool succeeded = _editService.TryExpandGrid(coordinate);

            if (succeeded)
            {
                _statusMessage = $"{coordinate} 셀을 확장했습니다. 현재 Stage에서 추가한 빈 가장자리 셀은 짧은 우클릭으로 제거할 수 있습니다.";
                NotifyStateChanged();
            }

            return succeeded;
        }
        /// <summary>
        /// 빈 활성 Cell 또는 확정/편집 가능 배치의 상태를 사용자에게 설명합니다.
        /// </summary>
        public void InspectGridAt(Vector2Int coordinate)
        {
            if (!CanEditMap || !_gridModel.Contains(coordinate))
                return;

            if (_repository.TryGetAt(coordinate, out MapPlacementRecord placement))
            {
                SetSelectedPlacement(placement.InstanceId);
                _statusMessage = _editService.IsPlacementLocked(placement.InstanceId)
                    ? $"{GetDefinitionDisplayName(placement.DefinitionId)}: 이전 Stage에서 확정된 지도 요소입니다."
                    : $"{GetDefinitionDisplayName(placement.DefinitionId)}: 좌클릭 드래그로 이동, 우클릭으로 삭제합니다.";
            }
            else
            {
                SetSelectedPlacement(null);
                _statusMessage = _baselineService.IsCellLocked(coordinate)
                    ? $"빈 셀 {coordinate}. 이전 Stage에서 확정된 지도 영역입니다."
                    : $"빈 셀 {coordinate}. 외곽 +로 확장하거나 현재 Stage에서 추가한 외곽 셀이라면 우클릭으로 제거할 수 있습니다.";
            }

            NotifyStateChanged();
        }
        /// <summary>
        /// 가장 최근 지도 편집을 Undo합니다.
        /// </summary>
        public void Undo()
        {
            if (!CanEditMap)
                return;

            CancelHeldObjectWithoutMessage();
            bool succeeded = _editService.TryUndo();
            _statusMessage = succeeded ? "이전 편집 상태로 되돌렸습니다." : "Undo할 편집이 없습니다.";
            NotifyStateChanged();
        }

        /// <summary>
        /// 가장 최근에 Undo한 지도 편집을 Redo합니다.
        /// </summary>
        public void Redo()
        {
            if (!CanEditMap)
                return;

            CancelHeldObjectWithoutMessage();
            bool succeeded = _editService.TryRedo();
            _statusMessage = succeeded ? "편집을 다시 적용했습니다." : "Redo할 편집이 없습니다.";
            NotifyStateChanged();
        }

        /// <summary>
        /// 선택된 배치물을 Delete/Backspace 단축키로도 삭제할 수 있게 유지합니다.
        /// </summary>
        public void DeleteSelected()
        {
            if (!HasSelectedPlacement || !_repository.TryGetById(_selectedPlacementId, out MapPlacementRecord placement))
                return;

            DeletePlacementAt(placement.AnchorCoordinate);
        }

        /// <summary>
        /// Escape 입력으로 현재 드래그를 취소합니다.
        /// </summary>
        public void CancelInteraction()
        {
            CancelHeldObject();
        }

        /// <summary>
        /// 0~24시간 Slider 값을 시간 Domain에 전달합니다.
        /// </summary>
        public void SetTime(float timeOfDay)
        {
            if (CanEditMap)
                _timeService.SetTime(timeOfDay);
        }

        /// <summary>
        /// 현재 누적 지도를 검증하고 성공하면 클리어 Snapshot과 확정 기준 지도를 보존한 뒤 Modal을 표시합니다.
        /// 실제 다음 Stage 이동은 Modal 버튼을 눌렀을 때만 수행합니다.
        /// </summary>
        public void ValidateMap()
        {
            if (!CanEditMap)
                return;

            CancelHeldObjectWithoutMessage();
            MapValidationResult result = _validationService.Validate();
            _eventHub.RaiseValidationCompleted(result);

            if (!result.IsSuccess)
                return;

            MapStageCompletionResult completionResult = _stageCompletionService.CompleteCurrentStage();

            if (!string.IsNullOrWhiteSpace(completionResult.SnapshotId)
                && _snapshotService.TryFindIndexById(completionResult.SnapshotId, out int snapshotIndex))
            {
                _selectedSnapshotIndex = snapshotIndex;
            }

            if (!completionResult.Succeeded)
            {
                _statusMessage = completionResult.ErrorMessage;
                NotifyStateChanged();
                return;
            }

            _statusMessage = $"{completionResult.CompletedStageName} 복원이 정확합니다. 클리어 지도를 기록했습니다.";
            _eventHub.RaiseMapInputLockChanged(true);
            NotifyStateChanged();
        }

        /// <summary>
        /// Stage Clear Modal 버튼 입력으로만 다음 Stage를 시작하거나 마지막 Stage의 전체 완료를 확정합니다.
        /// </summary>
        public void ContinueAfterStageClear()
        {
            if (!_flowService.IsAwaitingContinue)
                return;

            MapStageCompletionResult result = _stageCompletionService.ContinueAfterClear();

            if (!result.Succeeded)
            {
                _statusMessage = result.ErrorMessage;
                NotifyStateChanged();
                return;
            }

            _eventHub.RaiseMapInputLockChanged(false);

            if (result.AllStagesCompleted)
            {
                _statusMessage = "수집한 증언과 기록을 모두 대조해 구시가지 전체 지도를 복원했습니다.";
                NotifyStateChanged();
                return;
            }

            _statusMessage = $"{result.CurrentStageName} 조사를 시작합니다. 이전에 확정한 지도는 그대로 유지되며 수정할 수 없습니다.";
            NotifyStateChanged();
        }
        /// <summary>
        /// 단서 Journal을 이미 획득한 이전 Stage 페이지로 이동합니다.
        /// </summary>
        public void SelectPreviousCluePage()
        {
            if (_clueJournal.TrySelectPreviousPage())
                NotifyStateChanged();
        }

        /// <summary>
        /// 단서 Journal을 이미 획득한 다음 Stage 페이지로 이동합니다. 현재 진행 Stage 이후로는 넘어가지 않습니다.
        /// </summary>
        public void SelectNextCluePage()
        {
            if (_clueJournal.TrySelectNextPage())
                NotifyStateChanged();
        }

        /// <summary>
        /// 현재 Stage에서 추가한 배치와 Grid 확장만 폐기하고 이전 Stage 클리어 당시 누적 지도로 복원합니다.
        /// </summary>
        public void ResetStage()
        {
            if (!CanEditMap)
                return;

            CancelHeldObjectWithoutMessage();

            if (_stageService.ResetCurrentStage())
            {
                _statusMessage = $"{_stageService.CurrentStage.DisplayName}에서 추가한 변경을 초기화했습니다. 이전까지 확정한 지도는 유지됩니다.";
                NotifyStateChanged();
            }
        }
        /// <summary>
        /// 현재 Stage의 Grid, 배치, 시간을 편집 가능한 수동 Snapshot으로 저장합니다.
        /// </summary>
        public void SaveSnapshot()
        {
            if (!CanEditMap)
                return;

            List<MapPlacementRecord> placements = _repository.CreateSnapshot();
            List<Vector2Int> activeCells = _gridModel.CreateActiveCellSnapshot();
            MapStageDefinitionSO stage = _stageService.CurrentStage;
            MapSnapshotData snapshot = null;
            bool succeeded = stage != null && _snapshotService.TryCapture(
                stage.Id,
                CurrentStageNumber,
                activeCells,
                _timeService.TimeOfDay,
                placements,
                out snapshot);

            if (succeeded)
            {
                _selectedSnapshotIndex = _snapshotService.Snapshots.Count - 1;
                _statusMessage = $"{snapshot.DisplayName}을 저장했습니다.";
            }
            else
            {
                _statusMessage = "수동 지도 Snapshot은 최대 10개입니다. Stage 클리어 Snapshot은 별도로 자동 보존됩니다.";
            }

            NotifyStateChanged();
        }
        /// <summary>
        /// Snapshot 선택을 이전 항목으로 순환 이동합니다.
        /// </summary>
        public void SelectPreviousSnapshot()
        {
            int count = _snapshotService.Snapshots.Count;
            _selectedSnapshotIndex = count == 0 ? -1 : (_selectedSnapshotIndex <= 0 ? count - 1 : _selectedSnapshotIndex - 1);
            NotifyStateChanged();
        }

        /// <summary>
        /// Snapshot 선택을 다음 항목으로 순환 이동합니다.
        /// </summary>
        public void SelectNextSnapshot()
        {
            int count = _snapshotService.Snapshots.Count;
            _selectedSnapshotIndex = count == 0 ? -1 : (_selectedSnapshotIndex < 0 || _selectedSnapshotIndex >= count - 1 ? 0 : _selectedSnapshotIndex + 1);
            NotifyStateChanged();
        }

        /// <summary>
        /// 현재 Stage에서 만든 수동 Snapshot만 복원합니다. Stage Clear 기록과 다른 Stage Snapshot은 비교 기록으로만 유지합니다.
        /// </summary>
        public void LoadSelectedSnapshot()
        {
            if (!CanEditMap)
                return;

            CancelHeldObjectWithoutMessage();

            if (!_snapshotService.TryGetSnapshot(_selectedSnapshotIndex, out MapSnapshotData snapshot))
            {
                _statusMessage = "불러올 Snapshot이 없습니다.";
                NotifyStateChanged();
                return;
            }

            if (snapshot.IsStageClear)
            {
                _statusMessage = "Stage 클리어 Snapshot은 확정 지도 기록이므로 현재 작업 지도로 불러올 수 없습니다.";
                NotifyStateChanged();
                return;
            }

            if (!_snapshotService.CanLoadForStage(_selectedSnapshotIndex, _stageService.CurrentStage?.Id))
            {
                _statusMessage = "다른 Stage에서 만든 수동 Snapshot은 현재 누적 진행과 충돌할 수 있어 불러올 수 없습니다.";
                NotifyStateChanged();
                return;
            }

            if (!_baselineService.ContainsBaseline(snapshot.ActiveCells, snapshot.Placements))
            {
                _statusMessage = "이 Snapshot에는 이전 Stage에서 확정한 지도 일부가 없어 복원할 수 없습니다.";
                NotifyStateChanged();
                return;
            }

            List<Vector2Int> previousActiveCells = _gridModel.CreateActiveCellSnapshot();
            List<MapPlacementRecord> previousPlacements = _repository.CreateSnapshot();

            if (!_gridModel.TrySetActiveCells(snapshot.ActiveCells) || !_repository.TryReplaceAll(snapshot.Placements))
            {
                _gridModel.TrySetActiveCells(previousActiveCells);
                _repository.TryReplaceAll(previousPlacements);
                _statusMessage = "Snapshot을 복원하지 못했습니다.";
                NotifyStateChanged();
                return;
            }

            _editService.ClearHistory();
            _timeService.SetTime(snapshot.TimeOfDay);
            SetSelectedPlacement(null);
            _eventHub.RaiseGridChanged();
            _eventHub.RaisePlacementsChanged();
            _statusMessage = $"{snapshot.DisplayName}을 불러왔습니다.";
            NotifyStateChanged();
        }
        /// <summary>
        /// 선택된 수동 Snapshot을 삭제하며 Stage 클리어 자동 Snapshot은 기록 보존을 위해 삭제하지 않습니다.
        /// </summary>
        public void DeleteSelectedSnapshot()
        {
            if (_selectedSnapshotIndex >= 0
                && _selectedSnapshotIndex < _snapshotService.Snapshots.Count
                && _snapshotService.Snapshots[_selectedSnapshotIndex].IsStageClear)
            {
                _statusMessage = "Stage 클리어 Snapshot은 진행 기록이므로 삭제할 수 없습니다.";
                NotifyStateChanged();
                return;
            }

            bool succeeded = _snapshotService.TryDelete(_selectedSnapshotIndex);

            if (!succeeded)
            {
                _statusMessage = "삭제할 수동 Snapshot이 없습니다.";
                NotifyStateChanged();
                return;
            }

            int count = _snapshotService.Snapshots.Count;
            _selectedSnapshotIndex = count == 0 ? -1 : Mathf.Clamp(_selectedSnapshotIndex, 0, count - 1);
            _statusMessage = "선택한 Snapshot을 삭제했습니다.";
            NotifyStateChanged();
        }

        /// <summary>
        /// Camera Controller가 구독하는 초기화 이벤트를 발생시킵니다.
        /// </summary>
        public void ResetCamera()
        {
            _eventHub.RaiseCameraResetRequested();
            _statusMessage = "카메라 위치, 회전, Zoom을 초기화했습니다.";
            NotifyStateChanged();
        }

        /// <summary>
        /// 현재 Drag 상태의 Footprint, 충돌 좌표, Drop 가능 여부를 계산해 Presentation에 발행합니다.
        /// </summary>
        private void PublishHeldPreview(bool hasTarget, Vector2Int coordinate)
        {
            _previewCells.Clear();
            _blockedCells.Clear();
            _blockingIds.Clear();
            bool canDrop = false;

            if (hasTarget && _catalog.TryGetDefinition(_heldDefinitionId, out MapPlaceableDefinitionSO definition))
            {
                MapFootprintUtility.GetOccupiedCoordinates(definition, coordinate, _heldRotation, _previewCells);
                _repository.GetBlockingPlacements(
                    _heldDefinitionId,
                    coordinate,
                    _heldRotation,
                    _heldSourceInstanceId,
                    _blockingIds,
                    _blockedCells);

                canDrop = string.IsNullOrWhiteSpace(_heldSourceInstanceId)
                    ? _editService.CanPlace(_heldDefinitionId, coordinate, _heldRotation)
                    : _editService.CanMoveWithDisplacement(_heldSourceInstanceId, coordinate, _heldRotation);

                if (!canDrop && _blockedCells.Count == 0)
                {
                    for (int i = 0; i < _previewCells.Count; i++)
                        _blockedCells.Add(_previewCells[i]);
                }
            }

            _eventHub.RaiseDragPresentationChanged(new MapDragPresentationState(
                true,
                _heldDefinitionId,
                _heldSourceInstanceId,
                hasTarget,
                coordinate,
                _heldRotation,
                canDrop,
                _previewCells,
                _blockedCells));
        }

        /// <summary>
        /// Drag Presentation에 비활성 상태를 보내 Ghost와 원본 숨김 상태를 해제합니다.
        /// </summary>
        private void EndHeldDragVisual()
        {
            _eventHub.RaiseDragPresentationChanged(MapDragPresentationState.Inactive());
        }

        /// <summary>
        /// 현재 들고 있는 오브젝트 관련 런타임 상태를 초기화합니다.
        /// </summary>
        private void ClearHeldState()
        {
            _heldDefinitionId = null;
            _heldSourceInstanceId = null;
            _heldRotation = 0;
            _heldTargetAnchor = null;
        }

        /// <summary>
        /// Undo/Stage 전환 내부 처리에서 별도 상태 문구 없이 Drag만 안전하게 취소합니다.
        /// </summary>
        private void CancelHeldObjectWithoutMessage()
        {
            if (!IsHoldingObject)
                return;

            EndHeldDragVisual();
            ClearHeldState();
        }

        /// <summary>
        /// 검증 결과를 단서 Journal에 전달하고 누락 관련 단서가 있는 현재 Stage 페이지를 자동으로 엽니다.
        /// </summary>
        private void HandleValidationCompleted(MapValidationResult result)
        {
            _clueJournal.ApplyValidationResult(result);
            _statusMessage = result.IsSuccess
                ? $"{_stageService.CurrentStage.DisplayName} 해결 완료: 모든 종류, 좌표, 회전이 정답과 일치합니다."
                : $"검증 실패: 잘못 배치 {result.InvalidPlacementIds.Count}개 / 누락 {result.MissingSolutionIds.Count}개.";
            NotifyStateChanged();
        }

        /// <summary>
        /// 다음 Stage가 시작되면 획득한 새 조사 페이지를 Journal의 현재 페이지로 자동 선택합니다.
        /// </summary>
        private void HandleStageChanged(MapStageDefinitionSO stage)
        {
            SetSelectedPlacement(null);
            _clueJournal.FollowCurrentStage();
            NotifyStateChanged();
        }
        /// <summary>
        /// Grid 변경을 UI에 반영합니다.
        /// </summary>
        private void HandleGridChanged()
        {
            NotifyStateChanged();
        }

        /// <summary>
        /// Undo/Delete 등으로 선택 대상이 사라진 경우 선택을 안전하게 해제합니다.
        /// </summary>
        private void HandlePlacementsChanged()
        {
            if (HasSelectedPlacement && !_repository.TryGetById(_selectedPlacementId, out _))
                SetSelectedPlacement(null);

            NotifyStateChanged();
        }

        /// <summary>
        /// 시간 변경 이벤트를 UI에 반영합니다.
        /// </summary>
        private void HandleTimeChanged(float timeOfDay)
        {
            NotifyStateChanged();
        }

        /// <summary>
        /// 카탈로그 정의를 UI 표시 전용 데이터로 변환합니다.
        /// </summary>
        private void BuildPlaceableOptions()
        {
            _placeableOptions.Clear();
            IReadOnlyList<MapPlaceableDefinitionSO> definitions = _catalog.Definitions;

            for (int i = 0; i < definitions.Count; i++)
            {
                MapPlaceableDefinitionSO definition = definitions[i];

                if (definition != null)
                    _placeableOptions.Add(new MapPlaceableOptionViewData(definition.Id, definition.DisplayName, definition.Category.ToString()));
            }
        }

        /// <summary>
        /// 선택 Instance ID를 변경하고 3D Presentation에 이벤트로 전달합니다.
        /// </summary>
        private void SetSelectedPlacement(string instanceId)
        {
            _selectedPlacementId = instanceId;
            _eventHub.RaiseSelectionChanged(_selectedPlacementId);
        }

        /// <summary>
        /// 현재 조작 상태를 사용자가 이해하기 쉬운 문자열로 변환합니다.
        /// </summary>
        private string BuildModeLabel()
        {
            if (!IsHoldingObject)
                return "모드: 지도 검토 / 드래그 대기";

            return string.IsNullOrWhiteSpace(_heldSourceInstanceId)
                ? $"모드: 새 배치 드래그 ({GetDefinitionDisplayName(_heldDefinitionId)})"
                : $"모드: 기존 배치 이동 ({GetDefinitionDisplayName(_heldDefinitionId)})";
        }

        /// <summary>
        /// 현재 선택된 배치물의 이름, 좌표, 회전을 표시합니다.
        /// </summary>
        private string BuildSelectedPlacementLabel()
        {
            if (HasSelectedPlacement && _repository.TryGetById(_selectedPlacementId, out MapPlacementRecord placement))
                return $"선택: {GetDefinitionDisplayName(placement.DefinitionId)}  {placement.AnchorCoordinate}  {placement.RotationQuarterTurns * 90}°";

            return "선택: 없음";
        }

        /// <summary>
        /// Snapshot 현재 선택 항목과 전체 개수를 표시합니다.
        /// </summary>
        private string BuildSnapshotLabel()
        {
            int count = _snapshotService.Snapshots.Count;

            if (count == 0 || _selectedSnapshotIndex < 0 || _selectedSnapshotIndex >= count)
                return "Snapshot: 없음 (0/10)";

            MapSnapshotData snapshot = _snapshotService.Snapshots[_selectedSnapshotIndex];
            string kindLabel = snapshot.IsStageClear ? "자동 Stage Clear / 기록 전용" : "수동";
            string stageLabel = snapshot.StageNumber > 0 ? $"Stage {snapshot.StageNumber:00}" : "Legacy";
            return $"Snapshot: {snapshot.DisplayName} ({_selectedSnapshotIndex + 1}/{count})\n[{kindLabel} / {stageLabel}] {snapshot.CreatedAt}";
        }

        /// <summary>
        /// 0~24 float 시간을 HH:MM 표시로 변환합니다.
        /// </summary>
        private string BuildTimeLabel()
        {
            float time = Mathf.Clamp(_timeService.TimeOfDay, 0f, 24f);
            int hour = Mathf.FloorToInt(time) % 24;
            int minute = Mathf.FloorToInt((time - Mathf.Floor(time)) * 60f + 0.5f);

            if (minute >= 60)
            {
                hour = (hour + 1) % 24;
                minute = 0;
            }

            return $"시간 {hour:00}:{minute:00}";
        }

        /// <summary>
        /// 현재 클리어 상태에 맞는 Modal 본문을 구성합니다.
        /// </summary>
        private string BuildStageClearModalMessage()
        {
            if (!_flowService.IsAwaitingContinue || _stageService.CurrentStage == null)
                return string.Empty;

            if (_stageService.HasNextStage)
            {
                return $"{_stageService.CurrentStage.DisplayName}에서 복원한 지도가 모든 단서와 일치합니다.\n\n"
                    + "현재 지도를 클리어 기록으로 보존했습니다. 다음 조사에서도 이 지도는 그대로 이어지며 확정된 부분은 수정할 수 없습니다.";
            }

            return $"{_stageService.CurrentStage.DisplayName}까지 모든 조사 결과가 일치합니다.\n\n"
                + "수집한 증언과 기록을 연결해 구시가지 전체 지도 복원을 완료했습니다.";
        }

        /// <summary>
        /// 정의 ID를 카탈로그의 사용자 표시 이름으로 변환합니다.
        /// </summary>
        private string GetDefinitionDisplayName(string definitionId)
        {
            return _catalog.TryGetDefinition(definitionId, out MapPlaceableDefinitionSO definition)
                ? definition.DisplayName
                : definitionId;
        }

        /// <summary>
        /// View에 현재 ViewModel 상태가 변경되었음을 알립니다.
        /// </summary>
        private void NotifyStateChanged()
        {
            StateChanged?.Invoke();
        }
    }
}
