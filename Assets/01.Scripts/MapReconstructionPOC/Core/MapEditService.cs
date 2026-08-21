using System.Collections.Generic;
using UnityEngine;

namespace MapReconstruction.Poc
{
    /// <summary>
    /// 배치, 드래그 이동, 회전, 삭제, 자동 밀어내기를 Command History와 함께 조율합니다.
    /// </summary>
    public sealed class MapEditService
    {
        private readonly MapGridModel _gridModel;
        private readonly MapPlacementRepository _repository;
        private readonly MapPlaceableCatalogSO _catalog;
        private readonly MapCommandHistory _history;
        private readonly MapEventHub _eventHub;
        private readonly MapStageBaselineService _baselineService;
        private readonly List<string> _blockingIds = new List<string>(8);
        private readonly List<Vector2Int> _blockedCoordinates = new List<Vector2Int>(16);
        private readonly List<Vector2Int> _targetCoordinates = new List<Vector2Int>(16);
        private readonly List<string> _ignoredDisplacementIds = new List<string>(8);
        private readonly List<Vector2Int> _reservedDisplacementCoordinates = new List<Vector2Int>(32);
        private readonly List<Vector2Int> _candidateFootprint = new List<Vector2Int>(16);
        private readonly List<MapPlacementRecord> _displacedPlacements = new List<MapPlacementRecord>(8);
        private readonly List<Vector2Int> _displacedAnchors = new List<Vector2Int>(8);

        public bool CanUndo => _history.CanUndo;
        public bool CanRedo => _history.CanRedo;

        /// <summary>
        /// 이전 Stage 클리어 지도에 포함된 확정 배치인지 검사합니다.
        /// </summary>
        public bool IsPlacementLocked(string instanceId)
        {
            return _repository.TryGetById(instanceId, out MapPlacementRecord placement)
                && _baselineService.IsPlacementLocked(placement);
        }

        /// <summary>
        /// Grid, 저장소, 카탈로그, History, 이벤트 허브를 주입받습니다.
        /// </summary>
        public MapEditService(
            MapGridModel gridModel,
            MapPlacementRepository repository,
            MapPlaceableCatalogSO catalog,
            MapCommandHistory history,
            MapEventHub eventHub,
            MapStageBaselineService baselineService)
        {
            _gridModel = gridModel;
            _repository = repository;
            _catalog = catalog;
            _history = history;
            _eventHub = eventHub;
            _baselineService = baselineService;
        }

        /// <summary>
        /// 선택한 정의를 지정 좌표와 회전으로 새로 배치합니다.
        /// </summary>
        public bool TryPlace(string definitionId, Vector2Int anchorCoordinate, int rotationQuarterTurns, out string instanceId)
        {
            MapPlacementRecord placement = new MapPlacementRecord(definitionId, anchorCoordinate, rotationQuarterTurns);
            PlaceMapCommand command = new PlaceMapCommand(_repository, placement);
            bool succeeded = _history.TryExecute(command);
            instanceId = succeeded ? placement.InstanceId : null;

            if (succeeded)
                _eventHub.RaisePlacementsChanged();

            return succeeded;
        }

        /// <summary>
        /// 새 배치 프리뷰가 현재 Grid와 점유 규칙을 만족하는지 계산합니다.
        /// </summary>
        public bool CanPlace(string definitionId, Vector2Int anchorCoordinate, int rotationQuarterTurns)
        {
            return _repository.CanPlace(definitionId, anchorCoordinate, rotationQuarterTurns);
        }

        /// <summary>
        /// 기존 배치물의 목표 Pose가 직접 이동 또는 충돌 배치물 자동 재배치로 처리 가능한지 검사합니다.
        /// </summary>
        public bool CanMoveWithDisplacement(string instanceId, Vector2Int targetAnchor, int targetRotation)
        {
            if (!_repository.TryGetById(instanceId, out MapPlacementRecord movingPlacement)
                || _baselineService.IsPlacementLocked(movingPlacement)
                || !PrepareTargetCoordinates(movingPlacement, targetAnchor, targetRotation))
                return false;

            CollectBlockingPlacements(movingPlacement, targetAnchor, targetRotation);

            if (_blockedCoordinates.Count == 0)
                return true;

            if (_blockingIds.Count == 0)
                return false;

            return TryBuildDisplacementPlan(movingPlacement, out _, out _);
        }

        /// <summary>
        /// 기존 배치물을 목표 Pose로 이동하고, 겹치는 배치물들은 가능한 가장 가까운 빈 공간으로 원자적으로 재배치합니다.
        /// </summary>
        public bool TryMoveWithDisplacement(string instanceId, Vector2Int targetAnchor, int targetRotation)
        {
            if (!_repository.TryGetById(instanceId, out MapPlacementRecord movingPlacement)
                || _baselineService.IsPlacementLocked(movingPlacement)
                || !PrepareTargetCoordinates(movingPlacement, targetAnchor, targetRotation))
                return false;

            CollectBlockingPlacements(movingPlacement, targetAnchor, targetRotation);
            IMapEditCommand command;

            if (_blockedCoordinates.Count == 0)
            {
                command = new SetMapPoseCommand(
                    _repository,
                    instanceId,
                    movingPlacement.AnchorCoordinate,
                    movingPlacement.RotationQuarterTurns,
                    targetAnchor,
                    targetRotation,
                    "드래그 이동");
            }
            else
            {
                if (_blockingIds.Count == 0
                    || !TryBuildDisplacementPlan(movingPlacement, out IReadOnlyList<MapPlacementRecord> displacedPlacements, out IReadOnlyList<Vector2Int> displacedAnchors))
                    return false;

                command = new MoveWithDisplacementsMapCommand(
                    _repository,
                    movingPlacement,
                    targetAnchor,
                    targetRotation,
                    displacedPlacements,
                    displacedAnchors);
            }

            bool succeeded = _history.TryExecute(command);

            if (succeeded)
                _eventHub.RaisePlacementsChanged();

            return succeeded;
        }

        /// <summary>
        /// 기존 배치물을 시계 방향 90도 회전합니다.
        /// </summary>
        public bool TryRotateClockwise(string instanceId)
        {
            if (!_repository.TryGetById(instanceId, out MapPlacementRecord placement))
                return false;

            return TryMoveWithDisplacement(
                instanceId,
                placement.AnchorCoordinate,
                MapFootprintUtility.NormalizeRotation(placement.RotationQuarterTurns + 1));
        }

        /// <summary>
        /// 선택된 배치물을 지도에서 삭제합니다.
        /// </summary>
        public bool TryRemove(string instanceId)
        {
            if (!_repository.TryGetById(instanceId, out MapPlacementRecord placement)
                || _baselineService.IsPlacementLocked(placement))
                return false;

            RemoveMapCommand command = new RemoveMapCommand(_repository, placement);
            bool succeeded = _history.TryExecute(command);

            if (succeeded)
                _eventHub.RaisePlacementsChanged();

            return succeeded;
        }

        /// <summary>
        /// 현재 지도에 인접한 Cell 하나를 활성화하고 History에 기록합니다.
        /// </summary>
        public bool TryExpandGrid(Vector2Int targetCoordinate)
        {
            ExpandMapGridCommand command = new ExpandMapGridCommand(_gridModel, targetCoordinate);
            bool succeeded = _history.TryExecute(command);

            if (succeeded)
                _eventHub.RaiseGridChanged();

            return succeeded;
        }

        /// <summary>
        /// 현재 Stage에서 추가한 비어 있는 외곽 Cell만 제거하고 History에 기록합니다.
        /// 이전 Stage 확정 Cell, 점유 Cell, 연결을 끊는 Cell은 제거하지 않습니다.
        /// </summary>
        public bool TryRemoveGridCell(Vector2Int coordinate)
        {
            if (_baselineService.IsCellLocked(coordinate)
                || _repository.TryGetAt(coordinate, out _)
                || !_gridModel.CanRemoveEdgeCell(coordinate))
            {
                return false;
            }

            RemoveMapGridCellCommand command = new RemoveMapGridCellCommand(_gridModel, coordinate);
            bool succeeded = _history.TryExecute(command);

            if (succeeded)
                _eventHub.RaiseGridChanged();

            return succeeded;
        }

        /// <summary>
        /// 가장 최근 지도 편집 명령을 Undo합니다.
        /// </summary>
        public bool TryUndo()
        {
            bool succeeded = _history.TryUndo(out MapEditChangeKind changeKind);

            if (succeeded)
                RaiseChangeEvents(changeKind);

            return succeeded;
        }

        /// <summary>
        /// 가장 최근에 Undo한 지도 편집 명령을 Redo합니다.
        /// </summary>
        public bool TryRedo()
        {
            bool succeeded = _history.TryRedo(out MapEditChangeKind changeKind);

            if (succeeded)
                RaiseChangeEvents(changeKind);

            return succeeded;
        }

        /// <summary>
        /// Snapshot 또는 스테이지 전환 이후 이전 편집 History를 초기화합니다.
        /// </summary>
        public void ClearHistory()
        {
            _history.Clear();
        }

        /// <summary>
        /// 이동 대상의 목표 Footprint를 계산하고 모든 Cell이 활성 Grid 안인지 확인합니다.
        /// </summary>
        private bool PrepareTargetCoordinates(MapPlacementRecord movingPlacement, Vector2Int targetAnchor, int targetRotation)
        {
            if (!_catalog.TryGetDefinition(movingPlacement.DefinitionId, out MapPlaceableDefinitionSO movingDefinition))
                return false;

            MapFootprintUtility.GetOccupiedCoordinates(movingDefinition, targetAnchor, targetRotation, _targetCoordinates);

            if (_targetCoordinates.Count == 0)
                return false;

            for (int i = 0; i < _targetCoordinates.Count; i++)
            {
                if (!_gridModel.Contains(_targetCoordinates[i]))
                    return false;
            }

            return true;
        }

        /// <summary>
        /// 이동 대상의 목표 Footprint와 겹치는 기존 Instance와 충돌 Cell을 수집합니다.
        /// </summary>
        private void CollectBlockingPlacements(MapPlacementRecord movingPlacement, Vector2Int targetAnchor, int targetRotation)
        {
            _repository.GetBlockingPlacements(
                movingPlacement.DefinitionId,
                targetAnchor,
                targetRotation,
                movingPlacement.InstanceId,
                _blockingIds,
                _blockedCoordinates);
        }

        /// <summary>
        /// 모든 충돌 배치물을 목표 Footprint 밖의 빈 공간으로 옮길 결정론적 재배치 계획을 만듭니다.
        /// </summary>
        private bool TryBuildDisplacementPlan(
            MapPlacementRecord movingPlacement,
            out IReadOnlyList<MapPlacementRecord> displacedPlacements,
            out IReadOnlyList<Vector2Int> displacedAnchors)
        {
            _displacedPlacements.Clear();
            _displacedAnchors.Clear();
            _ignoredDisplacementIds.Clear();
            _reservedDisplacementCoordinates.Clear();

            _ignoredDisplacementIds.Add(movingPlacement.InstanceId);

            for (int i = 0; i < _blockingIds.Count; i++)
            {
                string blockingId = _blockingIds[i];

                if (!_ignoredDisplacementIds.Contains(blockingId))
                    _ignoredDisplacementIds.Add(blockingId);
            }

            for (int i = 0; i < _targetCoordinates.Count; i++)
                AddUniqueCoordinate(_reservedDisplacementCoordinates, _targetCoordinates[i]);

            for (int i = 0; i < _blockingIds.Count; i++)
            {
                if (!_repository.TryGetById(_blockingIds[i], out MapPlacementRecord displacedPlacement)
                    || _baselineService.IsPlacementLocked(displacedPlacement)
                    || !TryFindDisplacementAnchor(displacedPlacement, out Vector2Int displacedAnchor))
                {
                    displacedPlacements = _displacedPlacements;
                    displacedAnchors = _displacedAnchors;
                    return false;
                }

                _displacedPlacements.Add(displacedPlacement.CreateCopy());
                _displacedAnchors.Add(displacedAnchor);

                if (!_catalog.TryGetDefinition(displacedPlacement.DefinitionId, out MapPlaceableDefinitionSO displacedDefinition))
                {
                    displacedPlacements = _displacedPlacements;
                    displacedAnchors = _displacedAnchors;
                    return false;
                }

                MapFootprintUtility.GetOccupiedCoordinates(
                    displacedDefinition,
                    displacedAnchor,
                    displacedPlacement.RotationQuarterTurns,
                    _candidateFootprint);

                for (int coordinateIndex = 0; coordinateIndex < _candidateFootprint.Count; coordinateIndex++)
                    AddUniqueCoordinate(_reservedDisplacementCoordinates, _candidateFootprint[coordinateIndex]);
            }

            displacedPlacements = _displacedPlacements;
            displacedAnchors = _displacedAnchors;
            return true;
        }

        /// <summary>
        /// 충돌 배치물 하나가 갈 수 있는 가장 가까운 빈 Anchor를 현재 예약 좌표와 전체 재배치 대상을 고려해 찾습니다.
        /// </summary>
        private bool TryFindDisplacementAnchor(MapPlacementRecord displacedPlacement, out Vector2Int resultAnchor)
        {
            resultAnchor = Vector2Int.zero;
            IReadOnlyList<Vector2Int> activeCells = _gridModel.ActiveCells;
            bool found = false;
            int bestDistance = int.MaxValue;

            for (int i = 0; i < activeCells.Count; i++)
            {
                Vector2Int candidate = activeCells[i];

                if (!_repository.CanPlaceIgnoringMany(
                        displacedPlacement.DefinitionId,
                        candidate,
                        displacedPlacement.RotationQuarterTurns,
                        _ignoredDisplacementIds,
                        _reservedDisplacementCoordinates))
                    continue;

                int distance = Mathf.Abs(candidate.x - displacedPlacement.AnchorCoordinate.x)
                    + Mathf.Abs(candidate.y - displacedPlacement.AnchorCoordinate.y);

                if (!found || distance < bestDistance || (distance == bestDistance && IsCoordinateBefore(candidate, resultAnchor)))
                {
                    found = true;
                    bestDistance = distance;
                    resultAnchor = candidate;
                }
            }

            return found;
        }

        /// <summary>
        /// 좌표 목록에 같은 Cell을 중복 추가하지 않습니다.
        /// </summary>
        private static void AddUniqueCoordinate(List<Vector2Int> coordinates, Vector2Int coordinate)
        {
            if (!coordinates.Contains(coordinate))
                coordinates.Add(coordinate);
        }

        /// <summary>
        /// 동일 거리 후보의 선택 결과가 매번 같도록 Y, X 순서로 좌표를 비교합니다.
        /// </summary>
        private static bool IsCoordinateBefore(Vector2Int candidate, Vector2Int current)
        {
            return candidate.y < current.y || (candidate.y == current.y && candidate.x < current.x);
        }

        /// <summary>
        /// 명령 종류에 따라 필요한 Grid/Placement 변경 이벤트만 발생시킵니다.
        /// </summary>
        private void RaiseChangeEvents(MapEditChangeKind changeKind)
        {
            if ((changeKind & MapEditChangeKind.Grid) != 0)
                _eventHub.RaiseGridChanged();

            if ((changeKind & MapEditChangeKind.Placements) != 0)
                _eventHub.RaisePlacementsChanged();
        }
    }
}
