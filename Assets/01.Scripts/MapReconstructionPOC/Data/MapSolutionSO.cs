using System;
using System.Collections.Generic;
using UnityEngine;

namespace MapReconstruction.Poc
{
    /// <summary>
    /// 현재 Stage까지 확정되어야 하는 모든 배치를 포함한 누적 절대 정답 지도를 저장합니다.
    /// </summary>
    [CreateAssetMenu(menuName = "Map Reconstruction POC/Map Solution", fileName = "MapSolution")]
    public sealed class MapSolutionSO : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            [SerializeField, Tooltip("단서와 연결할 때 사용하는 정답 요소의 고유 ID입니다.")]
            private string _solutionId;

            [SerializeField, Tooltip("이 위치에 있어야 하는 배치물 정의입니다.")]
            private MapPlaceableDefinitionSO _definition;

            [SerializeField, Tooltip("정답 Anchor Grid 좌표입니다.")]
            private Vector2Int _anchorCoordinate;

            [SerializeField, Range(0, 3), Tooltip("0=북, 1=동, 2=남, 3=서 방향의 90도 회전 횟수입니다.")]
            private int _rotationQuarterTurns;

            public string SolutionId => _solutionId;
            public MapPlaceableDefinitionSO Definition => _definition;
            public Vector2Int AnchorCoordinate => _anchorCoordinate;
            public int RotationQuarterTurns => MapFootprintUtility.NormalizeRotation(_rotationQuarterTurns);

            /// <summary>
            /// Editor 제작 도구에서 정답 한 항목을 설정합니다.
            /// </summary>
            public void Configure(string solutionId, MapPlaceableDefinitionSO definition, Vector2Int anchorCoordinate, int rotationQuarterTurns)
            {
                _solutionId = solutionId;
                _definition = definition;
                _anchorCoordinate = anchorCoordinate;
                _rotationQuarterTurns = MapFootprintUtility.NormalizeRotation(rotationQuarterTurns);
            }
        }

        [SerializeField, Tooltip("현재 POC에서 사용할 정답 배치 목록입니다.")]
        private List<Entry> _entries = new List<Entry>();

        public IReadOnlyList<Entry> Entries => _entries;

        /// <summary>
        /// Editor 제작 도구가 정답 목록을 한 번에 교체할 때 사용합니다.
        /// </summary>
        public void Configure(IReadOnlyList<Entry> entries)
        {
            _entries = new List<Entry>();

            if (entries == null)
                return;

            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i] != null)
                    _entries.Add(entries[i]);
            }
        }
    }
}
