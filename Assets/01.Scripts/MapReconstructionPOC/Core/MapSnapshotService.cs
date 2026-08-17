using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MapReconstruction.Poc
{
    /// <summary>
    /// 플레이어가 프리팹처럼 인식하는 편집 가능한 지도 조각의 저장 데이터입니다.
    /// </summary>
    [Serializable]
    public sealed class MapSnapshotData
    {
        [SerializeField] private string _snapshotId;
        [SerializeField] private string _displayName;
        [SerializeField] private string _createdAt;
        [SerializeField] private List<Vector2Int> _activeCells = new List<Vector2Int>();
        [SerializeField] private float _timeOfDay;
        [SerializeField] private List<MapPlacementRecord> _placements = new List<MapPlacementRecord>();

        public string SnapshotId => _snapshotId;
        public string DisplayName => _displayName;
        public string CreatedAt => _createdAt;
        public IReadOnlyList<Vector2Int> ActiveCells => _activeCells;
        public float TimeOfDay => _timeOfDay;
        public IReadOnlyList<MapPlacementRecord> Placements => _placements;

        /// <summary>
        /// JsonUtility 역직렬화를 위해 빈 생성자를 제공합니다.
        /// </summary>
        public MapSnapshotData()
        {
        }

        /// <summary>
        /// 현재 활성 Cell, 시간, 배치 상태를 깊은 복사하여 Snapshot을 생성합니다.
        /// </summary>
        public MapSnapshotData(
            string snapshotId,
            string displayName,
            string createdAt,
            IReadOnlyList<Vector2Int> activeCells,
            float timeOfDay,
            IReadOnlyList<MapPlacementRecord> placements)
        {
            _snapshotId = snapshotId;
            _displayName = displayName;
            _createdAt = createdAt;
            _activeCells = activeCells != null ? new List<Vector2Int>(activeCells) : new List<Vector2Int>();
            _timeOfDay = timeOfDay;
            _placements = new List<MapPlacementRecord>();

            if (placements == null)
                return;

            for (int i = 0; i < placements.Count; i++)
            {
                if (placements[i] != null)
                    _placements.Add(placements[i].CreateCopy());
            }
        }

        /// <summary>
        /// 외부 수정이 원본 저장 데이터에 영향을 주지 않도록 깊은 복사본을 만듭니다.
        /// </summary>
        public MapSnapshotData CreateCopy()
        {
            return new MapSnapshotData(_snapshotId, _displayName, _createdAt, _activeCells, _timeOfDay, _placements);
        }
    }

    /// <summary>
    /// JsonUtility가 Snapshot 목록을 직렬화할 수 있도록 감싸는 컨테이너입니다.
    /// </summary>
    [Serializable]
    internal sealed class MapSnapshotCollectionData
    {
        [SerializeField] private List<MapSnapshotData> _snapshots = new List<MapSnapshotData>();

        public List<MapSnapshotData> Snapshots => _snapshots;

        /// <summary>
        /// 빈 Snapshot 목록을 생성합니다.
        /// </summary>
        public MapSnapshotCollectionData()
        {
        }

        /// <summary>
        /// 저장할 Snapshot 목록을 복사해 컨테이너를 생성합니다.
        /// </summary>
        public MapSnapshotCollectionData(IReadOnlyList<MapSnapshotData> snapshots)
        {
            if (snapshots == null)
                return;

            for (int i = 0; i < snapshots.Count; i++)
                _snapshots.Add(snapshots[i].CreateCopy());
        }
    }

    /// <summary>
    /// 최대 10개의 지도 Snapshot을 JSON으로 보존하고 다시 편집 가능한 상태로 제공합니다.
    /// </summary>
    public sealed class MapSnapshotService
    {
        private const string SNAPSHOT_FILE_NAME = "map_reconstruction_poc_snapshots.json";

        private readonly int _maximumSnapshotCount;
        private readonly string _savePath;
        private readonly List<MapSnapshotData> _snapshots = new List<MapSnapshotData>();

        public IReadOnlyList<MapSnapshotData> Snapshots => _snapshots;
        public bool HasCapacity => _snapshots.Count < _maximumSnapshotCount;

        /// <summary>
        /// 최대 저장 개수와 persistentDataPath의 JSON 경로를 초기화합니다.
        /// </summary>
        public MapSnapshotService(int maximumSnapshotCount)
        {
            _maximumSnapshotCount = Mathf.Clamp(maximumSnapshotCount, 1, 10);
            _savePath = Path.Combine(Application.persistentDataPath, SNAPSHOT_FILE_NAME);
            LoadFromDisk();
        }

        /// <summary>
        /// 현재 지도 상태를 새 Snapshot으로 저장하고 디스크에 즉시 반영합니다.
        /// </summary>
        public bool TryCapture(
            IReadOnlyList<Vector2Int> activeCells,
            float timeOfDay,
            IReadOnlyList<MapPlacementRecord> placements,
            out MapSnapshotData createdSnapshot)
        {
            createdSnapshot = null;

            if (!HasCapacity || activeCells == null || activeCells.Count == 0)
                return false;

            string snapshotId = $"snapshot_{Guid.NewGuid():N}";
            string displayName = $"지도 조각 {_snapshots.Count + 1:00}";
            string createdAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            createdSnapshot = new MapSnapshotData(snapshotId, displayName, createdAt, activeCells, timeOfDay, placements);
            _snapshots.Add(createdSnapshot);
            SaveToDisk();
            return true;
        }

        /// <summary>
        /// 선택한 인덱스의 Snapshot을 안전한 깊은 복사본으로 제공합니다.
        /// </summary>
        public bool TryGetSnapshot(int index, out MapSnapshotData snapshot)
        {
            snapshot = null;

            if (index < 0 || index >= _snapshots.Count)
                return false;

            snapshot = _snapshots[index].CreateCopy();
            return true;
        }

        /// <summary>
        /// 선택한 Snapshot을 삭제하고 디스크 목록을 갱신합니다.
        /// </summary>
        public bool TryDelete(int index)
        {
            if (index < 0 || index >= _snapshots.Count)
                return false;

            _snapshots.RemoveAt(index);
            SaveToDisk();
            return true;
        }

        /// <summary>
        /// persistentDataPath에 기존 Snapshot 파일이 있으면 시작 시 복구합니다.
        /// </summary>
        private void LoadFromDisk()
        {
            _snapshots.Clear();

            if (!File.Exists(_savePath))
                return;

            try
            {
                string json = File.ReadAllText(_savePath);
                MapSnapshotCollectionData collection = JsonUtility.FromJson<MapSnapshotCollectionData>(json);

                if (collection?.Snapshots == null)
                    return;

                int count = Mathf.Min(collection.Snapshots.Count, _maximumSnapshotCount);

                for (int i = 0; i < count; i++)
                {
                    MapSnapshotData snapshot = collection.Snapshots[i];

                    if (snapshot != null && snapshot.ActiveCells != null && snapshot.ActiveCells.Count > 0)
                        _snapshots.Add(snapshot);
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[MapSnapshotService] Snapshot 파일을 읽지 못했습니다: {exception.Message}");
            }
        }

        /// <summary>
        /// 현재 Snapshot 목록 전체를 JSON 파일 하나로 저장합니다.
        /// </summary>
        private void SaveToDisk()
        {
            try
            {
                MapSnapshotCollectionData collection = new MapSnapshotCollectionData(_snapshots);
                string json = JsonUtility.ToJson(collection, true);
                File.WriteAllText(_savePath, json);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[MapSnapshotService] Snapshot 파일을 저장하지 못했습니다: {exception.Message}");
            }
        }
    }
}
