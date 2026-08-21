using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MapReconstruction.Poc
{
    /// <summary>
    /// Snapshot의 생성 목적을 구분합니다.
    /// </summary>
    public enum MapSnapshotKind
    {
        Manual = 0,
        StageClear = 1
    }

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
        [SerializeField] private MapSnapshotKind _kind;
        [SerializeField] private string _stageId;
        [SerializeField] private int _stageNumber;
        [SerializeField] private int _contentVersion;

        public string SnapshotId => _snapshotId;
        public string DisplayName => _displayName;
        public string CreatedAt => _createdAt;
        public IReadOnlyList<Vector2Int> ActiveCells => _activeCells;
        public float TimeOfDay => _timeOfDay;
        public IReadOnlyList<MapPlacementRecord> Placements => _placements;
        public MapSnapshotKind Kind => _kind;
        public string StageId => _stageId;
        public int StageNumber => _stageNumber;
        public int ContentVersion => _contentVersion;
        public bool IsStageClear => _kind == MapSnapshotKind.StageClear;

        /// <summary>
        /// JsonUtility 역직렬화를 위해 빈 생성자를 제공합니다.
        /// </summary>
        public MapSnapshotData()
        {
        }

        /// <summary>
        /// 현재 활성 Cell, 시간, 배치 상태와 Snapshot 메타데이터를 깊은 복사하여 생성합니다.
        /// </summary>
        public MapSnapshotData(
            string snapshotId,
            string displayName,
            string createdAt,
            IReadOnlyList<Vector2Int> activeCells,
            float timeOfDay,
            IReadOnlyList<MapPlacementRecord> placements,
            MapSnapshotKind kind = MapSnapshotKind.Manual,
            string stageId = null,
            int stageNumber = 0,
            int contentVersion = 0)
        {
            _snapshotId = snapshotId;
            _displayName = displayName;
            _createdAt = createdAt;
            _activeCells = activeCells != null ? new List<Vector2Int>(activeCells) : new List<Vector2Int>();
            _timeOfDay = timeOfDay;
            _placements = new List<MapPlacementRecord>();
            _kind = kind;
            _stageId = stageId;
            _stageNumber = stageNumber;
            _contentVersion = contentVersion;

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
            return new MapSnapshotData(
                _snapshotId,
                _displayName,
                _createdAt,
                _activeCells,
                _timeOfDay,
                _placements,
                _kind,
                _stageId,
                _stageNumber,
                _contentVersion);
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
            {
                if (snapshots[i] != null)
                    _snapshots.Add(snapshots[i].CreateCopy());
            }
        }
    }

    /// <summary>
    /// 수동 Snapshot은 최대 설정 개수만큼, Stage Clear Snapshot은 Stage별 하나씩 별도로 보존합니다.
    /// Stage Clear 기록이 수동 저장 슬롯 때문에 실패하거나 삭제되지 않도록 책임을 분리합니다.
    /// </summary>
    public sealed class MapSnapshotService
    {
        private const string SNAPSHOT_FILE_NAME = "map_reconstruction_poc_snapshots.json";
        private const int CURRENT_CONTENT_VERSION = 2;

        private readonly int _maximumManualSnapshotCount;
        private readonly string _savePath;
        private readonly List<MapSnapshotData> _snapshots = new List<MapSnapshotData>();

        public IReadOnlyList<MapSnapshotData> Snapshots => _snapshots;
        public bool HasCapacity => ManualSnapshotCount < _maximumManualSnapshotCount;
        public int ManualSnapshotCount => CountSnapshots(MapSnapshotKind.Manual);
        public int StageClearSnapshotCount => CountSnapshots(MapSnapshotKind.StageClear);
        public int MaximumManualSnapshotCount => _maximumManualSnapshotCount;

        /// <summary>
        /// 수동 저장 최대 개수와 persistentDataPath의 JSON 경로를 초기화합니다.
        /// </summary>
        public MapSnapshotService(int maximumSnapshotCount)
        {
            _maximumManualSnapshotCount = Mathf.Clamp(maximumSnapshotCount, 1, 10);
            _savePath = Path.Combine(Application.persistentDataPath, SNAPSHOT_FILE_NAME);
            LoadFromDisk();
        }

        /// <summary>
        /// 현재 지도 상태를 수동 Snapshot으로 저장하고 디스크에 즉시 반영합니다.
        /// </summary>
        public bool TryCapture(
            string stageId,
            int stageNumber,
            IReadOnlyList<Vector2Int> activeCells,
            float timeOfDay,
            IReadOnlyList<MapPlacementRecord> placements,
            out MapSnapshotData createdSnapshot)
        {
            createdSnapshot = null;

            if (!HasCapacity || !HasValidActiveCells(activeCells))
                return false;

            string snapshotId = $"snapshot_{Guid.NewGuid():N}";
            string displayName = $"지도 조각 {ManualSnapshotCount + 1:00}";
            string createdAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            createdSnapshot = new MapSnapshotData(
                snapshotId,
                displayName,
                createdAt,
                activeCells,
                timeOfDay,
                placements,
                MapSnapshotKind.Manual,
                stageId,
                Mathf.Max(1, stageNumber),
                CURRENT_CONTENT_VERSION);
            _snapshots.Add(createdSnapshot);
            SaveToDisk();
            return true;
        }

        /// <summary>
        /// Stage 클리어 당시 지도를 보호된 자동 Snapshot으로 저장하며 동일 Stage 기록은 최신 클리어 결과로 갱신합니다.
        /// </summary>
        public bool TryCaptureStageClear(
            string stageId,
            int stageNumber,
            string stageDisplayName,
            IReadOnlyList<Vector2Int> activeCells,
            float timeOfDay,
            IReadOnlyList<MapPlacementRecord> placements,
            out MapSnapshotData createdSnapshot)
        {
            createdSnapshot = null;

            if (string.IsNullOrWhiteSpace(stageId) || !HasValidActiveCells(activeCells))
                return false;

            string snapshotId = $"stage_clear_{stageId}";
            string safeStageName = string.IsNullOrWhiteSpace(stageDisplayName) ? stageId : stageDisplayName;
            string displayName = $"Stage {Mathf.Max(1, stageNumber):00} 클리어 - {safeStageName}";
            string createdAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            createdSnapshot = new MapSnapshotData(
                snapshotId,
                displayName,
                createdAt,
                activeCells,
                timeOfDay,
                placements,
                MapSnapshotKind.StageClear,
                stageId,
                Mathf.Max(1, stageNumber),
                CURRENT_CONTENT_VERSION);

            int existingIndex = FindStageClearSnapshotIndex(stageId);

            if (existingIndex >= 0)
                _snapshots[existingIndex] = createdSnapshot;
            else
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
        /// 수동 Snapshot만 삭제하며 Stage Clear 자동 기록은 보호합니다.
        /// </summary>
        public bool TryDelete(int index)
        {
            if (!CanDelete(index))
                return false;

            _snapshots.RemoveAt(index);
            SaveToDisk();
            return true;
        }

        /// <summary>
        /// 선택 Snapshot이 존재하고 수동 저장인지 확인합니다.
        /// </summary>
        public bool CanDelete(int index)
        {
            return index >= 0
                && index < _snapshots.Count
                && !_snapshots[index].IsStageClear;
        }

        /// <summary>
        /// Stage Clear Snapshot은 기록 전용으로 차단하고 현재 Stage에서 만든 수동 Snapshot만 복원 가능하게 합니다.
        /// </summary>
        public bool CanLoadForStage(int index, string currentStageId)
        {
            if (index < 0 || index >= _snapshots.Count || string.IsNullOrWhiteSpace(currentStageId))
                return false;

            MapSnapshotData snapshot = _snapshots[index];
            return snapshot != null
                && !snapshot.IsStageClear
                && snapshot.ContentVersion == CURRENT_CONTENT_VERSION
                && snapshot.StageId == currentStageId;
        }

        /// <summary>
        /// Snapshot ID로 현재 목록 인덱스를 찾습니다.
        /// </summary>
        public bool TryFindIndexById(string snapshotId, out int index)
        {
            index = -1;

            if (string.IsNullOrWhiteSpace(snapshotId))
                return false;

            for (int i = 0; i < _snapshots.Count; i++)
            {
                if (_snapshots[i] != null && _snapshots[i].SnapshotId == snapshotId)
                {
                    index = i;
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// persistentDataPath에 현재 누적 지도 구조와 호환되는 Snapshot만 시작 시 복구합니다.
        /// 이전 POC 구조에서 생성된 Snapshot은 잘못된 지도를 복원하지 않도록 메모리에 로드하지 않습니다.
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

                int loadedManualCount = 0;
                HashSet<string> loadedStageIds = new HashSet<string>();

                for (int i = 0; i < collection.Snapshots.Count; i++)
                {
                    MapSnapshotData snapshot = collection.Snapshots[i];

                    if (snapshot == null
                        || snapshot.ContentVersion != CURRENT_CONTENT_VERSION
                        || !HasValidActiveCells(snapshot.ActiveCells))
                    {
                        continue;
                    }

                    if (snapshot.IsStageClear)
                    {
                        if (string.IsNullOrWhiteSpace(snapshot.StageId) || !loadedStageIds.Add(snapshot.StageId))
                            continue;

                        _snapshots.Add(snapshot);
                        continue;
                    }

                    if (loadedManualCount >= _maximumManualSnapshotCount)
                        continue;

                    _snapshots.Add(snapshot);
                    loadedManualCount++;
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

        /// <summary>
        /// 지정 종류의 Snapshot 개수를 계산합니다.
        /// </summary>
        private int CountSnapshots(MapSnapshotKind kind)
        {
            int count = 0;

            for (int i = 0; i < _snapshots.Count; i++)
            {
                if (_snapshots[i] != null && _snapshots[i].Kind == kind)
                    count++;
            }

            return count;
        }

        /// <summary>
        /// 동일 Stage의 기존 자동 클리어 Snapshot 위치를 찾습니다.
        /// </summary>
        private int FindStageClearSnapshotIndex(string stageId)
        {
            for (int i = 0; i < _snapshots.Count; i++)
            {
                MapSnapshotData snapshot = _snapshots[i];

                if (snapshot != null && snapshot.IsStageClear && snapshot.StageId == stageId)
                    return i;
            }

            return -1;
        }

        /// <summary>
        /// Snapshot이 최소 하나 이상의 활성 Grid Cell을 포함하는지 확인합니다.
        /// </summary>
        private static bool HasValidActiveCells(IReadOnlyList<Vector2Int> activeCells)
        {
            return activeCells != null && activeCells.Count > 0;
        }
    }
}
