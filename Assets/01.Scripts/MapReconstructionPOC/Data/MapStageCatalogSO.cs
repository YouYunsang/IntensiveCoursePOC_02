using System.Collections.Generic;
using UnityEngine;

namespace MapReconstruction.Poc
{
    /// <summary>
    /// POC의 다섯 테스트 스테이지를 순서대로 보관합니다.
    /// </summary>
    [CreateAssetMenu(menuName = "Map Reconstruction POC/Stage Catalog", fileName = "MapStageCatalog")]
    public sealed class MapStageCatalogSO : ScriptableObject
    {
        [SerializeField, Tooltip("POC에서 진행할 스테이지 목록입니다. 배열 순서가 진행 순서입니다.")]
        private List<MapStageDefinitionSO> _stages = new List<MapStageDefinitionSO>();

        public IReadOnlyList<MapStageDefinitionSO> Stages => _stages;
        public int Count => _stages.Count;

        /// <summary>
        /// Editor 제작 도구가 스테이지 목록을 한 번에 갱신할 때 사용합니다.
        /// </summary>
        public void Configure(IReadOnlyList<MapStageDefinitionSO> stages)
        {
            _stages = new List<MapStageDefinitionSO>();

            if (stages == null)
                return;

            for (int i = 0; i < stages.Count; i++)
            {
                if (stages[i] != null && stages[i].IsValid)
                    _stages.Add(stages[i]);
            }
        }

        /// <summary>
        /// 인덱스로 스테이지를 안전하게 조회합니다.
        /// </summary>
        public bool TryGetStage(int index, out MapStageDefinitionSO stage)
        {
            stage = null;

            if (index < 0 || index >= _stages.Count)
                return false;

            stage = _stages[index];
            return stage != null && stage.IsValid;
        }
    }
}
