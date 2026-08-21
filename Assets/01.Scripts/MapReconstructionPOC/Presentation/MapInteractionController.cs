using UnityEngine;

namespace MapReconstruction.Poc
{
    /// <summary>
    /// 지도 드래그/Drop, 우클릭 삭제, + 확장, 편집 단축키 입력을 ViewModel 명령으로 변환합니다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class MapInteractionController : MonoBehaviour
    {
        private const float RIGHT_CLICK_DRAG_THRESHOLD = 8f;

        private Camera _camera;
        private MapPocSettingsSO _settings;
        private MapPocViewModel _viewModel;
        private Plane _gridPlane;
        private Vector2 _rightPressPosition;
        private bool _rightDragDetected;

        /// <summary>
        /// Inspector Reset 시 같은 GameObject의 Camera를 캐싱합니다.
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
        /// 설정과 ViewModel을 주입하고 XZ Grid Plane을 준비합니다.
        /// </summary>
        public void Initialize(MapPocSettingsSO settings, MapPocViewModel viewModel)
        {
            _settings = settings;
            _viewModel = viewModel;
            _gridPlane = new Plane(Vector3.up, Vector3.zero);
        }

        /// <summary>
        /// 입력만 Update에서 읽고 실제 지도 변경은 ViewModel/Application Service에 위임합니다.
        /// </summary>
        private void Update()
        {
            if (_viewModel == null || _viewModel.IsMapInteractionBlocked)
                return;

            if (HandleGlobalShortcuts())
                return;

            if (_viewModel.IsHoldingObject)
            {
                HandleHeldObjectInput();
                return;
            }

            HandleRightClickDelete();
            HandleLeftPressInteraction();
        }

        /// <summary>
        /// Undo, Redo, Escape, Delete 단축키를 우선 처리합니다.
        /// </summary>
        private bool HandleGlobalShortcuts()
        {
            if (MapInputUtility.WasUndoPressedThisFrame())
            {
                _viewModel.Undo();
                return true;
            }

            if (MapInputUtility.WasRedoPressedThisFrame())
            {
                _viewModel.Redo();
                return true;
            }

            if (MapInputUtility.WasCancelPressedThisFrame())
            {
                _viewModel.CancelInteraction();
                return true;
            }

            if (!_viewModel.IsHoldingObject && MapInputUtility.WasDeletePressedThisFrame())
                _viewModel.DeleteSelected();

            return false;
        }

        /// <summary>
        /// 좌클릭을 유지해 들고 있는 동안 위치 프리뷰, 우클릭/R 회전, 좌클릭 Release Drop을 처리합니다.
        /// </summary>
        private void HandleHeldObjectInput()
        {
            if (MapInputUtility.WasRotatePressedThisFrame() || MapInputUtility.WasRightPressedThisFrame())
                _viewModel.RotateHeldObject();

            bool pointerOverUi = MapInputUtility.IsPointerOverUi();
            Vector2Int coordinate = Vector2Int.zero;
            bool hasTarget = !pointerOverUi && TryGetGridCoordinate(out coordinate);
            _viewModel.UpdateHeldTarget(hasTarget ? coordinate : Vector2Int.zero, hasTarget);

            if (!MapInputUtility.WasLeftReleasedThisFrame())
                return;

            if (hasTarget)
                _viewModel.DropHeldObject(coordinate);
            else
                _viewModel.CancelHeldObject();
        }

        /// <summary>
        /// 우클릭은 짧은 클릭일 때 오브젝트 삭제로, 드래그일 때 Camera Orbit으로 구분합니다.
        /// </summary>
        private void HandleRightClickDelete()
        {
            if (MapInputUtility.WasRightPressedThisFrame())
            {
                _rightPressPosition = MapInputUtility.GetPointerPosition();
                _rightDragDetected = false;
            }

            if (MapInputUtility.IsRightHeld())
            {
                float dragDistance = Vector2.Distance(_rightPressPosition, MapInputUtility.GetPointerPosition());

                if (dragDistance >= RIGHT_CLICK_DRAG_THRESHOLD)
                    _rightDragDetected = true;
            }

            if (!MapInputUtility.WasRightReleasedThisFrame())
                return;

            bool shouldDelete = !_rightDragDetected && !MapInputUtility.IsPointerOverUi();
            _rightDragDetected = false;

            if (shouldDelete && TryGetGridCoordinate(out Vector2Int coordinate))
                _viewModel.HandleRightClickAt(coordinate);
        }

        /// <summary>
        /// 좌클릭 시작 위치가 + 셀이면 확장하고, 배치물이면 드래그를 시작하며, 빈 셀이면 검사합니다.
        /// </summary>
        private void HandleLeftPressInteraction()
        {
            if (!MapInputUtility.WasLeftPressedThisFrame() || MapInputUtility.IsPointerOverUi())
                return;

            if (!TryGetGridCoordinate(out Vector2Int coordinate))
                return;

            if (_viewModel.TryExpandGridAt(coordinate))
                return;

            if (_viewModel.TryBeginExistingPlacementDrag(coordinate))
                return;

            _viewModel.InspectGridAt(coordinate);
        }

        /// <summary>
        /// 현재 Pointer Ray와 지도 평면의 교점을 가장 가까운 Grid Anchor 좌표로 변환합니다.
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
