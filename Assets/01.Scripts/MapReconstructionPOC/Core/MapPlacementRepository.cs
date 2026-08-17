using System.Collections.Generic;
using UnityEngine;

namespace MapReconstruction.Poc
{
    /// <summary>
    /// 배치 데이터와 셀 점유 상태를 보관하며 O(1) 좌표 조회를 제공합니다.
    /// </summary>
    public sealed class MapPlacementRepository
    {
        private readonly MapGridModel _gridModel;
        private readonly MapPlaceableCatalogSO _catalog;
        private readonly Dictionary<string, MapPlacementRecord> _placementById = new Dictionary<string, MapPlacementRecord>();
        private readonly Dictionary<Vector2Int, string> _occupancyByCoordinate = new Dictionary<Vector2Int, string>();
        private readonly List<MapPlacementRecord> _placements = new List<MapPlacementRecord>();
        private readonly List<Vector2Int> _coordinateBuffer = new List<Vector2Int>(16);

        public IReadOnlyList<MapPlacementRecord> Placements => _placements;

        /// <summary>
        /// Grid와 배치물 카탈로그를 이용해 저장소를 구성합니다.
        /// </summary>
        public MapPlacementRepository(MapGridModel gridModel, MapPlaceableCatalogSO catalog)
        {
            _gridModel = gridModel;
            _catalog = catalog;
        }

        /// <summary>
        /// Instance ID로 현재 배치 데이터를 조회합니다.
        /// </summary>
        public bool TryGetById(string instanceId, out MapPlacementRecord placement)
        {
            placement = null;

            if (string.IsNullOrWhiteSpace(instanceId))
                return false;

            return _placementById.TryGetValue(instanceId, out placement);
        }

        /// <summary>
        /// 특정 Grid 좌표를 점유하는 배치물을 O(1)로 조회합니다.
        /// </summary>
        public bool TryGetAt(Vector2Int coordinate, out MapPlacementRecord placement)
        {
            placement = null;

            if (!_occupancyByCoordinate.TryGetValue(coordinate, out string instanceId))
                return false;

            return _placementById.TryGetValue(instanceId, out placement);
        }

        /// <summary>
        /// 새 배치를 현재 활성 Grid와 상호 배타 점유 규칙에 맞게 추가할 수 있는지 검사합니다.
        /// </summary>
        public bool CanPlace(string definitionId, Vector2Int anchorCoordinate, int rotationQuarterTurns, string ignoredInstanceId = null)
        {
            if (!_catalog.TryGetDefinition(definitionId, out MapPlaceableDefinitionSO definition))
                return false;

            MapFootprintUtility.GetOccupiedCoordinates(definition, anchorCoordinate, rotationQuarterTurns, _coordinateBuffer);

            if (_coordinateBuffer.Count == 0)
                return false;

            for (int i = 0; i < _coordinateBuffer.Count; i++)
            {
                Vector2Int coordinate = _coordinateBuffer[i];

                if (!_gridModel.Contains(coordinate))
                    return false;

                if (_occupancyByCoordinate.TryGetValue(coordinate, out string occupantId) && occupantId != ignoredInstanceId)
                    return false;
            }

            return true;
        }

        /// <summary>
        /// 이미 ID가 정해진 배치 데이터를 그대로 추가합니다.
        /// </summary>
        public bool TryAdd(MapPlacementRecord placement)
        {
            if (placement == null || !placement.IsValid || _placementById.ContainsKey(placement.InstanceId))
                return false;

            if (!CanPlace(placement.DefinitionId, placement.AnchorCoordinate, placement.RotationQuarterTurns))
                return false;

            _placements.Add(placement);
            _placementById.Add(placement.InstanceId, placement);
            AddOccupancy(placement);
            return true;
        }

        /// <summary>
        /// 배치물을 제거하고 해당 Footprint의 점유 상태를 해제합니다.
        /// </summary>
        public bool TryRemove(string instanceId, out MapPlacementRecord removedPlacement)
        {
            removedPlacement = null;

            if (!_placementById.TryGetValue(instanceId, out MapPlacementRecord placement))
                return false;

            RemoveOccupancy(placement);
            _placementById.Remove(instanceId);
            _placements.Remove(placement);
            removedPlacement = placement;
            return true;
        }

        /// <summary>
        /// 기존 Instance ID를 유지하면서 배치물의 좌표와 회전을 원자적으로 변경합니다.
        /// </summary>
        public bool TrySetPose(string instanceId, Vector2Int anchorCoordinate, int rotationQuarterTurns)
        {
            if (!_placementById.TryGetValue(instanceId, out MapPlacementRecord placement))
                return false;

            if (!CanPlace(placement.DefinitionId, anchorCoordinate, rotationQuarterTurns, instanceId))
                return false;

            RemoveOccupancy(placement);
            placement.SetPose(anchorCoordinate, rotationQuarterTurns);
            AddOccupancy(placement);
            return true;
        }

        /// <summary>
        /// 현재 배치 상태 전체를 Snapshot용 깊은 복사본으로 반환합니다.
        /// </summary>
        public List<MapPlacementRecord> CreateSnapshot()
        {
            List<MapPlacementRecord> copies = new List<MapPlacementRecord>(_placements.Count);

            for (int i = 0; i < _placements.Count; i++)
                copies.Add(_placements[i].CreateCopy());

            return copies;
        }

        /// <summary>
        /// Snapshot 로딩을 위해 현재 배치 전체를 검증하면서 교체합니다.
        /// </summary>
        public bool TryReplaceAll(IReadOnlyList<MapPlacementRecord> placements)
        {
            List<MapPlacementRecord> backup = CreateSnapshot();
            ClearInternal();

            if (placements != null)
            {
                for (int i = 0; i < placements.Count; i++)
                {
                    MapPlacementRecord copy = placements[i]?.CreateCopy();

                    if (copy == null || !TryAdd(copy))
                    {
                        ClearInternal();
                        RestoreWithoutFailure(backup);
                        return false;
                    }
                }
            }

            return true;
        }

        /// <summary>
        /// 저장소에 있는 모든 배치와 점유 정보를 제거합니다.
        /// </summary>
        public void Clear()
        {
            ClearInternal();
        }

        /// <summary>
        /// 배치물 Footprint가 차지하는 좌표를 점유 Dictionary에 등록합니다.
        /// </summary>
        private void AddOccupancy(MapPlacementRecord placement)
        {
            if (!_catalog.TryGetDefinition(placement.DefinitionId, out MapPlaceableDefinitionSO definition))
                return;

            MapFootprintUtility.GetOccupiedCoordinates(definition, placement.AnchorCoordinate, placement.RotationQuarterTurns, _coordinateBuffer);

            for (int i = 0; i < _coordinateBuffer.Count; i++)
                _occupancyByCoordinate[_coordinateBuffer[i]] = placement.InstanceId;
        }

        /// <summary>
        /// 배치물 Footprint가 사용하던 좌표의 점유 상태를 해제합니다.
        /// </summary>
        private void RemoveOccupancy(MapPlacementRecord placement)
        {
            if (!_catalog.TryGetDefinition(placement.DefinitionId, out MapPlaceableDefinitionSO definition))
                return;

            MapFootprintUtility.GetOccupiedCoordinates(definition, placement.AnchorCoordinate, placement.RotationQuarterTurns, _coordinateBuffer);

            for (int i = 0; i < _coordinateBuffer.Count; i++)
            {
                Vector2Int coordinate = _coordinateBuffer[i];

                if (_occupancyByCoordinate.TryGetValue(coordinate, out string instanceId) && instanceId == placement.InstanceId)
                    _occupancyByCoordinate.Remove(coordinate);
            }
        }

        /// <summary>
        /// 내부 컬렉션을 할당 없이 비웁니다.
        /// </summary>
        private void ClearInternal()
        {
            _placementById.Clear();
            _occupancyByCoordinate.Clear();
            _placements.Clear();
        }

        /// <summary>
        /// 실패 복구용 백업 데이터를 현재 빈 저장소에 되돌립니다.
        /// </summary>
        private void RestoreWithoutFailure(IReadOnlyList<MapPlacementRecord> placements)
        {
            for (int i = 0; i < placements.Count; i++)
                TryAdd(placements[i].CreateCopy());
        }
    }
}
