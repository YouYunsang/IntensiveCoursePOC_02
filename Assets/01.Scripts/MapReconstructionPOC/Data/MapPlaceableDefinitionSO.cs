using System.Collections.Generic;
using UnityEngine;

namespace MapReconstruction.Poc
{
    /// <summary>
    /// 건물, 도로, 물 등 지도 배치물의 정적 정의 데이터입니다.
    /// </summary>
    [CreateAssetMenu(menuName = "Map Reconstruction POC/Placeable Definition", fileName = "PlaceableDefinition")]
    public sealed class MapPlaceableDefinitionSO : ScriptableObject
    {
        [SerializeField, Tooltip("저장 및 검증에 사용하는 변경되지 않는 고유 ID입니다.")]
        private string _id = "placeable";

        [SerializeField, Tooltip("지도 제작 UI에 표시할 이름입니다.")]
        private string _displayName = "Placeable";

        [SerializeField, Tooltip("배치물의 논리 분류입니다.")]
        private MapPlaceableCategory _category = MapPlaceableCategory.Building;

        [SerializeField, Tooltip("회전 0 상태에서 Anchor(0,0)를 기준으로 점유하는 셀 목록입니다. 비정형 Footprint도 지원합니다.")]
        private List<Vector2Int> _occupiedCells = new List<Vector2Int> { Vector2Int.zero };

        [SerializeField, Min(0.02f), Tooltip("POC Primitive 표현에서 사용할 높이입니다.")]
        private float _visualHeight = 1f;

        [SerializeField, Tooltip("POC Primitive 표현에 사용할 기본 색상입니다.")]
        private Color _baseColor = new Color(0.45f, 0.45f, 0.45f, 1f);

        [SerializeField, Tooltip("이 배치물이 90도 회전 편집을 지원하는지 결정합니다.")]
        private bool _canRotate = true;

        [SerializeField, Tooltip("건물은 회전 방향의 외벽에 출입구를, 기타 배치물은 방향 마커를 표시할지 결정합니다.")]
        private bool _showDirectionMarker = true;

        public string Id => _id;
        public string DisplayName => _displayName;
        public MapPlaceableCategory Category => _category;
        public IReadOnlyList<Vector2Int> OccupiedCells => _occupiedCells;
        public float VisualHeight => _visualHeight;
        public Color BaseColor => _baseColor;
        public bool CanRotate => _canRotate;
        public bool ShowDirectionMarker => _showDirectionMarker;
        public bool IsValid => !string.IsNullOrWhiteSpace(_id) && _occupiedCells != null && _occupiedCells.Count > 0;

        /// <summary>
        /// Editor 제작 도구가 정의 데이터를 일관된 방식으로 초기화할 때 사용합니다.
        /// </summary>
        public void Configure(
            string id,
            string displayName,
            MapPlaceableCategory category,
            IReadOnlyList<Vector2Int> occupiedCells,
            float visualHeight,
            Color baseColor,
            bool canRotate,
            bool showDirectionMarker)
        {
            _id = id;
            _displayName = displayName;
            _category = category;
            _visualHeight = Mathf.Max(0.02f, visualHeight);
            _baseColor = baseColor;
            _canRotate = canRotate;
            _showDirectionMarker = showDirectionMarker;
            _occupiedCells = new List<Vector2Int>();

            if (occupiedCells != null)
            {
                for (int i = 0; i < occupiedCells.Count; i++)
                    AddUniqueCell(occupiedCells[i]);
            }

            EnsureAnchorCell();
        }

        /// <summary>
        /// Inspector 수정 시 잘못된 Footprint나 수치를 보정합니다.
        /// </summary>
        private void OnValidate()
        {
            _visualHeight = Mathf.Max(0.02f, _visualHeight);

            if (_occupiedCells == null)
                _occupiedCells = new List<Vector2Int>();

            RemoveDuplicateCells();
            EnsureAnchorCell();
        }

        /// <summary>
        /// Footprint에 Anchor 셀이 반드시 포함되도록 보장합니다.
        /// </summary>
        private void EnsureAnchorCell()
        {
            if (!_occupiedCells.Contains(Vector2Int.zero))
                _occupiedCells.Insert(0, Vector2Int.zero);
        }

        /// <summary>
        /// 동일한 좌표가 중복 저장되지 않도록 정리합니다.
        /// </summary>
        private void RemoveDuplicateCells()
        {
            HashSet<Vector2Int> unique = new HashSet<Vector2Int>();

            for (int i = _occupiedCells.Count - 1; i >= 0; i--)
            {
                if (!unique.Add(_occupiedCells[i]))
                    _occupiedCells.RemoveAt(i);
            }
        }

        /// <summary>
        /// Footprint 목록에 아직 없는 셀만 추가합니다.
        /// </summary>
        private void AddUniqueCell(Vector2Int cell)
        {
            if (!_occupiedCells.Contains(cell))
                _occupiedCells.Add(cell);
        }
    }
}
