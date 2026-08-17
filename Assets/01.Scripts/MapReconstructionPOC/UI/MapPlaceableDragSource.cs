using UnityEngine;
using UnityEngine.EventSystems;

namespace MapReconstruction.Poc
{
    /// <summary>
    /// 팔레트 항목의 좌클릭 PointerDown을 새 배치 드래그 시작 명령으로 변환합니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapPlaceableDragSource : MonoBehaviour, IPointerDownHandler
    {
        private MapPocViewModel _viewModel;
        private string _definitionId;

        /// <summary>
        /// 이 UI 항목이 어떤 Placeable을 들게 할지 초기화합니다.
        /// </summary>
        public void Initialize(MapPocViewModel viewModel, string definitionId)
        {
            _viewModel = viewModel;
            _definitionId = definitionId;
        }

        /// <summary>
        /// 마우스 좌클릭을 누르는 즉시 오브젝트를 든 상태로 전환합니다.
        /// </summary>
        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left || _viewModel == null)
                return;

            _viewModel.BeginNewPlacementDrag(_definitionId);
        }
    }
}
