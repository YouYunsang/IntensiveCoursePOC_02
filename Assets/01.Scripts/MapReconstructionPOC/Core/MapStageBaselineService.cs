using System.Collections.Generic;
using UnityEngine;

namespace MapReconstruction.Poc
{
    /// <summary>
    /// 이전 Stage까지 확정된 지도 상태를 보관하여 수정 금지, Stage Reset, Snapshot 안전성 검사를 담당합니다.
    /// </summary>
    public sealed class MapStageBaselineService
    {
        private readonly List<Vector2Int> _baselineCells = new List<Vector2Int>(64);
        private readonly HashSet<Vector2Int> _baselineCellSet = new HashSet<Vector2Int>();
        private readonly List<MapPlacementRecord> _baselinePlacements = new List<MapPlacementRecord>(32);

        public IReadOnlyList<Vector2Int> BaselineCells => _baselineCells;
        public IReadOnlyList<MapPlacementRecord> BaselinePlacements => _baselinePlacements;

        /// <summary>
        /// 현재 Grid와 Placement를 다음 Stage의 수정 불가 기준 상태로 깊은 복사합니다.
        /// </summary>
        public void CaptureCurrent(MapGridModel gridModel, MapPlacementRepository repository)
        {
            _baselineCells.Clear();
            _baselineCellSet.Clear();
            _baselinePlacements.Clear();

            IReadOnlyList<Vector2Int> activeCells = gridModel.ActiveCells;

            for (int i = 0; i < activeCells.Count; i++)
            {
                Vector2Int coordinate = activeCells[i];
                _baselineCells.Add(coordinate);
                _baselineCellSet.Add(coordinate);
            }

            IReadOnlyList<MapPlacementRecord> placements = repository.Placements;

            for (int i = 0; i < placements.Count; i++)
            {
                if (placements[i] != null)
                    _baselinePlacements.Add(placements[i].CreateCopy());
            }
        }

        /// <summary>
        /// 현재 Stage에서 변경한 내용만 버리고 이전 Stage 클리어 당시 지도 상태로 복구합니다.
        /// </summary>
        public bool TryRestore(MapGridModel gridModel, MapPlacementRepository repository)
        {
            if (_baselineCells.Count == 0)
                return false;

            List<Vector2Int> currentCells = gridModel.CreateActiveCellSnapshot();
            List<MapPlacementRecord> currentPlacements = repository.CreateSnapshot();

            if (!gridModel.TrySetActiveCells(_baselineCells) || !repository.TryReplaceAll(_baselinePlacements))
            {
                gridModel.TrySetActiveCells(currentCells);
                repository.TryReplaceAll(currentPlacements);
                return false;
            }

            return true;
        }

        /// <summary>
        /// 이전 Stage에서 확정된 Grid Cell인지 O(1)로 검사합니다.
        /// </summary>
        public bool IsCellLocked(Vector2Int coordinate)
        {
            return _baselineCellSet.Contains(coordinate);
        }

        /// <summary>
        /// 현재 배치가 이전 Stage 클리어 지도에 존재한 동일 종류, 좌표, 회전의 확정 배치인지 검사합니다.
        /// Instance ID가 Snapshot 복구로 바뀌어도 잠금이 유지됩니다.
        /// </summary>
        public bool IsPlacementLocked(MapPlacementRecord placement)
        {
            if (placement == null)
                return false;

            for (int i = 0; i < _baselinePlacements.Count; i++)
            {
                MapPlacementRecord baseline = _baselinePlacements[i];

                if (baseline.DefinitionId == placement.DefinitionId
                    && baseline.AnchorCoordinate == placement.AnchorCoordinate
                    && baseline.RotationQuarterTurns == placement.RotationQuarterTurns)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Snapshot이 현재 Stage의 확정 Grid와 확정 배치를 모두 포함하는지 검사합니다.
        /// </summary>
        public bool ContainsBaseline(
            IReadOnlyList<Vector2Int> activeCells,
            IReadOnlyList<MapPlacementRecord> placements)
        {
            if (activeCells == null || placements == null)
                return false;

            HashSet<Vector2Int> candidateCells = new HashSet<Vector2Int>(activeCells);

            for (int i = 0; i < _baselineCells.Count; i++)
            {
                if (!candidateCells.Contains(_baselineCells[i]))
                    return false;
            }

            for (int baselineIndex = 0; baselineIndex < _baselinePlacements.Count; baselineIndex++)
            {
                MapPlacementRecord baseline = _baselinePlacements[baselineIndex];
                bool matched = false;

                for (int placementIndex = 0; placementIndex < placements.Count; placementIndex++)
                {
                    MapPlacementRecord candidate = placements[placementIndex];

                    if (candidate == null)
                        continue;

                    if (candidate.DefinitionId == baseline.DefinitionId
                        && candidate.AnchorCoordinate == baseline.AnchorCoordinate
                        && candidate.RotationQuarterTurns == baseline.RotationQuarterTurns)
                    {
                        matched = true;
                        break;
                    }
                }

                if (!matched)
                    return false;
            }

            return true;
        }
    }
}
