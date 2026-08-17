using System.Collections.Generic;
using UnityEngine;

namespace MapReconstruction.Poc
{
    /// <summary>
    /// 드래그 중인 배치물의 표시 상태를 Domain 데이터와 분리해 Presentation에 전달합니다.
    /// </summary>
    public sealed class MapDragPresentationState
    {
        private readonly List<Vector2Int> _previewCells;
        private readonly List<Vector2Int> _blockedCells;

        public bool IsActive { get; }
        public string DefinitionId { get; }
        public string SourceInstanceId { get; }
        public bool HasTarget { get; }
        public Vector2Int TargetAnchor { get; }
        public int RotationQuarterTurns { get; }
        public bool CanDrop { get; }
        public bool HasOccupiedCells => _blockedCells.Count > 0;
        public IReadOnlyList<Vector2Int> PreviewCells => _previewCells;
        public IReadOnlyList<Vector2Int> BlockedCells => _blockedCells;

        /// <summary>
        /// 드래그 프리뷰에 필요한 좌표와 충돌 상태를 깊은 복사하여 보관합니다.
        /// </summary>
        public MapDragPresentationState(
            bool isActive,
            string definitionId,
            string sourceInstanceId,
            bool hasTarget,
            Vector2Int targetAnchor,
            int rotationQuarterTurns,
            bool canDrop,
            IReadOnlyList<Vector2Int> previewCells,
            IReadOnlyList<Vector2Int> blockedCells)
        {
            IsActive = isActive;
            DefinitionId = definitionId;
            SourceInstanceId = sourceInstanceId;
            HasTarget = hasTarget;
            TargetAnchor = targetAnchor;
            RotationQuarterTurns = MapFootprintUtility.NormalizeRotation(rotationQuarterTurns);
            CanDrop = canDrop;
            _previewCells = previewCells != null ? new List<Vector2Int>(previewCells) : new List<Vector2Int>();
            _blockedCells = blockedCells != null ? new List<Vector2Int>(blockedCells) : new List<Vector2Int>();
        }

        /// <summary>
        /// 드래그가 종료된 상태를 전달하기 위한 빈 프리뷰 상태를 생성합니다.
        /// </summary>
        public static MapDragPresentationState Inactive()
        {
            return new MapDragPresentationState(false, null, null, false, Vector2Int.zero, 0, false, null, null);
        }
    }
}
