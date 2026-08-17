using UnityEngine;

namespace MapReconstruction.Poc
{
    /// <summary>
    /// 0~24시간 값을 게임에서 정한 East→West 태양 궤도와 Directional Light로 변환합니다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Light))]
    public sealed class MapSunPresenter : MonoBehaviour
    {
        private const float INTENSITY_CURVE_SCALE = 1.2f;

        private Light _sunLight;
        private MapPocSettingsSO _settings;
        private MapEventHub _eventHub;
        private GameObject _sunVisual;
        private Material _sunVisualMaterial;

        /// <summary>
        /// Inspector에서 컴포넌트를 추가하거나 Reset할 때 같은 GameObject의 Light를 미리 캐싱합니다.
        /// </summary>
        private void Reset()
        {
            _sunLight = GetComponent<Light>();
        }

        /// <summary>
        /// 런타임 AddComponent 경로에서도 Light 참조가 비어 있으면 한 번만 보완합니다.
        /// </summary>
        private void Awake()
        {
            if (_sunLight == null)
                _sunLight = GetComponent<Light>();
        }

        /// <summary>
        /// 설정과 시간 이벤트를 연결합니다.
        /// </summary>
        public void Initialize(MapPocSettingsSO settings, MapEventHub eventHub)
        {
            _settings = settings;
            _eventHub = eventHub;
            CreateSunVisual();
            _eventHub.TimeChanged += ApplyTime;
        }

        /// <summary>
        /// 시간 이벤트 구독을 해제합니다.
        /// </summary>
        private void OnDestroy()
        {
            if (_eventHub != null)
                _eventHub.TimeChanged -= ApplyTime;

            if (_sunVisual != null)
                Destroy(_sunVisual);

            if (_sunVisualMaterial != null)
                Destroy(_sunVisualMaterial);
        }

        /// <summary>
        /// 같은 시간에는 항상 같은 태양 방위, 고도, 광량이 나오도록 결정론적으로 계산합니다.
        /// </summary>
        private void ApplyTime(float timeOfDay)
        {
            if (_sunLight == null || _settings == null)
                return;

            bool isDay = timeOfDay >= _settings.SunriseTime && timeOfDay <= _settings.SunsetTime;

            if (!isDay)
            {
                _sunLight.intensity = 0f;
                RenderSettings.ambientIntensity = _settings.NightAmbientIntensity;

                if (_sunVisual != null)
                    _sunVisual.SetActive(false);

                return;
            }

            float daylightDuration = Mathf.Max(0.01f, _settings.SunsetTime - _settings.SunriseTime);
            float normalizedDay = Mathf.Clamp01((timeOfDay - _settings.SunriseTime) / daylightDuration);
            float altitude = Mathf.Sin(normalizedDay * Mathf.PI) * _settings.SunMaximumAltitude;
            float azimuth = Mathf.Lerp(_settings.SunStartAzimuth, _settings.SunEndAzimuth, normalizedDay);
            float intensityFactor = Mathf.Clamp01(Mathf.Sin(normalizedDay * Mathf.PI) * INTENSITY_CURVE_SCALE);
            Vector3 sunDirection = CalculateSunDirection(azimuth, altitude);
            Vector3 lightRayDirection = -sunDirection;

            transform.rotation = Quaternion.LookRotation(lightRayDirection, Vector3.up);
            _sunLight.intensity = _settings.SunMaximumIntensity * intensityFactor;
            RenderSettings.ambientIntensity = Mathf.Lerp(
                _settings.NightAmbientIntensity,
                _settings.DayAmbientIntensity,
                intensityFactor);

            if (_sunVisual != null)
            {
                _sunVisual.SetActive(true);
                _sunVisual.transform.localPosition = sunDirection * _settings.SunVisualDistance;
            }
        }

        /// <summary>
        /// Sun 위치용 방위각과 고도를 +X=East, +Z=North 기준 단위 벡터로 변환합니다.
        /// </summary>
        private static Vector3 CalculateSunDirection(float azimuthDegrees, float altitudeDegrees)
        {
            float azimuthRadians = azimuthDegrees * Mathf.Deg2Rad;
            float altitudeRadians = altitudeDegrees * Mathf.Deg2Rad;
            float horizontalLength = Mathf.Cos(altitudeRadians);
            Vector3 direction = new Vector3(
                Mathf.Sin(azimuthRadians) * horizontalLength,
                Mathf.Sin(altitudeRadians),
                Mathf.Cos(azimuthRadians) * horizontalLength);
            return direction.normalized;
        }

        /// <summary>
        /// 아트 리소스 없이 태양 위치를 확인할 수 있는 Unlit Sphere Primitive를 생성합니다.
        /// </summary>
        private void CreateSunVisual()
        {
            _sunVisual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _sunVisual.name = "Sun Visual";
            _sunVisual.transform.SetParent(transform.parent, false);
            _sunVisual.transform.localScale = Vector3.one * _settings.SunVisualScale;

            Collider collider = _sunVisual.GetComponent<Collider>();

            if (collider != null)
                Destroy(collider);

            Renderer renderer = _sunVisual.GetComponent<Renderer>();
            _sunVisualMaterial = RuntimeMaterialUtility.CreateUnlitMaterial("POC Sun Visual", _settings.SunVisualColor);
            renderer.sharedMaterial = _sunVisualMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

    }
}
