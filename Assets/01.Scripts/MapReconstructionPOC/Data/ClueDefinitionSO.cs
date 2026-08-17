using System.Collections.Generic;
using UnityEngine;

namespace MapReconstruction.Poc
{
    /// <summary>
    /// 플레이어에게는 자연어로 보이되 내부적으로 정답 요소와 연결되는 단서 데이터입니다.
    /// </summary>
    [CreateAssetMenu(menuName = "Map Reconstruction POC/Clue Definition", fileName = "ClueDefinition")]
    public sealed class ClueDefinitionSO : ScriptableObject
    {
        [SerializeField, Tooltip("세이브 및 UI 상태 추적에 사용하는 고유 ID입니다.")]
        private string _id = "clue";

        [SerializeField, TextArea(2, 6), Tooltip("플레이어가 실제로 읽고 해석할 자연어 단서입니다.")]
        private string _displayText = "단서 내용";

        [SerializeField, Tooltip("단서를 제공한 인물 또는 출처의 표시 이름입니다.")]
        private string _speaker = "증언자";

        [SerializeField, Tooltip("증언, 현장 기록, 문서 등 단서의 출처 분류를 사람이 읽기 쉬운 문자열로 기록합니다.")]
        private string _source = "증언";

        [SerializeField, Tooltip("이 단서가 직접적으로 설명하는 정답 배치 Solution ID 목록입니다.")]
        private List<string> _relatedSolutionIds = new List<string>();

        public string Id => _id;
        public string DisplayText => _displayText;
        public string Speaker => _speaker;
        public string Source => _source;
        public IReadOnlyList<string> RelatedSolutionIds => _relatedSolutionIds;

        /// <summary>
        /// Editor 제작 도구에서 단서 데이터를 초기화합니다.
        /// </summary>
        public void Configure(string id, string displayText, string speaker, string source, IReadOnlyList<string> relatedSolutionIds)
        {
            _id = id;
            _displayText = displayText;
            _speaker = speaker;
            _source = source;
            _relatedSolutionIds = new List<string>();

            if (relatedSolutionIds == null)
                return;

            for (int i = 0; i < relatedSolutionIds.Count; i++)
            {
                string solutionId = relatedSolutionIds[i];

                if (!string.IsNullOrWhiteSpace(solutionId) && !_relatedSolutionIds.Contains(solutionId))
                    _relatedSolutionIds.Add(solutionId);
            }
        }
    }
}
