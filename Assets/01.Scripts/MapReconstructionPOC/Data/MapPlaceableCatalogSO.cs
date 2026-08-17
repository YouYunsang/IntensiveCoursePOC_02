using System.Collections.Generic;
using UnityEngine;

namespace MapReconstruction.Poc
{
    /// <summary>
    /// 런타임에서 ID로 배치물 정의를 빠르게 조회하기 위한 카탈로그입니다.
    /// </summary>
    [CreateAssetMenu(menuName = "Map Reconstruction POC/Placeable Catalog", fileName = "PlaceableCatalog")]
    public sealed class MapPlaceableCatalogSO : ScriptableObject
    {
        [SerializeField, Tooltip("POC에서 사용할 모든 배치물 정의입니다.")]
        private List<MapPlaceableDefinitionSO> _definitions = new List<MapPlaceableDefinitionSO>();

        private readonly Dictionary<string, MapPlaceableDefinitionSO> _definitionById = new Dictionary<string, MapPlaceableDefinitionSO>();

        public IReadOnlyList<MapPlaceableDefinitionSO> Definitions => _definitions;

        /// <summary>
        /// ScriptableObject가 활성화될 때 ID 조회 캐시를 구성합니다.
        /// </summary>
        private void OnEnable()
        {
            RebuildCache();
        }

        /// <summary>
        /// Editor 제작 도구가 전체 정의 목록을 설정할 때 사용합니다.
        /// </summary>
        public void Configure(IReadOnlyList<MapPlaceableDefinitionSO> definitions)
        {
            _definitions = new List<MapPlaceableDefinitionSO>();

            if (definitions != null)
            {
                for (int i = 0; i < definitions.Count; i++)
                {
                    if (definitions[i] != null)
                        _definitions.Add(definitions[i]);
                }
            }

            RebuildCache();
        }

        /// <summary>
        /// 고유 ID에 대응하는 배치물 정의를 조회합니다.
        /// </summary>
        public bool TryGetDefinition(string id, out MapPlaceableDefinitionSO definition)
        {
            definition = null;

            if (_definitionById.Count != _definitions.Count)
                RebuildCache();

            if (string.IsNullOrWhiteSpace(id))
                return false;

            return _definitionById.TryGetValue(id, out definition);
        }

        /// <summary>
        /// 현재 정의 목록을 기준으로 ID 조회 캐시를 다시 만듭니다.
        /// </summary>
        private void RebuildCache()
        {
            _definitionById.Clear();

            for (int i = 0; i < _definitions.Count; i++)
            {
                MapPlaceableDefinitionSO definition = _definitions[i];

                if (definition == null || !definition.IsValid || _definitionById.ContainsKey(definition.Id))
                    continue;

                _definitionById.Add(definition.Id, definition);
            }
        }
    }
}
