namespace MapReconstruction.Poc
{
    /// <summary>
    /// 한 Stage를 푸는 중인지, 클리어 확인을 기다리는지, 전체 완료 상태인지 명시적으로 표현합니다.
    /// </summary>
    public enum MapStageFlowState
    {
        Playing = 0,
        ClearedAwaitingContinue = 1,
        Completed = 2
    }

    /// <summary>
    /// Stage 클리어 Modal과 최종 완료 상태를 bool 조합 없이 관리합니다.
    /// </summary>
    public sealed class MapStageFlowService
    {
        public MapStageFlowState State { get; private set; } = MapStageFlowState.Playing;
        public bool IsAwaitingContinue => State == MapStageFlowState.ClearedAwaitingContinue;
        public bool IsCompleted => State == MapStageFlowState.Completed;
        public bool CanEditMap => State == MapStageFlowState.Playing;

        /// <summary>
        /// 새 Play Session을 정상 플레이 상태로 초기화합니다.
        /// </summary>
        public void ResetSession()
        {
            State = MapStageFlowState.Playing;
        }

        /// <summary>
        /// 정답 검증 성공 후 사용자의 다음 Stage 확인 입력을 기다리는 상태로 전환합니다.
        /// </summary>
        public bool TryEnterAwaitingContinue()
        {
            if (State != MapStageFlowState.Playing)
                return false;

            State = MapStageFlowState.ClearedAwaitingContinue;
            return true;
        }

        /// <summary>
        /// 다음 Stage 진입이 완료되면 다시 편집 가능한 플레이 상태로 전환합니다.
        /// </summary>
        public bool TryResumePlaying()
        {
            if (State != MapStageFlowState.ClearedAwaitingContinue)
                return false;

            State = MapStageFlowState.Playing;
            return true;
        }

        /// <summary>
        /// 마지막 Stage의 확인 버튼을 누르면 전체 완료 상태로 전환합니다.
        /// </summary>
        public bool TryCompleteAllStages()
        {
            if (State != MapStageFlowState.ClearedAwaitingContinue)
                return false;

            State = MapStageFlowState.Completed;
            return true;
        }
    }
}
