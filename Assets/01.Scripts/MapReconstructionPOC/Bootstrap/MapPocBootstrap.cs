using UnityEngine;
using UnityEngine.EventSystems;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace MapReconstruction.Poc
{
    /// <summary>
    /// POC의 유일한 Composition Root입니다. 시스템을 생성하고 단방향 의존성을 주입합니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapPocBootstrap : MonoBehaviour
    {
        [SerializeField, Tooltip("Grid, Camera, Sun, Drag Feedback 수치 설정입니다.")]
        private MapPocSettingsSO _settings;

        [SerializeField, Tooltip("POC에서 배치 가능한 건물/도로/물 정의 카탈로그입니다.")]
        private MapPlaceableCatalogSO _placeableCatalog;

        [SerializeField, Tooltip("테스터가 진행할 다섯 문제 스테이지 카탈로그입니다.")]
        private MapStageCatalogSO _stageCatalog;

        private MapGridPresenter _gridPresenter;
        private MapGridExpansionPresenter _gridExpansionPresenter;
        private MapPlacementPresenterFactory _placementPresenterFactory;
        private MapDragPreviewPresenter _dragPreviewPresenter;
        private MapPocViewModel _viewModel;

        /// <summary>
        /// Editor 제작 도구가 ScriptableObject 참조를 한 번에 연결할 때 사용합니다.
        /// </summary>
        public void Configure(MapPocSettingsSO settings, MapPlaceableCatalogSO placeableCatalog, MapStageCatalogSO stageCatalog)
        {
            _settings = settings;
            _placeableCatalog = placeableCatalog;
            _stageCatalog = stageCatalog;
        }

        /// <summary>
        /// Play 시작 시 SO 참조를 검증한 뒤 Runtime 시스템을 구성합니다.
        /// </summary>
        private void Awake()
        {
            if (!ValidateReferences())
            {
                enabled = false;
                return;
            }

            BuildRuntime();
        }

        /// <summary>
        /// Plain C# Service와 Runtime Presentation을 역순 참조 없이 정리합니다.
        /// </summary>
        private void OnDestroy()
        {
            _viewModel?.Dispose();
            _dragPreviewPresenter?.Dispose();
            _placementPresenterFactory?.Dispose();
            _gridExpansionPresenter?.Dispose();
            _gridPresenter?.Dispose();
        }

        /// <summary>
        /// 필수 ScriptableObject가 모두 연결되어 있는지 검사합니다.
        /// </summary>
        private bool ValidateReferences()
        {
            if (_settings == null || _placeableCatalog == null || _stageCatalog == null)
            {
                Debug.LogError("[MapPocBootstrap] Settings, PlaceableCatalog, StageCatalog 참조가 필요합니다.", this);
                return false;
            }

            if (_placeableCatalog.Definitions.Count == 0 || _stageCatalog.Count == 0)
            {
                Debug.LogError("[MapPocBootstrap] Placeable 또는 Stage Catalog가 비어 있습니다.", this);
                return false;
            }

            return true;
        }

        /// <summary>
        /// Domain → Application Service → Presentation → UI 순서로 POC 전체를 조립합니다.
        /// </summary>
        private void BuildRuntime()
        {
            MapEventHub eventHub = new MapEventHub();
            MapGridModel gridModel = new MapGridModel(_settings);
            MapPlacementRepository repository = new MapPlacementRepository(gridModel, _placeableCatalog);
            MapCommandHistory commandHistory = new MapCommandHistory();
            MapStageBaselineService baselineService = new MapStageBaselineService();
            MapStageFlowService flowService = new MapStageFlowService();
            flowService.ResetSession();
            MapEditService editService = new MapEditService(
                gridModel,
                repository,
                _placeableCatalog,
                commandHistory,
                eventHub,
                baselineService);
            MapValidationService validationService = new MapValidationService(repository, null);
            MapSnapshotService snapshotService = new MapSnapshotService(_settings.MaxSnapshotCount);
            MapTimeService timeService = new MapTimeService(eventHub);
            MapStageProgressService stageProgressService = new MapStageProgressService(_stageCatalog.Count);
            MapStageService stageService = new MapStageService(
                _stageCatalog,
                gridModel,
                repository,
                editService,
                validationService,
                timeService,
                eventHub,
                stageProgressService,
                baselineService);

            if (!stageService.Initialize())
            {
                Debug.LogError("[MapPocBootstrap] 첫 Stage 초기화에 실패했습니다.", this);
                enabled = false;
                return;
            }

            MapStageCompletionService stageCompletionService = new MapStageCompletionService(
                gridModel,
                repository,
                snapshotService,
                timeService,
                stageService,
                baselineService,
                flowService);

            _viewModel = new MapPocViewModel(
                gridModel,
                repository,
                _placeableCatalog,
                editService,
                validationService,
                snapshotService,
                timeService,
                stageService,
                stageCompletionService,
                baselineService,
                flowService,
                eventHub);

            Transform worldRoot = CreateWorldRoot();
            _gridPresenter = new MapGridPresenter(worldRoot, gridModel, _settings, eventHub);
            _gridExpansionPresenter = new MapGridExpansionPresenter(worldRoot, gridModel, _settings, eventHub);
            _placementPresenterFactory = new MapPlacementPresenterFactory(
                worldRoot,
                repository,
                _placeableCatalog,
                _settings,
                eventHub);
            _dragPreviewPresenter = new MapDragPreviewPresenter(worldRoot, _placeableCatalog, _settings, eventHub);

            CreateCamera(eventHub, _viewModel);
            CreateSun(eventHub);
            EnsureEventSystem();
            CreateUi(_viewModel);
            timeService.PublishCurrentTime();
        }

        /// <summary>
        /// 모든 Runtime 3D 표현의 부모 Transform을 생성합니다.
        /// </summary>
        private Transform CreateWorldRoot()
        {
            GameObject worldRoot = new GameObject("POC World");
            worldRoot.transform.SetParent(transform, false);
            return worldRoot.transform;
        }

        /// <summary>
        /// Main Camera와 같은 GameObject의 Camera Controller와 지도 입력 Controller를 생성합니다.
        /// </summary>
        private void CreateCamera(MapEventHub eventHub, MapPocViewModel viewModel)
        {
            GameObject cameraObject = new GameObject("Map Camera");
            cameraObject.transform.SetParent(transform, false);
            cameraObject.tag = "MainCamera";

            Camera mapCamera = cameraObject.AddComponent<Camera>();
            mapCamera.clearFlags = CameraClearFlags.SolidColor;
            mapCamera.backgroundColor = _settings.CameraBackgroundColor;
            mapCamera.nearClipPlane = _settings.CameraNearClipPlane;
            mapCamera.farClipPlane = _settings.CameraFarClipPlane;

            MapCameraController cameraController = cameraObject.AddComponent<MapCameraController>();
            cameraController.Initialize(_settings, eventHub);

            MapInteractionController interactionController = cameraObject.AddComponent<MapInteractionController>();
            interactionController.Initialize(_settings, viewModel);
        }

        /// <summary>
        /// Soft Shadow를 생성하는 Directional Light와 결정론적 Sun Presenter를 만듭니다.
        /// </summary>
        private void CreateSun(MapEventHub eventHub)
        {
            GameObject sunObject = new GameObject("Map Sun");
            sunObject.transform.SetParent(transform, false);
            Light sunLight = sunObject.AddComponent<Light>();
            sunLight.type = LightType.Directional;
            sunLight.shadows = LightShadows.Soft;
            sunLight.color = _settings.SunLightColor;
            sunLight.shadowStrength = _settings.SunShadowStrength;

            MapSunPresenter sunPresenter = sunObject.AddComponent<MapSunPresenter>();
            sunPresenter.Initialize(_settings, eventHub);
        }

        /// <summary>
        /// 현재 Scene에 EventSystem이 없을 때만 Input Module과 함께 생성합니다.
        /// </summary>
        private void EnsureEventSystem()
        {
            if (EventSystem.current != null)
                return;

            GameObject eventSystemObject = new GameObject("EventSystem");
            eventSystemObject.transform.SetParent(transform, false);
            eventSystemObject.AddComponent<EventSystem>();

#if ENABLE_INPUT_SYSTEM
            eventSystemObject.AddComponent<InputSystemUIInputModule>();
#else
            eventSystemObject.AddComponent<StandaloneInputModule>();
#endif
        }

        /// <summary>
        /// ViewModel만 참조하는 Runtime uGUI View를 생성합니다.
        /// </summary>
        private void CreateUi(MapPocViewModel viewModel)
        {
            GameObject uiObject = new GameObject("Map POC UI", typeof(RectTransform));
            uiObject.transform.SetParent(transform, false);
            MapPocView view = uiObject.AddComponent<MapPocView>();
            view.Initialize(viewModel);
        }
    }
}
