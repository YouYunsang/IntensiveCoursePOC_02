using System;
using UnityEngine;

namespace MapReconstruction.Poc
{
    /// <summary>
    /// GameObject와 분리된 순수 지도 배치 상태입니다.
    /// </summary>
    [Serializable]
    public sealed class MapPlacementRecord
    {
        private const string INSTANCE_ID_PREFIX = "map_";

        [SerializeField] private string _instanceId;
        [SerializeField] private string _definitionId;
        [SerializeField] private Vector2Int _anchorCoordinate;
        [SerializeField] private int _rotationQuarterTurns;

        public string InstanceId => _instanceId;
        public string DefinitionId => _definitionId;
        public Vector2Int AnchorCoordinate => _anchorCoordinate;
        public int RotationQuarterTurns => MapFootprintUtility.NormalizeRotation(_rotationQuarterTurns);
        public bool IsValid => !string.IsNullOrWhiteSpace(_instanceId) && !string.IsNullOrWhiteSpace(_definitionId);

        /// <summary>
        /// JsonUtility 역직렬화를 위해 빈 생성자를 제공합니다.
        /// </summary>
        public MapPlacementRecord()
        {
        }

        /// <summary>
        /// 새 지도 배치 상태를 생성합니다.
        /// </summary>
        public MapPlacementRecord(string definitionId, Vector2Int anchorCoordinate, int rotationQuarterTurns, string instanceId = null)
        {
            _instanceId = string.IsNullOrWhiteSpace(instanceId) ? CreateInstanceId() : instanceId;
            _definitionId = definitionId;
            _anchorCoordinate = anchorCoordinate;
            _rotationQuarterTurns = MapFootprintUtility.NormalizeRotation(rotationQuarterTurns);
        }

        /// <summary>
        /// 동일 Instance ID를 유지하면서 위치와 회전 상태를 변경합니다.
        /// </summary>
        public void SetPose(Vector2Int anchorCoordinate, int rotationQuarterTurns)
        {
            _anchorCoordinate = anchorCoordinate;
            _rotationQuarterTurns = MapFootprintUtility.NormalizeRotation(rotationQuarterTurns);
        }

        /// <summary>
        /// 저장이나 Undo에 사용할 깊은 복사본을 만듭니다.
        /// </summary>
        public MapPlacementRecord CreateCopy()
        {
            return new MapPlacementRecord(_definitionId, _anchorCoordinate, RotationQuarterTurns, _instanceId);
        }

        /// <summary>
        /// 새 배치물의 런타임 고유 ID를 생성합니다.
        /// </summary>
        private static string CreateInstanceId()
        {
            return $"{INSTANCE_ID_PREFIX}{Guid.NewGuid():N}";
        }
    }
}
