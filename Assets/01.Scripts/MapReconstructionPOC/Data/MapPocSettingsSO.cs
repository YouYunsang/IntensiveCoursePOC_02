using UnityEngine;

namespace MapReconstruction.Poc
{
    /// <summary>
    /// POC에서 조정 가능한 Grid, Camera, 시간 및 연출 수치를 한 곳에서 관리합니다.
    /// </summary>
    [CreateAssetMenu(menuName = "Map Reconstruction POC/POC Settings", fileName = "MapPocSettings")]
    public sealed class MapPocSettingsSO : ScriptableObject
    {
        [Header("Grid")]
        [SerializeField, Min(0.1f), Tooltip("한 Grid 셀의 Unity 월드 크기입니다.")]
        private float _cellSize = 1.5f;

        [SerializeField, Min(1), Tooltip("게임 시작 시 활성화되는 Grid 가로 셀 수입니다.")]
        private int _initialGridWidth = 3;

        [SerializeField, Min(1), Tooltip("게임 시작 시 활성화되는 Grid 세로 셀 수입니다.")]
        private int _initialGridHeight = 3;

        [SerializeField, Range(3, 50), Tooltip("Grid가 확장될 수 있는 최대 가로 길이입니다.")]
        private int _maxGridWidth = 50;

        [SerializeField, Range(3, 50), Tooltip("Grid가 확장될 수 있는 최대 세로 길이입니다.")]
        private int _maxGridHeight = 50;

        [SerializeField, Tooltip("활성 Grid 바닥의 색상입니다.")]
        private Color _gridFillColor = new Color(0.72f, 0.71f, 0.66f, 1f);

        [SerializeField, Tooltip("Grid 경계선 색상입니다.")]
        private Color _gridLineColor = new Color(0.1f, 0.1f, 0.1f, 1f);

        [Header("Camera")]
        [SerializeField, Range(0f, 360f), Tooltip("카메라 초기 Yaw 회전값입니다.")]
        private float _cameraInitialYaw = 45f;

        [SerializeField, Range(10f, 85f), Tooltip("카메라 초기 Pitch 각도입니다.")]
        private float _cameraInitialPitch = 55f;

        [SerializeField, Range(10f, 85f), Tooltip("카메라가 내려다볼 수 있는 최소 Pitch 각도입니다.")]
        private float _cameraMinPitch = 25f;

        [SerializeField, Range(10f, 85f), Tooltip("카메라가 내려다볼 수 있는 최대 Pitch 각도입니다.")]
        private float _cameraMaxPitch = 80f;

        [SerializeField, Min(1f), Tooltip("카메라 초기 거리입니다.")]
        private float _cameraInitialDistance = 12f;

        [SerializeField, Min(1f), Tooltip("카메라 최소 Zoom 거리입니다.")]
        private float _cameraMinDistance = 4f;

        [SerializeField, Min(1f), Tooltip("카메라 최대 Zoom 거리입니다.")]
        private float _cameraMaxDistance = 40f;

        [SerializeField, Min(0.01f), Tooltip("우클릭 드래그 Orbit 감도입니다.")]
        private float _cameraOrbitSensitivity = 0.18f;

        [SerializeField, Min(0.0001f), Tooltip("휠 클릭 드래그 Pan 감도입니다.")]
        private float _cameraPanSensitivity = 0.0025f;

        [SerializeField, Min(0.0001f), Tooltip("마우스 휠 Zoom 감도입니다.")]
        private float _cameraZoomSensitivity = 0.03f;

        [SerializeField, Range(20f, 90f), Tooltip("POC 카메라의 Field Of View입니다.")]
        private float _cameraFieldOfView = 45f;

        [SerializeField, Tooltip("POC 카메라 배경색입니다.")]
        private Color _cameraBackgroundColor = new Color(0.04f, 0.04f, 0.045f, 1f);

        [SerializeField, Min(0.001f), Tooltip("POC 카메라 Near Clip Plane입니다.")]
        private float _cameraNearClipPlane = 0.05f;

        [SerializeField, Min(1f), Tooltip("POC 카메라 Far Clip Plane입니다.")]
        private float _cameraFarClipPlane = 250f;

        [Header("Sun / Time")]
        [SerializeField, Range(0f, 24f), Tooltip("태양이 떠오르는 게임 시간입니다.")]
        private float _sunriseTime = 6f;

        [SerializeField, Range(0f, 24f), Tooltip("태양이 지는 게임 시간입니다.")]
        private float _sunsetTime = 20f;

        [SerializeField, Range(1f, 89f), Tooltip("정오 부근에서 태양이 도달하는 최대 고도입니다.")]
        private float _sunMaximumAltitude = 62f;

        [SerializeField, Range(-360f, 360f), Tooltip("해 뜰 때 태양 방위각입니다. Grid East 방향을 기준으로 조정합니다.")]
        private float _sunStartAzimuth = 90f;

        [SerializeField, Range(-360f, 360f), Tooltip("해 질 때 태양 방위각입니다. Grid West 방향을 기준으로 조정합니다.")]
        private float _sunEndAzimuth = 270f;

        [SerializeField, Min(0f), Tooltip("낮 시간 Directional Light의 최대 강도입니다.")]
        private float _sunMaximumIntensity = 1.2f;

        [SerializeField, Tooltip("Directional Light의 색상입니다.")]
        private Color _sunLightColor = new Color(1f, 0.94f, 0.82f, 1f);

        [SerializeField, Range(0f, 1f), Tooltip("Directional Light 그림자 강도입니다.")]
        private float _sunShadowStrength = 0.9f;

        [SerializeField, Min(1f), Tooltip("지도 중심에서 Sun Primitive를 표시할 가상 거리입니다.")]
        private float _sunVisualDistance = 18f;

        [SerializeField, Min(0.05f), Tooltip("Sun Primitive Sphere의 지름 Scale입니다.")]
        private float _sunVisualScale = 0.8f;

        [SerializeField, Tooltip("Sun Primitive의 Unlit 표시 색상입니다.")]
        private Color _sunVisualColor = new Color(1f, 0.82f, 0.35f, 1f);

        [SerializeField, Min(0f), Tooltip("밤 시간에 완전한 암흑을 피하기 위한 최소 주변광 강도입니다.")]
        private float _nightAmbientIntensity = 0.15f;

        [SerializeField, Min(0f), Tooltip("낮 시간의 주변광 강도입니다.")]
        private float _dayAmbientIntensity = 1f;

        [Header("Feedback")]
        [SerializeField, Min(0.01f), Tooltip("잘못 배치된 물체가 붉게 변하는 한 번의 Tween 시간입니다.")]
        private float _invalidHighlightDuration = 0.2f;

        [SerializeField, Range(1, 6), Tooltip("잘못 배치된 물체의 붉은 하이라이트 반복 횟수입니다.")]
        private int _invalidHighlightLoops = 2;

        [SerializeField, Min(0f), Tooltip("선택된 배치물을 Grid 바닥에서 살짝 들어 올리는 높이입니다.")]
        private float _selectedLiftHeight = 0.08f;

        [SerializeField, Min(0.01f), Tooltip("선택 Lift Tween 시간입니다.")]
        private float _selectionTweenDuration = 0.12f;

        [SerializeField, Range(1, 10), Tooltip("런타임에 유지할 수 있는 지도 Snapshot 최대 개수입니다.")]
        private int _maxSnapshotCount = 10;

        [Header("Drag Placement")]
        [SerializeField, Range(0.3f, 1f), Tooltip("마우스로 들고 있는 배치물 프리뷰의 원본 대비 스케일입니다.")]
        private float _heldObjectScale = 0.68f;

        [SerializeField, Min(0f), Tooltip("드래그 프리뷰가 Grid 바닥에서 떠 있는 높이입니다.")]
        private float _heldObjectLiftHeight = 0.45f;

        [SerializeField, Tooltip("배치 가능한 예상 셀의 하이라이트 색상입니다.")]
        private Color _validPreviewColor = new Color(0.25f, 0.85f, 0.35f, 0.72f);

        [SerializeField, Tooltip("충돌하거나 배치 불가능한 예상 셀의 하이라이트 색상입니다.")]
        private Color _invalidPreviewColor = new Color(1f, 0.18f, 0.15f, 0.82f);

        [SerializeField, Tooltip("Grid 확장 가능 위치의 + 마커 색상입니다.")]
        private Color _gridExpansionMarkerColor = new Color(0.95f, 0.84f, 0.28f, 1f);

        public float CellSize => _cellSize;
        public int InitialGridWidth => _initialGridWidth;
        public int InitialGridHeight => _initialGridHeight;
        public int MaxGridWidth => _maxGridWidth;
        public int MaxGridHeight => _maxGridHeight;
        public Color GridFillColor => _gridFillColor;
        public Color GridLineColor => _gridLineColor;
        public float CameraInitialYaw => _cameraInitialYaw;
        public float CameraInitialPitch => _cameraInitialPitch;
        public float CameraMinPitch => _cameraMinPitch;
        public float CameraMaxPitch => _cameraMaxPitch;
        public float CameraInitialDistance => _cameraInitialDistance;
        public float CameraMinDistance => _cameraMinDistance;
        public float CameraMaxDistance => _cameraMaxDistance;
        public float CameraOrbitSensitivity => _cameraOrbitSensitivity;
        public float CameraPanSensitivity => _cameraPanSensitivity;
        public float CameraZoomSensitivity => _cameraZoomSensitivity;
        public float CameraFieldOfView => _cameraFieldOfView;
        public Color CameraBackgroundColor => _cameraBackgroundColor;
        public float CameraNearClipPlane => _cameraNearClipPlane;
        public float CameraFarClipPlane => _cameraFarClipPlane;
        public float SunriseTime => _sunriseTime;
        public float SunsetTime => _sunsetTime;
        public float SunMaximumAltitude => _sunMaximumAltitude;
        public float SunStartAzimuth => _sunStartAzimuth;
        public float SunEndAzimuth => _sunEndAzimuth;
        public float SunMaximumIntensity => _sunMaximumIntensity;
        public Color SunLightColor => _sunLightColor;
        public float SunShadowStrength => _sunShadowStrength;
        public float SunVisualDistance => _sunVisualDistance;
        public float SunVisualScale => _sunVisualScale;
        public Color SunVisualColor => _sunVisualColor;
        public float NightAmbientIntensity => _nightAmbientIntensity;
        public float DayAmbientIntensity => _dayAmbientIntensity;
        public float InvalidHighlightDuration => _invalidHighlightDuration;
        public int InvalidHighlightLoops => _invalidHighlightLoops;
        public float SelectedLiftHeight => _selectedLiftHeight;
        public float SelectionTweenDuration => _selectionTweenDuration;
        public int MaxSnapshotCount => _maxSnapshotCount;
        public float HeldObjectScale => _heldObjectScale;
        public float HeldObjectLiftHeight => _heldObjectLiftHeight;
        public Color ValidPreviewColor => _validPreviewColor;
        public Color InvalidPreviewColor => _invalidPreviewColor;
        public Color GridExpansionMarkerColor => _gridExpansionMarkerColor;

        /// <summary>
        /// Inspector에서 잘못된 범위가 입력되었을 때 런타임 규칙에 맞게 값을 보정합니다.
        /// </summary>
        private void OnValidate()
        {
            _cellSize = Mathf.Max(0.1f, _cellSize);
            _maxGridWidth = Mathf.Clamp(_maxGridWidth, 3, 50);
            _maxGridHeight = Mathf.Clamp(_maxGridHeight, 3, 50);
            _initialGridWidth = Mathf.Clamp(_initialGridWidth, 1, _maxGridWidth);
            _initialGridHeight = Mathf.Clamp(_initialGridHeight, 1, _maxGridHeight);
            _cameraMinPitch = Mathf.Clamp(_cameraMinPitch, 10f, 85f);
            _cameraMaxPitch = Mathf.Clamp(_cameraMaxPitch, _cameraMinPitch, 85f);
            _cameraInitialPitch = Mathf.Clamp(_cameraInitialPitch, _cameraMinPitch, _cameraMaxPitch);
            _cameraMinDistance = Mathf.Max(1f, _cameraMinDistance);
            _cameraMaxDistance = Mathf.Max(_cameraMinDistance, _cameraMaxDistance);
            _cameraInitialDistance = Mathf.Clamp(_cameraInitialDistance, _cameraMinDistance, _cameraMaxDistance);
            _cameraNearClipPlane = Mathf.Max(0.001f, _cameraNearClipPlane);
            _cameraFarClipPlane = Mathf.Max(_cameraNearClipPlane + 1f, _cameraFarClipPlane);
            _sunriseTime = Mathf.Clamp(_sunriseTime, 0f, 23.9f);
            _sunsetTime = Mathf.Clamp(_sunsetTime, _sunriseTime + 0.1f, 24f);
            _sunVisualDistance = Mathf.Max(1f, _sunVisualDistance);
            _sunVisualScale = Mathf.Max(0.05f, _sunVisualScale);
            _selectedLiftHeight = Mathf.Max(0f, _selectedLiftHeight);
            _maxSnapshotCount = Mathf.Clamp(_maxSnapshotCount, 1, 10);
            _heldObjectScale = Mathf.Clamp(_heldObjectScale, 0.3f, 1f);
            _heldObjectLiftHeight = Mathf.Max(0f, _heldObjectLiftHeight);
        }
    }
}
