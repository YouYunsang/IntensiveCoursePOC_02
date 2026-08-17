using System;
using System.Collections.Generic;
using UnityEngine;

namespace MapReconstruction.Poc
{
    /// <summary>
    /// UI가 ScriptableObject나 Repository를 직접 해석하지 않도록 필요한 배치 선택 정보만 노출합니다.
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
    /// 지도 제작 Domain과 Runtime UI 사이를 중재하는 MV 구조의 ViewModel입니다.
    /// </summary>
    public sealed class MapPocViewModel : IDisposable
    {
        private readonly MapGridModel _gridModel;
        private readonly MapPlacementRepository _repository;
        private readonly MapPlaceableCatalogSO _catalog;
        private readonly List<ClueDefinitionSO> _clueDefinitions = new List<ClueDefinitionSO>();
        private readonly MapEditService _editService;
        private readonly MapValidationService _validationService;
        private readonly MapSnapshotService _snapshotService;
        private readonly MapTimeService _timeService;
        private readonly MapEventHub _eventHub;
        private readonly List<MapPlaceableOptionViewData> _placeableOptions = new List<MapPlaceableOptionViewData>();
        private readonly List<MapClueViewData> _clueViews = new List<MapClueViewData>();
        private readonly HashSet<string> _missingSolutionIdSet = new HashSet<string>();

        private MapInteractionMode _interactionMode = MapInteractionMode.Inspect;
        private string _selectedDefinitionId;
        private string _selectedPlacementId;
        private Vector2Int? _selectedGridCoordinate;
        private int _placementRotation;
        private int _selectedSnapshotIndex = -1;
        private string _statusMessage = "배치물을 선택하거나 단서를 검토하세요.";

        public event Action StateChanged;

        public IReadOnlyList<MapPlaceableOptionViewData> PlaceableOptions => _placeableOptions;
        public IReadOnlyList<MapClueViewData> Clues => _clueViews;
        public MapInteractionMode InteractionMode => _interactionMode;
        public float TimeOfDay => _timeService.TimeOfDay;
        public string StatusMessage => _statusMessage;
        public bool CanUndo => _editService.CanUndo;
        public bool CanRedo => _editService.CanRedo;
        public bool HasSelectedPlacement => !string.IsNullOrWhiteSpace(_selectedPlacementId);
        public int SnapshotCount => _snapshotService.Snapshots.Count;
        public bool CanSaveSnapshot => _snapshotService.HasCapacity;
        public MapGridBounds GridBounds => _gridModel.Bounds;
        public int ActiveGridCellCount => _gridModel.ActiveCellCount;

        public string ModeLabel => BuildModeLabel();
        public string RotationLabel => $"배치 회전: {MapFootprintUtility.NormalizeRotation(_placementRotation) * 90}°";
        public string SelectedPlacementLabel => BuildSelectedPlacementLabel();
        public string SnapshotLabel => BuildSnapshotLabel();
        public string TimeLabel => BuildTimeLabel();

        /// <summary>
        /// Domain/Application Service를 주입하고 UI 표시 데이터를 한 번 구성합니다.
        /// </summary>
        public MapPocViewModel(
            MapGridModel gridModel,
            MapPlacementRepository repository,
            MapPlaceableCatalogSO catalog,
            IReadOnlyList<ClueDefinitionSO> clueDefinitions,
            MapEditService editService,
            MapValidationService validationService,
            MapSnapshotService snapshotService,
            MapTimeService timeService,
            MapEventHub eventHub)
        {
            _gridModel = gridModel;
            _repository = repository;
            _catalog = catalog;

            if (clueDefinitions != null)
            {
                for (int i = 0; i < clueDefinitions.Count; i++)
                {
                    if (clueDefinitions[i] != null)
                        _clueDefinitions.Add(clueDefinitions[i]);
                }
            }

            _editService = editService;
            _validationService = validationService;
            _snapshotService = snapshotService;
            _timeService = timeService;
            _eventHub = eventHub;

            BuildPlaceableOptions();
            BuildClueViews();

            if (_snapshotService.Snapshots.Count > 0)
                _selectedSnapshotIndex = 0;

            _eventHub.GridChanged += HandleGridChanged;
            _eventHub.PlacementsChanged += HandlePlacementsChanged;
            _eventHub.TimeChanged += HandleTimeChanged;
            _eventHub.ValidationCompleted += HandleValidationCompleted;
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
        }

        /// <summary>
        /// UI의 배치물 버튼을 눌렀을 때 반복 배치 가능한 Place 상태로 전환합니다.
        /// </summary>
        public void SelectPlaceable(string definitionId)
        {
            if (!_catalog.TryGetDefinition(definitionId, out _))
                return;

            _selectedDefinitionId = definitionId;
            _placementRotation = 0;
            _interactionMode = MapInteractionMode.Place;
            _statusMessage = "빈 Grid 셀을 클릭해 배치하세요. R 또는 회전 버튼으로 90° 회전할 수 있습니다.";
            NotifyStateChanged();
        }

        /// <summary>
        /// 3D Grid 클릭을 현재 상호작용 상태에 따라 선택, 배치, 이동으로 해석합니다.
        /// </summary>
        public void HandleGridClick(Vector2Int coordinate)
        {
            switch (_interactionMode)
            {
                case MapInteractionMode.Place:
                    HandlePlaceClick(coordinate);
                    break;
                case MapInteractionMode.Move:
                    HandleMoveClick(coordinate);
                    break;
                default:
                    HandleInspectClick(coordinate);
                    break;
            }
        }

        /// <summary>
        /// Place 상태에서는 배치 방향을, Inspect 상태에서는 선택된 오브젝트 자체를 90° 회전합니다.
        /// </summary>
        public void Rotate()
        {
            if (_interactionMode == MapInteractionMode.Place)
            {
                if (!_catalog.TryGetDefinition(_selectedDefinitionId, out MapPlaceableDefinitionSO placeDefinition) || !placeDefinition.CanRotate)
                {
                    _statusMessage = "현재 배치물은 회전이 필요하지 않은 타입입니다.";
                    NotifyStateChanged();
                    return;
                }

                _placementRotation = MapFootprintUtility.NormalizeRotation(_placementRotation + 1);
                _statusMessage = $"새 배치 방향을 {_placementRotation * 90}°로 변경했습니다.";
                NotifyStateChanged();
                return;
            }

            if (!HasSelectedPlacement)
            {
                _statusMessage = "먼저 회전할 배치물을 선택하세요.";
                NotifyStateChanged();
                return;
            }

            if (!_repository.TryGetById(_selectedPlacementId, out MapPlacementRecord selectedPlacement)
                || !_catalog.TryGetDefinition(selectedPlacement.DefinitionId, out MapPlaceableDefinitionSO selectedDefinition)
                || !selectedDefinition.CanRotate)
            {
                _statusMessage = "현재 선택한 배치물은 회전이 필요하지 않은 타입입니다.";
                NotifyStateChanged();
                return;
            }

            bool succeeded = _editService.TryRotateClockwise(_selectedPlacementId);
            _statusMessage = succeeded ? "선택한 배치물을 90° 회전했습니다." : "회전하면 다른 셀과 겹치거나 Grid 밖으로 나갑니다.";
            NotifyStateChanged();
        }

        /// <summary>
        /// 선택한 배치물의 다음 Grid 클릭을 이동 목적지로 해석하도록 Move 상태에 진입합니다.
        /// </summary>
        public void BeginMove()
        {
            if (!HasSelectedPlacement)
            {
                _statusMessage = "먼저 이동할 배치물을 선택하세요.";
                NotifyStateChanged();
                return;
            }

            _interactionMode = MapInteractionMode.Move;
            _statusMessage = "이동할 새 Anchor 셀을 클릭하세요. Esc로 취소할 수 있습니다.";
            NotifyStateChanged();
        }

        /// <summary>
        /// 현재 선택된 배치물을 삭제하고 선택 상태를 해제합니다.
        /// </summary>
        public void DeleteSelected()
        {
            if (!HasSelectedPlacement)
            {
                _statusMessage = "삭제할 배치물을 먼저 선택하세요.";
                NotifyStateChanged();
                return;
            }

            bool succeeded = _editService.TryRemove(_selectedPlacementId);

            if (succeeded)
            {
                SetSelectedPlacement(null);
                _interactionMode = MapInteractionMode.Inspect;
                _statusMessage = "배치물을 삭제했습니다.";
            }
            else
            {
                _statusMessage = "배치물을 삭제하지 못했습니다.";
            }

            NotifyStateChanged();
        }

        /// <summary>
        /// 현재 Place/Move 상태를 취소하고 Inspect 상태로 돌아갑니다.
        /// </summary>
        public void CancelInteraction()
        {
            _interactionMode = MapInteractionMode.Inspect;
            _selectedDefinitionId = null;
            _placementRotation = 0;
            _statusMessage = "편집 도구를 취소했습니다.";
            NotifyStateChanged();
        }

        /// <summary>
        /// 가장 최근 배치 편집을 Undo합니다.
        /// </summary>
        public void Undo()
        {
            bool succeeded = _editService.TryUndo();
            _statusMessage = succeeded ? "이전 편집 상태로 되돌렸습니다." : "Undo할 편집이 없습니다.";
            NotifyStateChanged();
        }

        /// <summary>
        /// 가장 최근에 Undo한 배치 편집을 Redo합니다.
        /// </summary>
        public void Redo()
        {
            bool succeeded = _editService.TryRedo();
            _statusMessage = succeeded ? "편집을 다시 적용했습니다." : "Redo할 편집이 없습니다.";
            NotifyStateChanged();
        }

        /// <summary>
        /// 선택된 활성 Cell을 기준으로 지정 방위의 인접 Cell 하나만 확장합니다.
        /// </summary>
        public void ExpandGrid(GridDirection direction)
        {
            if (!_selectedGridCoordinate.HasValue || !_gridModel.Contains(_selectedGridCoordinate.Value))
            {
                _statusMessage = "먼저 확장의 기준이 될 활성 Grid 셀을 클릭하세요.";
                NotifyStateChanged();
                return;
            }

            Vector2Int targetCoordinate = _selectedGridCoordinate.Value + MapFootprintUtility.DirectionToVector(direction);

            if (_gridModel.Contains(targetCoordinate))
            {
                _statusMessage = $"{targetCoordinate} 셀은 이미 활성화되어 있습니다.";
                NotifyStateChanged();
                return;
            }

            bool succeeded = _editService.TryExpandGrid(targetCoordinate);

            if (succeeded)
            {
                _selectedGridCoordinate = targetCoordinate;
                _interactionMode = MapInteractionMode.Inspect;
                _selectedDefinitionId = null;
                _placementRotation = 0;
                SetSelectedPlacement(null);
                _statusMessage = $"{direction} 방향의 {targetCoordinate} 셀 하나를 확장했습니다. 같은 버튼을 누르면 연속 확장할 수 있습니다.";
            }
            else
            {
                _statusMessage = "해당 셀을 확장할 수 없습니다. 50x50 논리 범위 또는 인접 관계를 확인하세요.";
            }

            NotifyStateChanged();
        }

        /// <summary>
        /// 0~24시간 Slider 값을 시간 Domain에 전달합니다.
        /// </summary>
        public void SetTime(float timeOfDay)
        {
            _timeService.SetTime(timeOfDay);
        }

        /// <summary>
        /// 현재 지도를 절대 정답과 검증하고 모든 오류를 한 번에 Presentation/UI에 전달합니다.
        /// </summary>
        public void ValidateMap()
        {
            MapValidationResult result = _validationService.Validate();
            _eventHub.RaiseValidationCompleted(result);
        }

        /// <summary>
        /// 현재 Grid, 배치, 시간을 편집 가능한 지도 Snapshot으로 저장합니다.
        /// </summary>
        public void SaveSnapshot()
        {
            List<MapPlacementRecord> placements = _repository.CreateSnapshot();
            List<Vector2Int> activeCells = _gridModel.CreateActiveCellSnapshot();
            bool succeeded = _snapshotService.TryCapture(
                activeCells,
                _timeService.TimeOfDay,
                placements,
                out MapSnapshotData snapshot);

            if (succeeded)
            {
                _selectedSnapshotIndex = _snapshotService.Snapshots.Count - 1;
                _statusMessage = $"{snapshot.DisplayName}을 저장했습니다. 프로젝트 재실행 후에도 Snapshot은 유지됩니다.";
            }
            else
            {
                _statusMessage = "지도 Snapshot은 최대 10개입니다. 기존 Snapshot을 삭제한 뒤 다시 저장하세요.";
            }

            NotifyStateChanged();
        }

        /// <summary>
        /// Snapshot 선택을 이전 항목으로 순환 이동합니다.
        /// </summary>
        public void SelectPreviousSnapshot()
        {
            int count = _snapshotService.Snapshots.Count;

            if (count == 0)
            {
                _selectedSnapshotIndex = -1;
                NotifyStateChanged();
                return;
            }

            _selectedSnapshotIndex = _selectedSnapshotIndex <= 0 ? count - 1 : _selectedSnapshotIndex - 1;
            NotifyStateChanged();
        }

        /// <summary>
        /// Snapshot 선택을 다음 항목으로 순환 이동합니다.
        /// </summary>
        public void SelectNextSnapshot()
        {
            int count = _snapshotService.Snapshots.Count;

            if (count == 0)
            {
                _selectedSnapshotIndex = -1;
                NotifyStateChanged();
                return;
            }

            _selectedSnapshotIndex = _selectedSnapshotIndex < 0 || _selectedSnapshotIndex >= count - 1
                ? 0
                : _selectedSnapshotIndex + 1;
            NotifyStateChanged();
        }

        /// <summary>
        /// 선택된 Snapshot을 Grid와 Placement 데이터로 복원해 즉시 다시 편집할 수 있게 합니다.
        /// </summary>
        public void LoadSelectedSnapshot()
        {
            if (!_snapshotService.TryGetSnapshot(_selectedSnapshotIndex, out MapSnapshotData snapshot))
            {
                _statusMessage = "불러올 Snapshot이 없습니다.";
                NotifyStateChanged();
                return;
            }

            List<Vector2Int> previousActiveCells = _gridModel.CreateActiveCellSnapshot();
            List<MapPlacementRecord> previousPlacements = _repository.CreateSnapshot();

            if (!_gridModel.TrySetActiveCells(snapshot.ActiveCells))
            {
                _statusMessage = "Snapshot의 활성 Grid Cell 데이터가 현재 POC 규칙에 맞지 않습니다.";
                NotifyStateChanged();
                return;
            }

            if (!_repository.TryReplaceAll(snapshot.Placements))
            {
                _gridModel.TrySetActiveCells(previousActiveCells);
                _repository.TryReplaceAll(previousPlacements);
                _statusMessage = "Snapshot의 배치 데이터를 복원하지 못했습니다.";
                NotifyStateChanged();
                return;
            }

            _editService.ClearHistory();
            _timeService.SetTime(snapshot.TimeOfDay);
            _interactionMode = MapInteractionMode.Inspect;
            _selectedDefinitionId = null;
            _selectedGridCoordinate = null;
            _placementRotation = 0;
            SetSelectedPlacement(null);
            _eventHub.RaiseGridChanged();
            _eventHub.RaisePlacementsChanged();
            _statusMessage = $"{snapshot.DisplayName}을 불러왔습니다. 모든 배치는 계속 편집할 수 있습니다.";
            NotifyStateChanged();
        }

        /// <summary>
        /// 선택된 Snapshot을 영구 목록에서 삭제합니다.
        /// </summary>
        public void DeleteSelectedSnapshot()
        {
            bool succeeded = _snapshotService.TryDelete(_selectedSnapshotIndex);

            if (!succeeded)
            {
                _statusMessage = "삭제할 Snapshot이 없습니다.";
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
        /// Place 상태의 Grid 클릭을 실제 새 배치 Command로 변환합니다.
        /// </summary>
        private void HandlePlaceClick(Vector2Int coordinate)
        {
            if (string.IsNullOrWhiteSpace(_selectedDefinitionId))
            {
                _statusMessage = "배치할 종류를 먼저 선택하세요.";
                NotifyStateChanged();
                return;
            }

            bool hasExistingPlacement = _repository.TryGetAt(coordinate, out MapPlacementRecord existingPlacement);
            bool succeeded;
            string instanceId;

            if (hasExistingPlacement)
            {
                succeeded = _editService.TryReplace(
                    existingPlacement.InstanceId,
                    _selectedDefinitionId,
                    coordinate,
                    _placementRotation,
                    out instanceId);
            }
            else
            {
                succeeded = _editService.TryPlace(_selectedDefinitionId, coordinate, _placementRotation, out instanceId);
            }

            if (succeeded)
            {
                _selectedGridCoordinate = coordinate;
                SetSelectedPlacement(instanceId);
                _statusMessage = hasExistingPlacement
                    ? $"{coordinate}의 기존 배치물을 새 배치물로 교체했습니다."
                    : $"{coordinate}에 배치했습니다. 같은 종류를 계속 배치할 수 있습니다.";
            }
            else
            {
                _statusMessage = hasExistingPlacement
                    ? "교체할 수 없습니다. 새 Footprint가 다른 배치와 겹치거나 Grid 밖으로 나갑니다."
                    : "배치할 수 없습니다. 활성 Grid 밖이거나 다른 오브젝트와 겹칩니다.";
            }

            NotifyStateChanged();
        }

        /// <summary>
        /// Move 상태의 Grid 클릭을 선택된 배치물 이동 Command로 변환합니다.
        /// </summary>
        private void HandleMoveClick(Vector2Int coordinate)
        {
            if (!HasSelectedPlacement)
            {
                _interactionMode = MapInteractionMode.Inspect;
                _statusMessage = "이동 대상이 없어 Move 상태를 종료했습니다.";
                NotifyStateChanged();
                return;
            }

            bool succeeded = _editService.TryMove(_selectedPlacementId, coordinate);

            if (succeeded)
            {
                _selectedGridCoordinate = coordinate;
                _interactionMode = MapInteractionMode.Inspect;
                _statusMessage = $"배치물을 {coordinate}로 이동했습니다.";
            }
            else
            {
                _statusMessage = "해당 위치로 이동할 수 없습니다. 다른 위치를 선택하거나 Esc로 취소하세요.";
            }

            NotifyStateChanged();
        }

        /// <summary>
        /// Inspect 상태에서 클릭한 셀의 배치물을 선택하거나 빈 셀이면 선택을 해제합니다.
        /// </summary>
        private void HandleInspectClick(Vector2Int coordinate)
        {
            if (!_gridModel.Contains(coordinate))
            {
                _selectedGridCoordinate = null;
                SetSelectedPlacement(null);
                _statusMessage = "현재 활성화되지 않은 Grid 영역입니다.";
                NotifyStateChanged();
                return;
            }

            _selectedGridCoordinate = coordinate;

            if (_repository.TryGetAt(coordinate, out MapPlacementRecord placement))
            {
                SetSelectedPlacement(placement.InstanceId);
                _statusMessage = $"{GetDefinitionDisplayName(placement.DefinitionId)}을 선택했습니다. 이 셀을 기준으로 Grid를 한 칸 확장할 수도 있습니다.";
            }
            else
            {
                SetSelectedPlacement(null);
                _statusMessage = $"빈 Grid 셀 {coordinate}을 선택했습니다. N/E/S/W 버튼으로 인접 Cell 하나를 확장할 수 있습니다.";
            }

            NotifyStateChanged();
        }

        /// <summary>
        /// 검증 결과에서 누락된 모든 Solution과 연결된 단서를 동시에 붉게 강조합니다.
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

            if (result.IsSuccess)
            {
                _statusMessage = "지도 제작 완료: 모든 배치의 종류, 좌표, 회전이 정답과 일치합니다.";
            }
            else
            {
                _statusMessage = $"검증 실패: 잘못 배치 {result.InvalidPlacementIds.Count}개 / 누락 {result.MissingSolutionIds.Count}개. 누락과 관련된 단서를 확인하세요.";
            }

            NotifyStateChanged();
        }

        /// <summary>
        /// Grid 확장 이벤트가 들어오면 크기 표시를 갱신합니다.
        /// </summary>
        private void HandleGridChanged()
        {
            if (_selectedGridCoordinate.HasValue && !_gridModel.Contains(_selectedGridCoordinate.Value))
                _selectedGridCoordinate = null;

            NotifyStateChanged();
        }

        /// <summary>
        /// Undo/Delete 등으로 선택 대상이 사라진 경우 선택을 안전하게 해제하고 UI를 갱신합니다.
        /// </summary>
        private void HandlePlacementsChanged()
        {
            if (HasSelectedPlacement && !_repository.TryGetById(_selectedPlacementId, out _))
                SetSelectedPlacement(null);

            NotifyStateChanged();
        }

        /// <summary>
        /// 시간 변경 이벤트가 들어오면 시간 표시 문자열과 Slider를 갱신합니다.
        /// </summary>
        private void HandleTimeChanged(float timeOfDay)
        {
            NotifyStateChanged();
        }

        /// <summary>
        /// 카탈로그 정의를 UI가 직접 SO를 읽지 않아도 되는 표시 데이터로 변환합니다.
        /// </summary>
        private void BuildPlaceableOptions()
        {
            _placeableOptions.Clear();
            IReadOnlyList<MapPlaceableDefinitionSO> definitions = _catalog.Definitions;

            for (int i = 0; i < definitions.Count; i++)
            {
                MapPlaceableDefinitionSO definition = definitions[i];

                if (definition == null)
                    continue;

                _placeableOptions.Add(new MapPlaceableOptionViewData(
                    definition.Id,
                    definition.DisplayName,
                    definition.Category.ToString()));
            }
        }

        /// <summary>
        /// 자연어 단서 SO를 UI 표시 전용 데이터로 한 번 복사합니다.
        /// </summary>
        private void BuildClueViews()
        {
            _clueViews.Clear();

            for (int i = 0; i < _clueDefinitions.Count; i++)
            {
                ClueDefinitionSO clue = _clueDefinitions[i];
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
        /// 현재 상호작용 상태를 사용자가 이해하기 쉬운 한국어 문자열로 변환합니다.
        /// </summary>
        private string BuildModeLabel()
        {
            switch (_interactionMode)
            {
                case MapInteractionMode.Place:
                    return $"모드: 배치 ({GetDefinitionDisplayName(_selectedDefinitionId)})";
                case MapInteractionMode.Move:
                    return "모드: 이동 목적지 선택";
                default:
                    return "모드: 선택/검토";
            }
        }

        /// <summary>
        /// 현재 선택된 배치물의 이름, 좌표, 회전 정보를 문자열로 만듭니다.
        /// </summary>
        private string BuildSelectedPlacementLabel()
        {
            if (HasSelectedPlacement && _repository.TryGetById(_selectedPlacementId, out MapPlacementRecord placement))
                return $"선택: {GetDefinitionDisplayName(placement.DefinitionId)}  {placement.AnchorCoordinate}  {placement.RotationQuarterTurns * 90}°";

            if (_selectedGridCoordinate.HasValue)
                return $"선택 셀: {_selectedGridCoordinate.Value}  (배치 없음)";

            return "선택: 없음";
        }

        /// <summary>
        /// Snapshot 현재 선택 항목과 전체 개수를 표시할 문자열을 만듭니다.
        /// </summary>
        private string BuildSnapshotLabel()
        {
            int count = _snapshotService.Snapshots.Count;

            if (count == 0 || _selectedSnapshotIndex < 0 || _selectedSnapshotIndex >= count)
                return "Snapshot: 없음 (0/10)";

            MapSnapshotData snapshot = _snapshotService.Snapshots[_selectedSnapshotIndex];
            return $"Snapshot: {snapshot.DisplayName} ({_selectedSnapshotIndex + 1}/{count})\n{snapshot.CreatedAt}";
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
