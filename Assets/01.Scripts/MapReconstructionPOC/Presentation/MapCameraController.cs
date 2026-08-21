using UnityEngine;

namespace MapReconstruction.Poc
{
    /// <summary>
    /// PC 지도 제작 화면의 Orbit, Pan, Zoom, Reset 입력만 담당합니다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class MapCameraController : MonoBehaviour
    {
        private Camera _camera;
        private MapPocSettingsSO _settings;
        private MapEventHub _eventHub;
        private Vector3 _focusPoint;
        private float _yaw;
        private float _pitch;
        private float _distance;
        private bool _isInputLocked;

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
        /// 설정과 이벤트 허브를 주입해 초기 카메라 상태를 구성합니다.
        /// </summary>
        public void Initialize(MapPocSettingsSO settings, MapEventHub eventHub)
        {
            _settings = settings;
            _eventHub = eventHub;
            _camera.fieldOfView = _settings.CameraFieldOfView;
            _eventHub.CameraResetRequested += ResetCamera;
            _eventHub.MapInputLockChanged += HandleInputLockChanged;
            ResetCamera();
        }

        /// <summary>
        /// 입력은 Update에서만 읽고 카메라 Transform을 갱신합니다.
        /// </summary>
        private void Update()
        {
            if (_camera == null || _settings == null || _isInputLocked || MapInputUtility.IsPointerOverUi())
                return;

            HandleOrbitInput();
            HandlePanInput();
            HandleZoomInput();
            ApplyTransform();
        }

        /// <summary>
        /// 이벤트 허브 구독을 해제합니다.
        /// </summary>
        private void OnDestroy()
        {
            if (_eventHub != null)
            {
                _eventHub.CameraResetRequested -= ResetCamera;
                _eventHub.MapInputLockChanged -= HandleInputLockChanged;
            }
        }

        /// <summary>
        /// 우클릭 드래그로 360도 Yaw와 제한된 Pitch Orbit을 처리합니다.
        /// </summary>
        private void HandleOrbitInput()
        {
            if (!MapInputUtility.IsRightHeld() || MapInputUtility.IsLeftHeld())
                return;

            Vector2 delta = MapInputUtility.GetPointerDelta();
            _yaw += delta.x * _settings.CameraOrbitSensitivity;
            _pitch -= delta.y * _settings.CameraOrbitSensitivity;
            _pitch = Mathf.Clamp(_pitch, _settings.CameraMinPitch, _settings.CameraMaxPitch);
        }

        /// <summary>
        /// 휠 클릭 드래그로 카메라의 지상 Focus Point를 이동합니다.
        /// </summary>
        private void HandlePanInput()
        {
            if (!MapInputUtility.IsMiddleHeld())
                return;

            Vector2 delta = MapInputUtility.GetPointerDelta();
            Vector3 right = transform.right;
            Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            float scale = _distance * _settings.CameraPanSensitivity;
            _focusPoint -= right * (delta.x * scale);
            _focusPoint -= forward * (delta.y * scale);
            _focusPoint.y = 0f;
        }

        /// <summary>
        /// 마우스 휠로 Focus Point와 카메라 사이 거리를 변경합니다.
        /// </summary>
        private void HandleZoomInput()
        {
            float scroll = MapInputUtility.GetScrollDelta();

            if (Mathf.Approximately(scroll, 0f))
                return;

            _distance -= scroll * _settings.CameraZoomSensitivity;
            _distance = Mathf.Clamp(_distance, _settings.CameraMinDistance, _settings.CameraMaxDistance);
        }

        /// <summary>
        /// 현재 Focus Point, Yaw, Pitch, Distance를 실제 Transform에 적용합니다.
        /// </summary>
        private void ApplyTransform()
        {
            Quaternion rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 offset = rotation * new Vector3(0f, 0f, -_distance);
            transform.SetPositionAndRotation(_focusPoint + offset, rotation);
        }

        /// <summary>
        /// Stage Clear Modal이 열린 동안 카메라 조작도 잠그도록 입력 잠금 상태를 보관합니다.
        /// </summary>
        private void HandleInputLockChanged(bool isLocked)
        {
            _isInputLocked = isLocked;
        }

        /// <summary>
        /// 위치, 회전, Zoom을 설정 SO의 초기값으로 모두 복원합니다.
        /// </summary>
        private void ResetCamera()
        {
            if (_settings == null)
                return;

            _focusPoint = Vector3.zero;
            _yaw = _settings.CameraInitialYaw;
            _pitch = _settings.CameraInitialPitch;
            _distance = _settings.CameraInitialDistance;
            ApplyTransform();
        }
    }
}
