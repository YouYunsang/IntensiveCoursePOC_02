using System.Collections.Generic;

namespace MapReconstruction.Poc
{
    /// <summary>
    /// 단서 Journal의 한 항목을 UI가 ScriptableObject를 직접 해석하지 않고 표시하기 위한 읽기 전용 데이터입니다.
    /// </summary>
    public sealed class MapClueJournalEntryViewData
    {
        public string Id { get; }
        public string DisplayText { get; }
        public string Speaker { get; }
        public string Source { get; }
        public bool IsHighlighted { get; }

        /// <summary>
        /// 단서 카드 표시에 필요한 최소 문자열과 강조 상태를 복사합니다.
        /// </summary>
        public MapClueJournalEntryViewData(
            string id,
            string displayText,
            string speaker,
            string source,
            bool isHighlighted)
        {
            Id = id;
            DisplayText = displayText;
            Speaker = speaker;
            Source = source;
            IsHighlighted = isHighlighted;
        }
    }

    /// <summary>
    /// 획득한 Stage만 페이지로 열람하고 현재 페이지의 단서와 검증 강조 상태를 제공하는 UI 전용 ViewModel입니다.
    /// </summary>
    public sealed class MapClueJournalViewModel
    {
        private readonly MapStageService _stageService;
        private readonly List<MapClueJournalEntryViewData> _pageEntries = new List<MapClueJournalEntryViewData>();
        private readonly HashSet<string> _missingSolutionIdSet = new HashSet<string>();

        private int _pageStageIndex;
        private int _revision;

        public IReadOnlyList<MapClueJournalEntryViewData> PageEntries => _pageEntries;
        public int PageStageIndex => _pageStageIndex;
        public int PageStageNumber => _pageStageIndex + 1;
        public int AvailablePageCount => _stageService.CurrentStageIndex + 1;
        public int Revision => _revision;
        public bool IsCurrentStagePage => _pageStageIndex == _stageService.CurrentStageIndex;
        public bool CanSelectPreviousPage => _pageStageIndex > 0;
        public bool CanSelectNextPage => _pageStageIndex < _stageService.CurrentStageIndex;
        public string PageTitle => BuildPageTitle();
        public string PageStateLabel => IsCurrentStagePage ? "현재 조사" : "완료된 조사 기록";

        /// <summary>
        /// Stage Service를 주입받고 현재 Stage 페이지를 첫 Journal 페이지로 구성합니다.
        /// </summary>
        public MapClueJournalViewModel(MapStageService stageService)
        {
            _stageService = stageService;
            _pageStageIndex = ClampToAvailablePage(stageService.CurrentStageIndex);
            RebuildPageEntries();
        }

        /// <summary>
        /// 이전에 획득한 Stage 페이지로 한 단계 이동합니다.
        /// </summary>
        public bool TrySelectPreviousPage()
        {
            if (!CanSelectPreviousPage)
                return false;

            _pageStageIndex--;
            RebuildPageEntries();
            return true;
        }

        /// <summary>
        /// 이미 획득한 범위 안에서 다음 Stage 페이지로 한 단계 이동합니다.
        /// </summary>
        public bool TrySelectNextPage()
        {
            if (!CanSelectNextPage)
                return false;

            _pageStageIndex++;
            RebuildPageEntries();
            return true;
        }

        /// <summary>
        /// 새 Stage가 시작되면 Journal을 새로 획득한 현재 Stage 페이지로 자동 이동합니다.
        /// </summary>
        public void FollowCurrentStage()
        {
            _missingSolutionIdSet.Clear();
            _pageStageIndex = ClampToAvailablePage(_stageService.CurrentStageIndex);
            RebuildPageEntries();
        }

        /// <summary>
        /// 현재 검증에서 누락된 Solution과 연결된 단서를 강조하고 현재 Stage 페이지를 자동으로 엽니다.
        /// </summary>
        public void ApplyValidationResult(MapValidationResult result)
        {
            _missingSolutionIdSet.Clear();

            for (int i = 0; i < result.MissingSolutionIds.Count; i++)
                _missingSolutionIdSet.Add(result.MissingSolutionIds[i]);

            _pageStageIndex = ClampToAvailablePage(_stageService.CurrentStageIndex);
            RebuildPageEntries();
        }

        /// <summary>
        /// 현재 페이지 Stage의 단서만 복사하며 누락된 Solution과 연결된 항목에 강조 상태를 계산합니다.
        /// </summary>
        private void RebuildPageEntries()
        {
            _pageEntries.Clear();

            if (!_stageService.TryGetStage(_pageStageIndex, out MapStageDefinitionSO stage) || stage == null)
            {
                _revision++;
                return;
            }

            for (int clueIndex = 0; clueIndex < stage.Clues.Count; clueIndex++)
            {
                ClueDefinitionSO clue = stage.Clues[clueIndex];

                if (clue == null)
                    continue;

                _pageEntries.Add(new MapClueJournalEntryViewData(
                    clue.Id,
                    clue.DisplayText,
                    clue.Speaker,
                    clue.Source,
                    IsHighlighted(clue)));
            }

            _revision++;
        }

        /// <summary>
        /// 단서가 현재 검증에서 누락된 Solution 중 하나와 연결되어 있는지 검사합니다.
        /// </summary>
        private bool IsHighlighted(ClueDefinitionSO clue)
        {
            for (int relationIndex = 0; relationIndex < clue.RelatedSolutionIds.Count; relationIndex++)
            {
                if (_missingSolutionIdSet.Contains(clue.RelatedSolutionIds[relationIndex]))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// 아직 획득하지 않은 Stage를 페이지로 선택하지 않도록 현재 진행 범위 안으로 보정합니다.
        /// </summary>
        private int ClampToAvailablePage(int stageIndex)
        {
            int maxAvailableIndex = _stageService.CurrentStageIndex;

            if (maxAvailableIndex < 0)
                return 0;

            if (stageIndex < 0)
                return 0;

            return stageIndex > maxAvailableIndex ? maxAvailableIndex : stageIndex;
        }

        /// <summary>
        /// 페이지 번호, 획득한 페이지 수, Stage 이름을 한 줄 제목으로 구성합니다.
        /// </summary>
        private string BuildPageTitle()
        {
            if (!_stageService.TryGetStage(_pageStageIndex, out MapStageDefinitionSO stage) || stage == null)
                return "조사 기록";

            return $"STAGE {PageStageNumber:00} / {_stageService.StageCount:00}  ·  {stage.DisplayName}";
        }
    }
}
