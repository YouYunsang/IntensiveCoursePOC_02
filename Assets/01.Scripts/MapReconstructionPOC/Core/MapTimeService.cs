using UnityEngine;

namespace MapReconstruction.Poc
{
    /// <summary>
    /// 0~24시간 값을 보관하고 태양 Presentation에 결정론적으로 전달합니다.
    /// </summary>
    public sealed class MapTimeService
    {
        private readonly MapEventHub _eventHub;
        private float _timeOfDay = 12f;

        public float TimeOfDay => _timeOfDay;

        /// <summary>
        /// 시간 변경 이벤트를 전달할 이벤트 허브를 주입받습니다.
        /// </summary>
        public MapTimeService(MapEventHub eventHub)
        {
            _eventHub = eventHub;
        }

        /// <summary>
        /// 자유 Slider 입력을 0~24 범위로 보정해 지도 제작 시간을 변경합니다.
        /// </summary>
        public void SetTime(float timeOfDay)
        {
            float clampedTime = Mathf.Clamp(timeOfDay, 0f, 24f);

            if (Mathf.Approximately(_timeOfDay, clampedTime))
                return;

            _timeOfDay = clampedTime;
            _eventHub.RaiseTimeChanged(_timeOfDay);
        }

        /// <summary>
        /// 초기 구독자들이 현재 시간 상태를 받을 수 있도록 한 번 강제로 알립니다.
        /// </summary>
        public void PublishCurrentTime()
        {
            _eventHub.RaiseTimeChanged(_timeOfDay);
        }
    }
}
