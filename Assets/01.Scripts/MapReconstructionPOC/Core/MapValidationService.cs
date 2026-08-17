using System.Collections.Generic;

namespace MapReconstruction.Poc
{
    /// <summary>
    /// 지도 검증 결과와 잘못 배치된 Instance, 누락된 Solution 목록을 전달합니다.
    /// </summary>
    public sealed class MapValidationResult
    {
        private readonly List<string> _invalidPlacementIds;
        private readonly List<string> _missingSolutionIds;

        public bool IsSuccess => _invalidPlacementIds.Count == 0 && _missingSolutionIds.Count == 0;
        public IReadOnlyList<string> InvalidPlacementIds => _invalidPlacementIds;
        public IReadOnlyList<string> MissingSolutionIds => _missingSolutionIds;

        /// <summary>
        /// 검증 과정에서 계산된 두 오류 목록을 보관합니다.
        /// </summary>
        public MapValidationResult(List<string> invalidPlacementIds, List<string> missingSolutionIds)
        {
            _invalidPlacementIds = invalidPlacementIds ?? new List<string>();
            _missingSolutionIds = missingSolutionIds ?? new List<string>();
        }
    }

    /// <summary>
    /// POC 규칙에 따라 종류 + Anchor 좌표 + 90도 회전을 정답 지도와 정확히 비교합니다.
    /// </summary>
    public sealed class MapValidationService
    {
        private readonly MapPlacementRepository _repository;
        private MapSolutionSO _solution;

        /// <summary>
        /// 현재 플레이어 지도와 절대 정답 데이터를 주입받습니다.
        /// </summary>
        public MapValidationService(MapPlacementRepository repository, MapSolutionSO solution)
        {
            _repository = repository;
            _solution = solution;
        }

        /// <summary>
        /// 스테이지 전환 시 검증 대상 정답 지도를 교체합니다.
        /// </summary>
        public void SetSolution(MapSolutionSO solution)
        {
            _solution = solution;
        }

        /// <summary>
        /// 플레이어 배치와 정답 항목을 일대일로 매칭하여 오류를 계산합니다.
        /// </summary>
        public MapValidationResult Validate()
        {
            if (_solution == null)
                return new MapValidationResult(new List<string>(), new List<string>());

            IReadOnlyList<MapSolutionSO.Entry> solutionEntries = _solution.Entries;
            IReadOnlyList<MapPlacementRecord> playerPlacements = _repository.Placements;
            bool[] matchedSolutions = new bool[solutionEntries.Count];
            List<string> invalidPlacementIds = new List<string>();
            List<string> missingSolutionIds = new List<string>();

            for (int playerIndex = 0; playerIndex < playerPlacements.Count; playerIndex++)
            {
                MapPlacementRecord player = playerPlacements[playerIndex];
                int matchedIndex = FindMatchingSolution(player, solutionEntries, matchedSolutions);

                if (matchedIndex >= 0)
                    matchedSolutions[matchedIndex] = true;
                else
                    invalidPlacementIds.Add(player.InstanceId);
            }

            for (int solutionIndex = 0; solutionIndex < solutionEntries.Count; solutionIndex++)
            {
                if (!matchedSolutions[solutionIndex])
                    missingSolutionIds.Add(solutionEntries[solutionIndex].SolutionId);
            }

            return new MapValidationResult(invalidPlacementIds, missingSolutionIds);
        }

        /// <summary>
        /// 아직 사용되지 않은 정답 중 플레이어 배치와 정확히 일치하는 항목을 찾습니다.
        /// </summary>
        private static int FindMatchingSolution(
            MapPlacementRecord player,
            IReadOnlyList<MapSolutionSO.Entry> solutionEntries,
            IReadOnlyList<bool> matchedSolutions)
        {
            for (int i = 0; i < solutionEntries.Count; i++)
            {
                if (matchedSolutions[i])
                    continue;

                MapSolutionSO.Entry solution = solutionEntries[i];

                if (solution.Definition == null)
                    continue;

                if (solution.Definition.Id != player.DefinitionId)
                    continue;

                if (solution.AnchorCoordinate != player.AnchorCoordinate)
                    continue;

                if (solution.RotationQuarterTurns != player.RotationQuarterTurns)
                    continue;

                return i;
            }

            return -1;
        }
    }
}
