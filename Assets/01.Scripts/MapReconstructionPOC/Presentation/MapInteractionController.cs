using UnityEngine;

namespace MapReconstruction.Poc
{
    /// <summary>
    /// 지도 클릭과 편집 단축키를 Update에서 수신해 ViewModel 명령으로 변환합니다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class MapInteractionController : MonoBehaviour
    {
        private Camera _camera;
        private MapPocSettingsSO _settings;
        private MapPocViewModel _viewModel;
        private Plane _gridPlane;

        /// <summary>
        /// Inspector에서 컴포넌트를 추가하거나 Reset할 때 같은 GameObject의 Camera를 미리 캐싱합니다.
        /// </summary>
        private void Reset()
        {
            _camera = GetComponent<Camera>();
        }

        /// <summary>
        /// 런타임 AddComponent 경로에서도 Camera 참조가 비어 있으면 한 번만 보완합니다.
        /// </summary>
        private void Awake()
        {
            if (_camera == null)
                _camera = GetComponent<Camera>();
        }

        /// <summary>
        /// 설정과 ViewModel을 주입하고 XZ 평면의 Grid 클릭 Plane을 준비합니다.
        /// </summary>
        public void Initialize(MapPocSettingsSO settings, MapPocViewModel viewModel)
        {
            _settings = settings;
            _viewModel = viewModel;
            _gridPlane = new Plane(Vector3.up, Vector3.zero);
        }

        /// <summary>
        /// 지도 편집 입력만 읽고 실제 게임 상태 변경은 ViewModel/Application Service에 위임합니다.
        /// </summary>
        private void Update()
        {
            if (_viewModel == null)
                return;

            HandleKeyboardShortcuts();

            if (!MapInputUtility.WasLeftPressedThisFrame() || MapInputUtility.IsPointerOverUi())
                return;

            if (TryGetGridCoordinate(out Vector2Int coordinate))
                _viewModel.HandleGridClick(coordinate);
        }

        /// <summary>
        /// Rotate, Move, Delete, Cancel, Undo, Redo 단축키를 각 ViewModel 명령으로 전달합니다.
        /// </summary>
        private void HandleKeyboardShortcuts()
        {
            if (MapInputUtility.WasUndoPressedThisFrame())
            {
                _viewModel.Undo();
                return;
            }

            if (MapInputUtility.WasRedoPressedThisFrame())
            {
                _viewModel.Redo();
                return;
            }

            if (MapInputUtility.WasRotatePressedThisFrame())
                _viewModel.Rotate();

            if (MapInputUtility.WasMovePressedThisFrame())
                _viewModel.BeginMove();

            if (MapInputUtility.WasDeletePressedThisFrame())
                _viewModel.DeleteSelected();

            if (MapInputUtility.WasCancelPressedThisFrame())
                _viewModel.CancelInteraction();
        }

        /// <summary>
        /// 현재 포인터 Ray와 지도 평면의 교점을 가장 가까운 Grid 셀 중심 좌표로 변환합니다.
        /// </summary>
        private bool TryGetGridCoordinate(out Vector2Int coordinate)
        {
            coordinate = Vector2Int.zero;

            if (_camera == null || _settings == null)
                return false;

            Ray ray = _camera.ScreenPointToRay(MapInputUtility.GetPointerPosition());

            if (!_gridPlane.Raycast(ray, out float enter))
                return false;

            Vector3 worldPoint = ray.GetPoint(enter);
            float cellSize = _settings.CellSize;
            coordinate = new Vector2Int(
                Mathf.FloorToInt(worldPoint.x / cellSize + 0.5f),
                Mathf.FloorToInt(worldPoint.z / cellSize + 0.5f));
            return true;
        }
    }
}
