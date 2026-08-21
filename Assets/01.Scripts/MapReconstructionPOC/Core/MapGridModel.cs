using System;
using System.Collections.Generic;
using UnityEngine;

namespace MapReconstruction.Poc
{
    /// <summary>
    /// 현재 활성 Cell 집합을 감싸는 최소 사각 경계 데이터입니다.
    /// </summary>
    [Serializable]
    public struct MapGridBounds
    {
        [SerializeField] private int _minX;
        [SerializeField] private int _maxX;
        [SerializeField] private int _minY;
        [SerializeField] private int _maxY;

        public int MinX => _minX;
        public int MaxX => _maxX;
        public int MinY => _minY;
        public int MaxY => _maxY;
        public int Width => _maxX - _minX + 1;
        public int Height => _maxY - _minY + 1;

        /// <summary>
        /// 명시적인 최소/최대 좌표로 Grid 경계를 만듭니다.
        /// </summary>
        public MapGridBounds(int minX, int maxX, int minY, int maxY)
        {
            _minX = minX;
            _maxX = maxX;
            _minY = minY;
            _maxY = maxY;
        }

        /// <summary>
        /// 특정 Grid 좌표가 사각 경계 안에 있는지 검사합니다.
        /// </summary>
        public bool Contains(Vector2Int coordinate)
        {
            return coordinate.x >= _minX
                && coordinate.x <= _maxX
                && coordinate.y >= _minY
                && coordinate.y <= _maxY;
        }
    }

    /// <summary>
    /// 최대 50x50 논리 공간 안에서 플레이어가 한 Cell씩 확장하는 가변형 활성 Grid를 관리합니다.
    /// </summary>
    public sealed class MapGridModel
    {
        private static readonly Vector2Int[] CARDINAL_OFFSETS =
        {
            Vector2Int.up,
            Vector2Int.right,
            Vector2Int.down,
            Vector2Int.left
        };

        private readonly int _minimumLimitX;
        private readonly int _maximumLimitX;
        private readonly int _minimumLimitY;
        private readonly int _maximumLimitY;
        private readonly HashSet<Vector2Int> _activeCellSet = new HashSet<Vector2Int>();
        private readonly List<Vector2Int> _activeCells = new List<Vector2Int>(64);

        private MapGridBounds _bounds;

        public MapGridBounds Bounds => _bounds;
        public IReadOnlyList<Vector2Int> ActiveCells => _activeCells;
        public int ActiveCellCount => _activeCells.Count;

        /// <summary>
        /// 설정 데이터로 최대 논리 공간과 초기 활성 3x3 Cell 집합을 구성합니다.
        /// </summary>
        public MapGridModel(MapPocSettingsSO settings)
        {
            int maxWidth = Mathf.Max(1, settings.MaxGridWidth);
            int maxHeight = Mathf.Max(1, settings.MaxGridHeight);
            _minimumLimitX = -(maxWidth / 2);
            _maximumLimitX = _minimumLimitX + maxWidth - 1;
            _minimumLimitY = -(maxHeight / 2);
            _maximumLimitY = _minimumLimitY + maxHeight - 1;

            int initialWidth = Mathf.Clamp(settings.InitialGridWidth, 1, maxWidth);
            int initialHeight = Mathf.Clamp(settings.InitialGridHeight, 1, maxHeight);
            int minX = -(initialWidth / 2);
            int minY = -(initialHeight / 2);

            for (int y = 0; y < initialHeight; y++)
            {
                for (int x = 0; x < initialWidth; x++)
                    AddCellInternal(new Vector2Int(minX + x, minY + y));
            }

            RecalculateBounds();
        }

        /// <summary>
        /// 특정 좌표가 실제 활성 Cell인지 O(1)로 검사합니다.
        /// </summary>
        public bool Contains(Vector2Int coordinate)
        {
            return _activeCellSet.Contains(coordinate);
        }

        /// <summary>
        /// 좌표가 최대 50x50 논리 공간 안에 있는지 검사합니다.
        /// </summary>
        public bool IsWithinLogicalLimits(Vector2Int coordinate)
        {
            return coordinate.x >= _minimumLimitX
                && coordinate.x <= _maximumLimitX
                && coordinate.y >= _minimumLimitY
                && coordinate.y <= _maximumLimitY;
        }

        /// <summary>
        /// 비활성 Cell이 현재 지도와 상하좌우 한 면을 공유하여 확장 가능한지 검사합니다.
        /// </summary>
        public bool CanAddAdjacentCell(Vector2Int coordinate)
        {
            if (!IsWithinLogicalLimits(coordinate) || _activeCellSet.Contains(coordinate))
                return false;

            for (int i = 0; i < CARDINAL_OFFSETS.Length; i++)
            {
                if (_activeCellSet.Contains(coordinate + CARDINAL_OFFSETS[i]))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// 현재 지도에 인접한 Cell 하나만 활성화하여 비정형 Grid로 확장합니다.
        /// </summary>
        public bool TryAddAdjacentCell(Vector2Int coordinate)
        {
            if (!CanAddAdjacentCell(coordinate))
                return false;

            AddCellInternal(coordinate);
            RecalculateBounds();
            return true;
        }


        /// <summary>
        /// 활성 Cell이 외곽에 있고 제거 후에도 Grid가 하나로 연결되는지 검사합니다.
        /// </summary>
        public bool CanRemoveEdgeCell(Vector2Int coordinate)
        {
            if (_activeCells.Count <= 1 || !_activeCellSet.Contains(coordinate) || !IsEdgeCell(coordinate))
                return false;

            Vector2Int start = Vector2Int.zero;
            bool foundStart = false;

            for (int i = 0; i < _activeCells.Count; i++)
            {
                if (_activeCells[i] == coordinate)
                    continue;

                start = _activeCells[i];
                foundStart = true;
                break;
            }

            return foundStart && IsConnectedWithoutCell(start, coordinate);
        }

        /// <summary>
        /// 사용자가 제거 가능한 외곽 Cell 하나를 비활성화합니다.
        /// </summary>
        public bool TryRemoveEdgeCell(Vector2Int coordinate)
        {
            if (!CanRemoveEdgeCell(coordinate))
                return false;

            return TryRemoveCell(coordinate);
        }

        /// <summary>
        /// Undo 전용으로 방금 추가한 활성 Cell 하나를 제거합니다.
        /// </summary>
        public bool TryRemoveCell(Vector2Int coordinate)
        {
            if (_activeCells.Count <= 1 || !_activeCellSet.Remove(coordinate))
                return false;

            _activeCells.Remove(coordinate);
            RecalculateBounds();
            return true;
        }

        /// <summary>
        /// Snapshot 저장용으로 현재 활성 Cell 좌표를 독립 List에 복사합니다.
        /// </summary>
        public List<Vector2Int> CreateActiveCellSnapshot()
        {
            return new List<Vector2Int>(_activeCells);
        }

        /// <summary>
        /// Snapshot의 활성 Cell 집합을 검증한 뒤 현재 가변형 Grid 상태로 복원합니다.
        /// </summary>
        public bool TrySetActiveCells(IReadOnlyList<Vector2Int> activeCells)
        {
            if (activeCells == null || activeCells.Count == 0)
                return false;

            HashSet<Vector2Int> candidateSet = new HashSet<Vector2Int>();

            for (int i = 0; i < activeCells.Count; i++)
            {
                Vector2Int coordinate = activeCells[i];

                if (!IsWithinLogicalLimits(coordinate) || !candidateSet.Add(coordinate))
                    return false;
            }

            if (!IsConnected(candidateSet, activeCells[0]))
                return false;

            _activeCellSet.Clear();
            _activeCells.Clear();

            for (int i = 0; i < activeCells.Count; i++)
                AddCellInternal(activeCells[i]);

            RecalculateBounds();
            return true;
        }

        /// <summary>
        /// 새 Cell을 Set과 순회용 List에 동시에 등록합니다.
        /// </summary>
        private void AddCellInternal(Vector2Int coordinate)
        {
            if (_activeCellSet.Add(coordinate))
                _activeCells.Add(coordinate);
        }

        /// <summary>
        /// 현재 활성 Cell 전체를 감싸는 최소 사각 Bounds를 다시 계산합니다.
        /// </summary>
        private void RecalculateBounds()
        {
            if (_activeCells.Count == 0)
            {
                _bounds = new MapGridBounds(0, 0, 0, 0);
                return;
            }

            int minX = _activeCells[0].x;
            int maxX = _activeCells[0].x;
            int minY = _activeCells[0].y;
            int maxY = _activeCells[0].y;

            for (int i = 1; i < _activeCells.Count; i++)
            {
                Vector2Int coordinate = _activeCells[i];
                minX = Mathf.Min(minX, coordinate.x);
                maxX = Mathf.Max(maxX, coordinate.x);
                minY = Mathf.Min(minY, coordinate.y);
                maxY = Mathf.Max(maxY, coordinate.y);
            }

            _bounds = new MapGridBounds(minX, maxX, minY, maxY);
        }


        /// <summary>
        /// 네 방향 중 하나 이상이 비활성 상태인 실제 외곽 Cell인지 확인합니다.
        /// </summary>
        private bool IsEdgeCell(Vector2Int coordinate)
        {
            for (int i = 0; i < CARDINAL_OFFSETS.Length; i++)
            {
                if (!_activeCellSet.Contains(coordinate + CARDINAL_OFFSETS[i]))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// 특정 Cell 하나를 제외하고 나머지 활성 Grid가 모두 연결되는지 Flood Fill로 확인합니다.
        /// </summary>
        private bool IsConnectedWithoutCell(Vector2Int start, Vector2Int excludedCoordinate)
        {
            Queue<Vector2Int> queue = new Queue<Vector2Int>();
            HashSet<Vector2Int> visited = new HashSet<Vector2Int>();
            queue.Enqueue(start);
            visited.Add(start);

            while (queue.Count > 0)
            {
                Vector2Int current = queue.Dequeue();

                for (int i = 0; i < CARDINAL_OFFSETS.Length; i++)
                {
                    Vector2Int neighbor = current + CARDINAL_OFFSETS[i];

                    if (neighbor == excludedCoordinate
                        || !_activeCellSet.Contains(neighbor)
                        || !visited.Add(neighbor))
                    {
                        continue;
                    }

                    queue.Enqueue(neighbor);
                }
            }

            return visited.Count == _activeCells.Count - 1;
        }

        /// <summary>
        /// Snapshot이 떨어진 섬 Cell 없이 하나의 연결된 지도인지 Flood Fill로 검증합니다.
        /// </summary>
        private static bool IsConnected(HashSet<Vector2Int> cells, Vector2Int start)
        {
            Queue<Vector2Int> queue = new Queue<Vector2Int>();
            HashSet<Vector2Int> visited = new HashSet<Vector2Int>();
            queue.Enqueue(start);
            visited.Add(start);

            while (queue.Count > 0)
            {
                Vector2Int current = queue.Dequeue();

                for (int i = 0; i < CARDINAL_OFFSETS.Length; i++)
                {
                    Vector2Int neighbor = current + CARDINAL_OFFSETS[i];

                    if (cells.Contains(neighbor) && visited.Add(neighbor))
                        queue.Enqueue(neighbor);
                }
            }

            return visited.Count == cells.Count;
        }
    }
}
