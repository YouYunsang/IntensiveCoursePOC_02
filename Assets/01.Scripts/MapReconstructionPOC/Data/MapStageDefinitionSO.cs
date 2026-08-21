using System.Collections.Generic;
using UnityEngine;

namespace MapReconstruction.Poc
{
    /// <summary>
    /// 하나의 누적 지도를 확장하는 한 조사 Stage의 목표, 누적 정답, 새 단서, 시작 정보를 묶는 데이터입니다.
    /// </summary>
    [CreateAssetMenu(menuName = "Map Reconstruction POC/Stage Definition", fileName = "MapStage")]
    public sealed class MapStageDefinitionSO : ScriptableObject
    {
        [SerializeField, Tooltip("스테이지 저장 및 식별에 사용하는 고유 ID입니다.")]
        private string _id = "stage_01";

        [SerializeField, Tooltip("UI에 표시할 스테이지 이름입니다.")]
        private string _displayName = "Stage 1";

        [SerializeField, TextArea(2, 5), Tooltip("테스터가 이번 문제에서 복원해야 할 목표를 설명합니다.")]
        private string _objectiveText = "단서를 읽고 지도를 복원하세요.";

        [SerializeField, Tooltip("이 Stage까지 이전 확정 지도를 모두 포함한 누적 절대 정답 지도입니다.")]
        private MapSolutionSO _solution;

        [SerializeField, Tooltip("이 Stage에서 새로 획득하는 자연어 단서 목록입니다. UI에서는 이전 Stage 단서와 누적 표시됩니다.")]
        private List<ClueDefinitionSO> _clues = new List<ClueDefinitionSO>();

        [SerializeField, Tooltip("첫 Stage 시작 시 사용할 활성 Grid Cell 목록입니다. Stage 2 이후에는 기존 누적 Grid를 유지하므로 런타임에서 다시 적용하지 않습니다.")]
        private List<Vector2Int> _initialActiveCells = new List<Vector2Int>();

        [SerializeField, Range(0f, 24f), Tooltip("스테이지 시작 시 시간 슬라이더의 기본 시각입니다.")]
        private float _initialTimeOfDay = 12f;

        public string Id => _id;
        public string DisplayName => _displayName;
        public string ObjectiveText => _objectiveText;
        public MapSolutionSO Solution => _solution;
        public IReadOnlyList<ClueDefinitionSO> Clues => _clues;
        public IReadOnlyList<Vector2Int> InitialActiveCells => _initialActiveCells;
        public float InitialTimeOfDay => _initialTimeOfDay;
        public bool IsValid => !string.IsNullOrWhiteSpace(_id) && _solution != null && _initialActiveCells != null && _initialActiveCells.Count > 0;

        /// <summary>
        /// Editor 제작 도구가 스테이지 데이터를 일관된 방식으로 설정할 때 사용합니다.
        /// </summary>
        public void Configure(
            string id,
            string displayName,
            string objectiveText,
            MapSolutionSO solution,
            IReadOnlyList<ClueDefinitionSO> clues,
            IReadOnlyList<Vector2Int> initialActiveCells,
            float initialTimeOfDay)
        {
            _id = id;
            _displayName = displayName;
            _objectiveText = objectiveText;
            _solution = solution;
            _clues = new List<ClueDefinitionSO>();
            _initialActiveCells = new List<Vector2Int>();
            _initialTimeOfDay = Mathf.Clamp(initialTimeOfDay, 0f, 24f);

            if (clues != null)
            {
                for (int i = 0; i < clues.Count; i++)
                {
                    if (clues[i] != null && !_clues.Contains(clues[i]))
                        _clues.Add(clues[i]);
                }
            }

            if (initialActiveCells != null)
            {
                for (int i = 0; i < initialActiveCells.Count; i++)
                {
                    if (!_initialActiveCells.Contains(initialActiveCells[i]))
                        _initialActiveCells.Add(initialActiveCells[i]);
                }
            }
        }
    }
}
