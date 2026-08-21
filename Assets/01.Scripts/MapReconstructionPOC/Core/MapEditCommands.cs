using System.Collections.Generic;
using UnityEngine;

namespace MapReconstruction.Poc
{
    /// <summary>
    /// 명령 실행 후 어떤 Presentation을 갱신해야 하는지 나타냅니다.
    /// </summary>
    [System.Flags]
    public enum MapEditChangeKind
    {
        None = 0,
        Placements = 1,
        Grid = 2
    }

    /// <summary>
    /// Undo/Redo 가능한 지도 편집 명령의 공통 계약입니다.
    /// </summary>
    public interface IMapEditCommand
    {
        string Description { get; }
        MapEditChangeKind ChangeKind { get; }
        bool Execute();
        void Undo();
    }

    /// <summary>
    /// 새 배치물을 추가하는 Undo/Redo 명령입니다.
    /// </summary>
    public sealed class PlaceMapCommand : IMapEditCommand
    {
        private readonly MapPlacementRepository _repository;
        private readonly MapPlacementRecord _placement;

        public string Description => "배치";
        public MapEditChangeKind ChangeKind => MapEditChangeKind.Placements;

        /// <summary>
        /// 저장소와 새 배치 상태를 보관합니다.
        /// </summary>
        public PlaceMapCommand(MapPlacementRepository repository, MapPlacementRecord placement)
        {
            _repository = repository;
            _placement = placement;
        }

        /// <summary>
        /// 새 배치물을 지도에 추가합니다.
        /// </summary>
        public bool Execute()
        {
            return _repository.TryAdd(_placement);
        }

        /// <summary>
        /// 추가했던 배치물을 제거해 명령을 되돌립니다.
        /// </summary>
        public void Undo()
        {
            _repository.TryRemove(_placement.InstanceId, out _);
        }
    }

    /// <summary>
    /// 기존 배치물을 제거하는 Undo/Redo 명령입니다.
    /// </summary>
    public sealed class RemoveMapCommand : IMapEditCommand
    {
        private readonly MapPlacementRepository _repository;
        private readonly MapPlacementRecord _snapshot;

        public string Description => "삭제";
        public MapEditChangeKind ChangeKind => MapEditChangeKind.Placements;

        /// <summary>
        /// 제거 전 상태를 깊은 복사본으로 보관합니다.
        /// </summary>
        public RemoveMapCommand(MapPlacementRepository repository, MapPlacementRecord snapshot)
        {
            _repository = repository;
            _snapshot = snapshot.CreateCopy();
        }

        /// <summary>
        /// 지정된 배치물을 지도에서 제거합니다.
        /// </summary>
        public bool Execute()
        {
            return _repository.TryRemove(_snapshot.InstanceId, out _);
        }

        /// <summary>
        /// 삭제 전에 보관한 상태를 그대로 복구합니다.
        /// </summary>
        public void Undo()
        {
            _repository.TryAdd(_snapshot.CreateCopy());
        }
    }

    /// <summary>
    /// 기존 배치 하나를 새 정의/Anchor/회전의 배치로 원자적으로 교체하는 Undo/Redo 명령입니다.
    /// </summary>
    public sealed class ReplaceMapCommand : IMapEditCommand
    {
        private readonly MapPlacementRepository _repository;
        private readonly MapPlacementRecord _beforePlacement;
        private readonly MapPlacementRecord _afterPlacement;

        public string Description => "교체";
        public MapEditChangeKind ChangeKind => MapEditChangeKind.Placements;

        /// <summary>
        /// 교체 전후 상태를 깊은 복사해 원자적 복구에 사용합니다.
        /// </summary>
        public ReplaceMapCommand(
            MapPlacementRepository repository,
            MapPlacementRecord beforePlacement,
            MapPlacementRecord afterPlacement)
        {
            _repository = repository;
            _beforePlacement = beforePlacement.CreateCopy();
            _afterPlacement = afterPlacement.CreateCopy();
        }

        /// <summary>
        /// 기존 배치를 제거한 뒤 새 배치를 추가하고 실패 시 즉시 원상 복구합니다.
        /// </summary>
        public bool Execute()
        {
            if (!_repository.TryGetById(_beforePlacement.InstanceId, out _))
                return false;

            if (!_repository.CanPlace(
                    _afterPlacement.DefinitionId,
                    _afterPlacement.AnchorCoordinate,
                    _afterPlacement.RotationQuarterTurns,
                    _beforePlacement.InstanceId))
                return false;

            if (!_repository.TryRemove(_beforePlacement.InstanceId, out MapPlacementRecord removedPlacement))
                return false;

            if (_repository.TryAdd(_afterPlacement.CreateCopy()))
                return true;

            _repository.TryAdd(removedPlacement);
            return false;
        }

        /// <summary>
        /// 새 배치를 제거하고 교체 전 배치를 정확히 복원합니다.
        /// </summary>
        public void Undo()
        {
            if (_repository.TryRemove(_afterPlacement.InstanceId, out _))
                _repository.TryAdd(_beforePlacement.CreateCopy());
        }
    }

    /// <summary>
    /// 이동과 회전을 동일한 Pose 변경 명령으로 처리합니다.
    /// </summary>
    public sealed class SetMapPoseCommand : IMapEditCommand
    {
        private readonly MapPlacementRepository _repository;
        private readonly string _instanceId;
        private readonly Vector2Int _beforeAnchor;
        private readonly int _beforeRotation;
        private readonly Vector2Int _afterAnchor;
        private readonly int _afterRotation;
        private readonly string _description;

        public string Description => _description;
        public MapEditChangeKind ChangeKind => MapEditChangeKind.Placements;

        /// <summary>
        /// 변경 전후 Pose를 모두 저장하여 Undo/Redo 시 객체 재생성을 피합니다.
        /// </summary>
        public SetMapPoseCommand(
            MapPlacementRepository repository,
            string instanceId,
            Vector2Int beforeAnchor,
            int beforeRotation,
            Vector2Int afterAnchor,
            int afterRotation,
            string description)
        {
            _repository = repository;
            _instanceId = instanceId;
            _beforeAnchor = beforeAnchor;
            _beforeRotation = MapFootprintUtility.NormalizeRotation(beforeRotation);
            _afterAnchor = afterAnchor;
            _afterRotation = MapFootprintUtility.NormalizeRotation(afterRotation);
            _description = description;
        }

        /// <summary>
        /// 배치물의 위치와 회전을 목표 Pose로 변경합니다.
        /// </summary>
        public bool Execute()
        {
            return _repository.TrySetPose(_instanceId, _afterAnchor, _afterRotation);
        }

        /// <summary>
        /// 배치물의 위치와 회전을 변경 전 Pose로 복구합니다.
        /// </summary>
        public void Undo()
        {
            _repository.TrySetPose(_instanceId, _beforeAnchor, _beforeRotation);
        }
    }

    /// <summary>
    /// 플레이어가 선택한 기존 Cell 옆에 활성 Cell 하나를 추가하는 Undo/Redo 명령입니다.
    /// </summary>
    public sealed class ExpandMapGridCommand : IMapEditCommand
    {
        private readonly MapGridModel _gridModel;
        private readonly Vector2Int _targetCoordinate;

        public string Description => "Grid Cell 확장";
        public MapEditChangeKind ChangeKind => MapEditChangeKind.Grid;

        /// <summary>
        /// 새로 활성화할 인접 Cell 좌표를 기록합니다.
        /// </summary>
        public ExpandMapGridCommand(MapGridModel gridModel, Vector2Int targetCoordinate)
        {
            _gridModel = gridModel;
            _targetCoordinate = targetCoordinate;
        }

        /// <summary>
        /// 현재 지도와 인접한 Cell 하나를 활성화합니다.
        /// </summary>
        public bool Execute()
        {
            return _gridModel.TryAddAdjacentCell(_targetCoordinate);
        }

        /// <summary>
        /// 추가했던 Cell 하나만 다시 비활성화합니다.
        /// </summary>
        public void Undo()
        {
            _gridModel.TryRemoveCell(_targetCoordinate);
        }
    }


    /// <summary>
    /// 플레이어가 현재 Stage에서 확장한 외곽 Grid Cell 하나를 제거하는 Undo/Redo 명령입니다.
    /// </summary>
    public sealed class RemoveMapGridCellCommand : IMapEditCommand
    {
        private readonly MapGridModel _gridModel;
        private readonly Vector2Int _targetCoordinate;

        public string Description => "Grid Cell 제거";
        public MapEditChangeKind ChangeKind => MapEditChangeKind.Grid;

        /// <summary>
        /// 제거할 외곽 Cell 좌표를 보관합니다.
        /// </summary>
        public RemoveMapGridCellCommand(MapGridModel gridModel, Vector2Int targetCoordinate)
        {
            _gridModel = gridModel;
            _targetCoordinate = targetCoordinate;
        }

        /// <summary>
        /// 연결성을 유지할 수 있는 외곽 Cell만 제거합니다.
        /// </summary>
        public bool Execute()
        {
            return _gridModel.TryRemoveEdgeCell(_targetCoordinate);
        }

        /// <summary>
        /// 제거했던 Cell을 다시 활성화합니다.
        /// </summary>
        public void Undo()
        {
            _gridModel.TryAddAdjacentCell(_targetCoordinate);
        }
    }


    /// <summary>
    /// 이동 대상과 하나 이상의 충돌 배치물을 함께 이동시키는 원자적 Undo/Redo 명령입니다.
    /// </summary>
    public sealed class MoveWithDisplacementsMapCommand : IMapEditCommand
    {
        private readonly MapPlacementRepository _repository;
        private readonly MapPlacementRecord _movingBefore;
        private readonly MapPlacementRecord _movingAfter;
        private readonly List<MapPlacementRecord> _displacedBefore = new List<MapPlacementRecord>();
        private readonly List<MapPlacementRecord> _displacedAfter = new List<MapPlacementRecord>();

        public string Description => "밀어내기 이동";
        public MapEditChangeKind ChangeKind => MapEditChangeKind.Placements;

        /// <summary>
        /// 이동 대상과 모든 충돌 배치물의 변경 전후 상태를 깊은 복사해 한 번의 History 항목으로 보관합니다.
        /// </summary>
        public MoveWithDisplacementsMapCommand(
            MapPlacementRepository repository,
            MapPlacementRecord movingPlacement,
            Vector2Int movingAfterAnchor,
            int movingAfterRotation,
            IReadOnlyList<MapPlacementRecord> displacedPlacements,
            IReadOnlyList<Vector2Int> displacedAfterAnchors)
        {
            _repository = repository;
            _movingBefore = movingPlacement.CreateCopy();
            _movingAfter = movingPlacement.CreateCopy();
            _movingAfter.SetPose(movingAfterAnchor, movingAfterRotation);

            int displacementCount = displacedPlacements != null && displacedAfterAnchors != null
                ? Mathf.Min(displacedPlacements.Count, displacedAfterAnchors.Count)
                : 0;

            for (int i = 0; i < displacementCount; i++)
            {
                MapPlacementRecord before = displacedPlacements[i]?.CreateCopy();

                if (before == null)
                    continue;

                MapPlacementRecord after = before.CreateCopy();
                after.SetPose(displacedAfterAnchors[i], before.RotationQuarterTurns);
                _displacedBefore.Add(before);
                _displacedAfter.Add(after);
            }
        }

        /// <summary>
        /// 이동 대상과 모든 충돌 배치를 먼저 제거한 뒤 계획된 위치에 다시 추가하며, 중간 실패 시 전체를 원상 복구합니다.
        /// </summary>
        public bool Execute()
        {
            if (!_repository.TryRemove(_movingBefore.InstanceId, out _))
                return false;

            for (int i = 0; i < _displacedBefore.Count; i++)
            {
                if (_repository.TryRemove(_displacedBefore[i].InstanceId, out _))
                    continue;

                RestoreBeforeState();
                return false;
            }

            for (int i = 0; i < _displacedAfter.Count; i++)
            {
                if (_repository.TryAdd(_displacedAfter[i].CreateCopy()))
                    continue;

                RestoreBeforeState();
                return false;
            }

            if (_repository.TryAdd(_movingAfter.CreateCopy()))
                return true;

            RestoreBeforeState();
            return false;
        }

        /// <summary>
        /// 밀어내기 이동 결과를 모두 제거하고 이동 대상과 충돌 배치물을 명령 전 상태로 복원합니다.
        /// </summary>
        public void Undo()
        {
            RestoreBeforeState();
        }

        /// <summary>
        /// 현재 명령과 관련된 전후 Instance를 제거한 뒤 명령 전 Snapshot을 다시 추가해 원자적으로 복구합니다.
        /// </summary>
        private void RestoreBeforeState()
        {
            _repository.TryRemove(_movingAfter.InstanceId, out _);

            for (int i = 0; i < _displacedAfter.Count; i++)
                _repository.TryRemove(_displacedAfter[i].InstanceId, out _);

            for (int i = 0; i < _displacedBefore.Count; i++)
                _repository.TryAdd(_displacedBefore[i].CreateCopy());

            _repository.TryAdd(_movingBefore.CreateCopy());
        }
    }

}
