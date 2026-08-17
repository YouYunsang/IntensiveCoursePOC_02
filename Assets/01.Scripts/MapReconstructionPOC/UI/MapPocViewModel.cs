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
    /// UI에 표시되는 자연어 단서와 검증 하이라이트 상태입니다.
    /// </summary>
    public sealed class MapClueViewData
    {
        public string Id { get; }
        public string DisplayText { get; }
        public string Speaker { get; }
        public string Source { get; }
        public bool IsHighlighted { get; private set; }

        /// <summary>
        /// 단서 UI에 필요한 표시 데이터만 복사합니다.
        /// </summary>
        public MapClueViewData(string id, string displayText, string speaker, string source)
        {
            Id = id;
            DisplayText = displayText;
            Speaker = speaker;
            Source = source;
        }

        /// <summary>
        /// 누락된 정답과 연결된 단서인지에 따라 UI 강조 상태를 변경합니다.
        /// </summary>
        public void SetHighlighted(bool highlighted)
        {
            IsHighlighted = highlighted;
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
        private readonly MapEventHub _eventHub;
        private readonly List<MapPlaceableOptionViewData> _placeableOptions = new List<MapPlaceableOptionViewData>();
        private readonly List<ClueDefinitionSO> _clueDefinitions = new List<ClueDefinitionSO>();
        private readonly List<MapClueViewData> _clueViews = new List<MapClueViewData>();
        private readonly HashSet<string> _missingSolutionIdSet = new HashSet<string>();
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
        public IReadOnlyList<MapClueViewData> Clues => _clueViews;
        public float TimeOfDay => _timeService.TimeOfDay;
        public string StatusMessage => _statusMessage;
        public bool CanUndo => _editService.CanUndo;
        public bool CanRedo => _editService.CanRedo;
        public bool IsHoldingObject => !string.IsNullOrWhiteSpace(_heldDefinitionId);
        public bool HasSelectedPlacement => !string.IsNullOrWhiteSpace(_selectedPlacementId);
        public int SnapshotCount => _snapshotService.Snapshots.Count;
        public bool CanSaveSnapshot => _snapshotService.HasCapacity;
        public bool CanDeleteSelectedSnapshot => _snapshotService.CanDelete(_selectedSnapshotIndex);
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
            _eventHub = eventHub;

            BuildPlaceableOptions();
            RebuildCluesForCurrentStage();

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
            if (!_catalog.TryGetDefinition(definitionId, out _))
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
        /// 배치된 오브젝트가 있는 셀을 좌클릭하면 해당 Instance를 그대로 들어 이동 드래그를 시작합니다.
        /// </summary>
        public bool TryBeginExistingPlacementDrag(Vector2Int coordinate)
        {
            if (!_repository.TryGetAt(coordinate, out MapPlacementRecord placement))
                return false;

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
        /// 우클릭한 Grid 셀의 기존 배치물을 즉시 삭제합니다.
        /// </summary>
        public bool DeletePlacementAt(Vector2Int coordinate)
        {
            if (IsHoldingObject || !_repository.TryGetAt(coordinate, out MapPlacementRecord placement))
                return false;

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
        /// + 마커가 있는 비활성 셀을 클릭하면 해당 좌표 하나만 Grid에 확장합니다.
        /// </summary>
        public bool TryExpandGridAt(Vector2Int coordinate)
        {
            if (!_gridModel.CanAddAdjacentCell(coordinate))
                return false;

            bool succeeded = _editService.TryExpandGrid(coordinate);

            if (succeeded)
            {
                _statusMessage = $"{coordinate} 셀을 확장했습니다.";
                NotifyStateChanged();
            }

            return succeeded;
        }

        /// <summary>
        /// 빈 활성 Cell 클릭을 선택/정보 표시 용도로 처리합니다.
        /// </summary>
        public void InspectGridAt(Vector2Int coordinate)
        {
            if (!_gridModel.Contains(coordinate))
                return;

            if (_repository.TryGetAt(coordinate, out MapPlacementRecord placement))
            {
                SetSelectedPlacement(placement.InstanceId);
                _statusMessage = $"{GetDefinitionDisplayName(placement.DefinitionId)}: 좌클릭 드래그로 이동, 우클릭으로 삭제합니다.";
            }
            else
            {
                SetSelectedPlacement(null);
                _statusMessage = $"빈 셀 {coordinate}. 외곽의 + 표시를 클릭하면 Grid가 확장됩니다.";
            }

            NotifyStateChanged();
        }

        /// <summary>
        /// 가장 최근 지도 편집을 Undo합니다.
        /// </summary>
        public void Undo()
        {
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
            _timeService.SetTime(timeOfDay);
        }

        /// <summary>
        /// 현재 Stage를 검증하고 성공 시 클리어 Snapshot을 보존한 뒤 다음 Stage로 즉시 자동 이동합니다.
        /// 검증 이벤트 처리가 모두 끝난 뒤 Stage를 전환하여 이전 Stage 검증 결과가 새 Stage Presentation에 섞이지 않도록 합니다.
        /// </summary>
        public void ValidateMap()
        {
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

            if (completionResult.AllStagesCompleted)
            {
                _statusMessage = $"{completionResult.CompletedStageName} 해결 완료. 클리어 지도를 Snapshot으로 보존했습니다. 모든 Stage를 완료했습니다.";
                NotifyStateChanged();
                return;
            }

            if (completionResult.AdvancedToNextStage)
            {
                _statusMessage = $"{completionResult.CompletedStageName} 해결 완료. 클리어 지도를 Snapshot으로 보존하고 {completionResult.CurrentStageName}로 이동했습니다.";
                NotifyStateChanged();
            }
        }

        /// <summary>
        /// 현재 테스트 스테이지를 처음 Grid와 빈 지도 상태로 다시 시작합니다.
        /// </summary>
        public void ResetStage()
        {
            CancelHeldObjectWithoutMessage();

            if (_stageService.ResetCurrentStage())
            {
                _statusMessage = $"{_stageService.CurrentStage.DisplayName}를 초기화했습니다.";
                NotifyStateChanged();
            }
        }

        /// <summary>
        /// 현재 Grid, 배치, 시간을 편집 가능한 지도 Snapshot으로 저장합니다.
        /// </summary>
        public void SaveSnapshot()
        {
            List<MapPlacementRecord> placements = _repository.CreateSnapshot();
            List<Vector2Int> activeCells = _gridModel.CreateActiveCellSnapshot();
            bool succeeded = _snapshotService.TryCapture(activeCells, _timeService.TimeOfDay, placements, out MapSnapshotData snapshot);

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
        /// 선택된 Snapshot을 Grid와 Placement 데이터로 복원합니다.
        /// </summary>
        public void LoadSelectedSnapshot()
        {
            CancelHeldObjectWithoutMessage();

            if (!_snapshotService.TryGetSnapshot(_selectedSnapshotIndex, out MapSnapshotData snapshot))
            {
                _statusMessage = "불러올 Snapshot이 없습니다.";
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
        /// 검증 결과에서 누락된 모든 Solution과 연결된 현재 Stage 단서를 동시에 붉게 강조합니다.
        /// </summary>
        private void HandleValidationCompleted(MapValidationResult result)
        {
            _missingSolutionIdSet.Clear();

            for (int i = 0; i < result.MissingSolutionIds.Count; i++)
                _missingSolutionIdSet.Add(result.MissingSolutionIds[i]);

            for (int clueIndex = 0; clueIndex < _clueDefinitions.Count; clueIndex++)
            {
                ClueDefinitionSO clue = _clueDefinitions[clueIndex];
                bool highlighted = false;

                for (int relationIndex = 0; relationIndex < clue.RelatedSolutionIds.Count; relationIndex++)
                {
                    if (_missingSolutionIdSet.Contains(clue.RelatedSolutionIds[relationIndex]))
                    {
                        highlighted = true;
                        break;
                    }
                }

                _clueViews[clueIndex].SetHighlighted(highlighted);
            }

            _statusMessage = result.IsSuccess
                ? $"{_stageService.CurrentStage.DisplayName} 해결 완료: 모든 종류, 좌표, 회전이 정답과 일치합니다."
                : $"검증 실패: 잘못 배치 {result.InvalidPlacementIds.Count}개 / 누락 {result.MissingSolutionIds.Count}개.";
            NotifyStateChanged();
        }

        /// <summary>
        /// Stage가 바뀌면 단서 표시 데이터를 새 문제 기준으로 완전히 교체합니다.
        /// </summary>
        private void HandleStageChanged(MapStageDefinitionSO stage)
        {
            SetSelectedPlacement(null);
            RebuildCluesForCurrentStage();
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
        /// 현재 Stage SO의 자연어 단서를 UI 표시 전용 데이터로 복사합니다.
        /// </summary>
        private void RebuildCluesForCurrentStage()
        {
            _clueDefinitions.Clear();
            _clueViews.Clear();
            MapStageDefinitionSO stage = _stageService.CurrentStage;

            if (stage == null)
                return;

            for (int i = 0; i < stage.Clues.Count; i++)
            {
                ClueDefinitionSO clue = stage.Clues[i];

                if (clue == null)
                    continue;

                _clueDefinitions.Add(clue);
                _clueViews.Add(new MapClueViewData(clue.Id, clue.DisplayText, clue.Speaker, clue.Source));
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
            string kindLabel = snapshot.IsStageClear ? "자동 Stage Clear" : "수동";
            return $"Snapshot: {snapshot.DisplayName} ({_selectedSnapshotIndex + 1}/{count})\n[{kindLabel}] {snapshot.CreatedAt}";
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
