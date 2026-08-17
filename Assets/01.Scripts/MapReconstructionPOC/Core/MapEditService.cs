using UnityEngine;

namespace MapReconstruction.Poc
{
    /// <summary>
    /// 배치, 이동, 회전, 삭제를 Command History와 함께 조율하는 Application Service입니다.
    /// </summary>
    public sealed class MapEditService
    {
        private readonly MapGridModel _gridModel;
        private readonly MapPlacementRepository _repository;
        private readonly MapCommandHistory _history;
        private readonly MapEventHub _eventHub;

        public bool CanUndo => _history.CanUndo;
        public bool CanRedo => _history.CanRedo;

        /// <summary>
        /// 배치 저장소와 History, 이벤트 허브를 주입받습니다.
        /// </summary>
        public MapEditService(MapGridModel gridModel, MapPlacementRepository repository, MapCommandHistory history, MapEventHub eventHub)
        {
            _gridModel = gridModel;
            _repository = repository;
            _history = history;
            _eventHub = eventHub;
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
        /// 기존 배치물을 새 정의의 배치물로 원자적으로 교체하고 Undo History에 기록합니다.
        /// </summary>
        public bool TryReplace(
            string existingInstanceId,
            string newDefinitionId,
            Vector2Int anchorCoordinate,
            int rotationQuarterTurns,
            out string newInstanceId)
        {
            newInstanceId = null;

            if (!_repository.TryGetById(existingInstanceId, out MapPlacementRecord existingPlacement))
                return false;

            MapPlacementRecord newPlacement = new MapPlacementRecord(newDefinitionId, anchorCoordinate, rotationQuarterTurns);
            ReplaceMapCommand command = new ReplaceMapCommand(_repository, existingPlacement, newPlacement);
            bool succeeded = _history.TryExecute(command);

            if (succeeded)
            {
                newInstanceId = newPlacement.InstanceId;
                _eventHub.RaisePlacementsChanged();
            }

            return succeeded;
        }

        /// <summary>
        /// 기존 배치물을 다른 Anchor 좌표로 이동합니다.
        /// </summary>
        public bool TryMove(string instanceId, Vector2Int targetAnchor)
        {
            if (!_repository.TryGetById(instanceId, out MapPlacementRecord placement))
                return false;

            SetMapPoseCommand command = new SetMapPoseCommand(
                _repository,
                instanceId,
                placement.AnchorCoordinate,
                placement.RotationQuarterTurns,
                targetAnchor,
                placement.RotationQuarterTurns,
                "이동");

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

            int targetRotation = MapFootprintUtility.NormalizeRotation(placement.RotationQuarterTurns + 1);
            SetMapPoseCommand command = new SetMapPoseCommand(
                _repository,
                instanceId,
                placement.AnchorCoordinate,
                placement.RotationQuarterTurns,
                placement.AnchorCoordinate,
                targetRotation,
                "회전");

            bool succeeded = _history.TryExecute(command);

            if (succeeded)
                _eventHub.RaisePlacementsChanged();

            return succeeded;
        }

        /// <summary>
        /// 선택된 배치물을 지도에서 삭제합니다.
        /// </summary>
        public bool TryRemove(string instanceId)
        {
            if (!_repository.TryGetById(instanceId, out MapPlacementRecord placement))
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
        /// 명령 종류에 따라 필요한 Grid/Placement 변경 이벤트만 발생시킵니다.
        /// </summary>
        private void RaiseChangeEvents(MapEditChangeKind changeKind)
        {
            if ((changeKind & MapEditChangeKind.Grid) != 0)
                _eventHub.RaiseGridChanged();

            if ((changeKind & MapEditChangeKind.Placements) != 0)
                _eventHub.RaisePlacementsChanged();
        }

        /// <summary>
        /// Snapshot 로딩 이후 이전 편집 History가 새 지도에 적용되지 않도록 초기화합니다.
        /// </summary>
        public void ClearHistory()
        {
            _history.Clear();
        }
    }
}
