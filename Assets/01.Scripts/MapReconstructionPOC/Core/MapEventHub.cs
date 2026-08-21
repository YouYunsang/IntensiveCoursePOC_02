using System;

namespace MapReconstruction.Poc
{
    /// <summary>
    /// 서로 다른 GameObject와 시스템 사이의 직접 참조를 줄이기 위한 단방향 이벤트 허브입니다.
    /// </summary>
    public sealed class MapEventHub
    {
        public event Action GridChanged;
        public event Action PlacementsChanged;
        public event Action<float> TimeChanged;
        public event Action<string> SelectionChanged;
        public event Action<MapValidationResult> ValidationCompleted;
        public event Action<MapDragPresentationState> DragPresentationChanged;
        public event Action<MapStageDefinitionSO> StageChanged;
        public event Action CameraResetRequested;
        public event Action<bool> MapInputLockChanged;

        /// <summary>
        /// 활성 Grid Cell 집합이 변경되었음을 알립니다.
        /// </summary>
        public void RaiseGridChanged() => GridChanged?.Invoke();

        /// <summary>
        /// 지도 배치 목록이나 배치 상태가 변경되었음을 알립니다.
        /// </summary>
        public void RaisePlacementsChanged() => PlacementsChanged?.Invoke();

        /// <summary>
        /// 지도 제작 시간이 변경되었음을 알립니다.
        /// </summary>
        public void RaiseTimeChanged(float timeOfDay) => TimeChanged?.Invoke(timeOfDay);

        /// <summary>
        /// 현재 선택된 배치물의 Instance ID 변경을 알립니다.
        /// </summary>
        public void RaiseSelectionChanged(string instanceId) => SelectionChanged?.Invoke(instanceId);

        /// <summary>
        /// 지도 정답 검증 결과를 UI와 Presentation 계층에 전달합니다.
        /// </summary>
        public void RaiseValidationCompleted(MapValidationResult result) => ValidationCompleted?.Invoke(result);

        /// <summary>
        /// 현재 드래그 프리뷰 상태를 3D Presentation에 전달합니다.
        /// </summary>
        public void RaiseDragPresentationChanged(MapDragPresentationState state) => DragPresentationChanged?.Invoke(state);

        /// <summary>
        /// 현재 문제 스테이지가 변경되었음을 알립니다.
        /// </summary>
        public void RaiseStageChanged(MapStageDefinitionSO stage) => StageChanged?.Invoke(stage);

        /// <summary>
        /// 카메라 위치, 회전, Zoom 초기화를 요청합니다.
        /// </summary>
        public void RaiseCameraResetRequested() => CameraResetRequested?.Invoke();

        /// <summary>
        /// Stage Clear Modal처럼 카메라와 월드 입력을 잠가야 할 때 입력 잠금 상태를 전달합니다.
        /// </summary>
        public void RaiseMapInputLockChanged(bool isLocked) => MapInputLockChanged?.Invoke(isLocked);
    }
}
