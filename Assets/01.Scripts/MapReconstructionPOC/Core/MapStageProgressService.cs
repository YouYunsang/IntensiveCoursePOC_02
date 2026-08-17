namespace MapReconstruction.Poc
{
    /// <summary>
    /// 선형 Stage 진행 상태를 명시적으로 표현합니다.
    /// </summary>
    public enum MapStageProgressState
    {
        Locked = 0,
        Available = 1,
        Cleared = 2
    }

    /// <summary>
    /// 현재 Play Session 동안만 Stage 잠금과 클리어 상태를 관리합니다.
    /// 저장 시스템과 분리하여 향후 Save Slot에 안전하게 편입할 수 있도록 합니다.
    /// </summary>
    public sealed class MapStageProgressService
    {
        private readonly MapStageProgressState[] _states;

        public int StageCount => _states.Length;

        /// <summary>
        /// Stage 개수만큼 진행 상태를 생성하고 첫 Stage만 진입 가능하게 초기화합니다.
        /// </summary>
        public MapStageProgressService(int stageCount)
        {
            int safeStageCount = stageCount < 0 ? 0 : stageCount;
            _states = new MapStageProgressState[safeStageCount];
            ResetSession();
        }

        /// <summary>
        /// 새 Play Session 기준으로 첫 Stage만 Available, 나머지는 Locked 상태로 되돌립니다.
        /// </summary>
        public void ResetSession()
        {
            for (int i = 0; i < _states.Length; i++)
                _states[i] = MapStageProgressState.Locked;

            if (_states.Length > 0)
                _states[0] = MapStageProgressState.Available;
        }

        /// <summary>
        /// 지정 Stage의 현재 진행 상태를 반환하며 범위를 벗어나면 Locked로 취급합니다.
        /// </summary>
        public MapStageProgressState GetState(int stageIndex)
        {
            if (stageIndex < 0 || stageIndex >= _states.Length)
                return MapStageProgressState.Locked;

            return _states[stageIndex];
        }

        /// <summary>
        /// 지정 Stage가 현재 진입 가능한 상태인지 확인합니다.
        /// Cleared Stage는 과거 Stage 재진입을 막기 위해 진입 불가로 취급합니다.
        /// </summary>
        public bool CanEnter(int stageIndex)
        {
            return GetState(stageIndex) == MapStageProgressState.Available;
        }

        /// <summary>
        /// 지정 Stage가 이미 클리어된 상태인지 확인합니다.
        /// </summary>
        public bool IsCleared(int stageIndex)
        {
            return GetState(stageIndex) == MapStageProgressState.Cleared;
        }

        /// <summary>
        /// 현재 Available Stage를 Cleared로 전환하고 바로 다음 Stage만 Available로 해금합니다.
        /// </summary>
        public bool TryMarkCleared(int stageIndex)
        {
            if (!CanEnter(stageIndex))
                return false;

            _states[stageIndex] = MapStageProgressState.Cleared;
            int nextStageIndex = stageIndex + 1;

            if (nextStageIndex < _states.Length && _states[nextStageIndex] == MapStageProgressState.Locked)
                _states[nextStageIndex] = MapStageProgressState.Available;

            return true;
        }

        /// <summary>
        /// 모든 Stage가 Cleared 상태인지 확인합니다.
        /// </summary>
        public bool AreAllStagesCleared()
        {
            if (_states.Length == 0)
                return false;

            for (int i = 0; i < _states.Length; i++)
            {
                if (_states[i] != MapStageProgressState.Cleared)
                    return false;
            }

            return true;
        }
    }
}
