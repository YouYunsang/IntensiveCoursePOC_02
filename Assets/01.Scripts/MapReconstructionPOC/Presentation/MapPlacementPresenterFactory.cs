using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Rendering;

namespace MapReconstruction.Poc
{
    /// <summary>
    /// 순수 배치 데이터를 Primitive 기반 3D 표현으로 동기화하고 선택/오류 연출을 담당합니다.
    /// </summary>
    public sealed class MapPlacementPresenterFactory : IDisposable
    {
        private readonly MapPlacementRepository _repository;
        private readonly MapPlaceableCatalogSO _catalog;
        private readonly MapPocSettingsSO _settings;
        private readonly MapEventHub _eventHub;
        private readonly Transform _root;
        private readonly Material _sharedLitMaterial;
        private readonly Dictionary<string, MapPlacementPresenter> _presenterById = new Dictionary<string, MapPlacementPresenter>();
        private readonly HashSet<string> _aliveIds = new HashSet<string>();

        /// <summary>
        /// 저장소 변경을 구독하고 공유 Material 하나로 모든 Primitive 배치물을 관리합니다.
        /// </summary>
        public MapPlacementPresenterFactory(
            Transform parent,
            MapPlacementRepository repository,
            MapPlaceableCatalogSO catalog,
            MapPocSettingsSO settings,
            MapEventHub eventHub)
        {
            _repository = repository;
            _catalog = catalog;
            _settings = settings;
            _eventHub = eventHub;

            GameObject rootObject = new GameObject("Map Placement Presentation");
            rootObject.transform.SetParent(parent, false);
            _root = rootObject.transform;
            _sharedLitMaterial = RuntimeMaterialUtility.CreateLitMaterial("POC Shared Placeable Material");

            _eventHub.PlacementsChanged += Refresh;
            _eventHub.SelectionChanged += HandleSelectionChanged;
            _eventHub.ValidationCompleted += HandleValidationCompleted;
            _eventHub.DragPresentationChanged += HandleDragPresentationChanged;
            Refresh();
        }

        /// <summary>
        /// 이벤트 구독, Presenter, 공유 Material을 정리합니다.
        /// </summary>
        public void Dispose()
        {
            _eventHub.PlacementsChanged -= Refresh;
            _eventHub.SelectionChanged -= HandleSelectionChanged;
            _eventHub.ValidationCompleted -= HandleValidationCompleted;
            _eventHub.DragPresentationChanged -= HandleDragPresentationChanged;

            foreach (KeyValuePair<string, MapPlacementPresenter> pair in _presenterById)
                pair.Value.Dispose();

            _presenterById.Clear();

            if (_sharedLitMaterial != null)
                UnityEngine.Object.Destroy(_sharedLitMaterial);

            if (_root != null)
                UnityEngine.Object.Destroy(_root.gameObject);
        }

        /// <summary>
        /// 현재 Repository와 Presenter Dictionary를 Instance ID 기준으로 증분 동기화합니다.
        /// </summary>
        private void Refresh()
        {
            _aliveIds.Clear();
            IReadOnlyList<MapPlacementRecord> placements = _repository.Placements;

            for (int i = 0; i < placements.Count; i++)
            {
                MapPlacementRecord placement = placements[i];
                _aliveIds.Add(placement.InstanceId);

                if (!_catalog.TryGetDefinition(placement.DefinitionId, out MapPlaceableDefinitionSO definition))
                    continue;

                if (!_presenterById.TryGetValue(placement.InstanceId, out MapPlacementPresenter presenter))
                {
                    presenter = new MapPlacementPresenter(_root, placement, definition, _settings, _sharedLitMaterial);
                    _presenterById.Add(placement.InstanceId, presenter);
                }
                else
                {
                    presenter.Refresh(placement, definition);
                }
            }

            RemoveStalePresenters();
        }

        /// <summary>
        /// Repository에서 사라진 배치물 Presenter를 제거합니다.
        /// </summary>
        private void RemoveStalePresenters()
        {
            List<string> removeIds = null;

            foreach (KeyValuePair<string, MapPlacementPresenter> pair in _presenterById)
            {
                if (_aliveIds.Contains(pair.Key))
                    continue;

                removeIds ??= new List<string>();
                removeIds.Add(pair.Key);
            }

            if (removeIds == null)
                return;

            for (int i = 0; i < removeIds.Count; i++)
            {
                string instanceId = removeIds[i];
                _presenterById[instanceId].Dispose();
                _presenterById.Remove(instanceId);
            }
        }

        /// <summary>
        /// 선택 변경을 모든 Presenter에 전달하여 선택 Lift 연출을 갱신합니다.
        /// </summary>
        private void HandleSelectionChanged(string selectedInstanceId)
        {
            foreach (KeyValuePair<string, MapPlacementPresenter> pair in _presenterById)
                pair.Value.SetSelected(pair.Key == selectedInstanceId);
        }

        /// <summary>
        /// 검증 결과에서 잘못 배치된 모든 오브젝트를 DOTween으로 동시에 붉게 점멸시킵니다.
        /// </summary>
        private void HandleValidationCompleted(MapValidationResult result)
        {
            IReadOnlyList<string> invalidIds = result.InvalidPlacementIds;

            for (int i = 0; i < invalidIds.Count; i++)
            {
                if (_presenterById.TryGetValue(invalidIds[i], out MapPlacementPresenter presenter))
                    presenter.PlayInvalidHighlight();
            }
        }

        /// <summary>
        /// 기존 배치물을 드래그로 들었을 때 원래 위치의 표현을 숨기고 Ghost만 보이게 합니다.
        /// </summary>
        private void HandleDragPresentationChanged(MapDragPresentationState state)
        {
            string sourceInstanceId = state != null && state.IsActive ? state.SourceInstanceId : null;

            foreach (KeyValuePair<string, MapPlacementPresenter> pair in _presenterById)
                pair.Value.SetDragSource(!string.IsNullOrWhiteSpace(sourceInstanceId) && pair.Key == sourceInstanceId);
        }

        /// <summary>
        /// 배치물 하나의 Primitive, MaterialPropertyBlock, Tween 수명을 캡슐화합니다.
        /// </summary>
        private sealed class MapPlacementPresenter : IDisposable
        {
            private const float CELL_GAP_RATIO = 0.08f;
            private const float ROAD_HEIGHT_FACTOR = 0.12f;
            private const float WATER_HEIGHT_FACTOR = 0.06f;
            private const float ROAD_WIDTH_RATIO = 0.42f;
            private const float ROAD_LENGTH_RATIO = 0.9f;
            private const float GROUND_CLEARANCE = 0.012f;
            private const float QUARTER_TURN_DEGREES = 90f;
            private const float MARKER_HEIGHT_RATIO = 0.08f;
            private const float MARKER_WIDTH_RATIO = 0.16f;
            private const float MARKER_LENGTH_RATIO = 0.35f;
            private const float MARKER_FORWARD_OFFSET_RATIO = 0.27f;
            private const float DOOR_WIDTH_RATIO = 0.24f;
            private const float DOOR_HEIGHT_RATIO = 0.52f;
            private const float DOOR_DEPTH_RATIO = 0.045f;
            private const float DOOR_FACE_CLEARANCE_RATIO = 0.008f;

            private readonly MapPocSettingsSO _settings;
            private readonly Material _sharedMaterial;
            private readonly GameObject _root;
            private readonly List<Renderer> _renderers = new List<Renderer>(8);
            private readonly List<Transform> _cellTransforms = new List<Transform>(8);
            private readonly MaterialPropertyBlock _propertyBlock = new MaterialPropertyBlock();
            private readonly List<Vector2Int> _coordinateBuffer = new List<Vector2Int>(16);

            private string _definitionId;
            private Vector2Int _anchorCoordinate;
            private int _rotationQuarterTurns;
            private Color _baseColor;
            private Color _displayColor;
            private Transform _directionMarkerTransform;
            private Tween _selectionTween;
            private Tween _invalidTween;

            /// <summary>
            /// 새 배치물 Root를 만들고 현재 데이터로 Primitive 표현을 구축합니다.
            /// </summary>
            public MapPlacementPresenter(
                Transform parent,
                MapPlacementRecord placement,
                MapPlaceableDefinitionSO definition,
                MapPocSettingsSO settings,
                Material sharedMaterial)
            {
                _settings = settings;
                _sharedMaterial = sharedMaterial;
                _root = new GameObject($"Placement_{placement.InstanceId}");
                _root.transform.SetParent(parent, false);
                Rebuild(placement, definition);
            }

            /// <summary>
            /// Definition 변경은 재구성하고, 일반 이동/회전은 기존 Primitive Transform만 갱신합니다.
            /// </summary>
            public void Refresh(MapPlacementRecord placement, MapPlaceableDefinitionSO definition)
            {
                bool poseChanged = _anchorCoordinate != placement.AnchorCoordinate
                    || _rotationQuarterTurns != placement.RotationQuarterTurns;
                bool definitionChanged = _definitionId != placement.DefinitionId;

                if (definitionChanged)
                {
                    Rebuild(placement, definition);
                    return;
                }

                if (poseChanged)
                    UpdatePose(placement, definition);
            }

            /// <summary>
            /// 선택 여부에 따라 DOTween으로 배치물을 살짝 들어 올리는 연출을 적용합니다.
            /// </summary>
            public void SetSelected(bool selected)
            {
                _selectionTween?.Kill();
                float targetY = selected ? _settings.SelectedLiftHeight : 0f;
                _selectionTween = _root.transform
                    .DOLocalMoveY(targetY, _settings.SelectionTweenDuration)
                    .SetEase(Ease.OutQuad);
            }

            /// <summary>
            /// 드래그 원본은 월드에서 숨겨 중복 표시를 막고 종료 시 다시 표시합니다.
            /// </summary>
            public void SetDragSource(bool isDragSource)
            {
                if (_root != null)
                    _root.SetActive(!isDragSource);
            }

            /// <summary>
            /// 정답과 불일치한 배치물을 붉은색으로 반복 점멸한 뒤 원래 색상으로 복구합니다.
            /// </summary>
            public void PlayInvalidHighlight()
            {
                _invalidTween?.Kill();
                _displayColor = _baseColor;
                ApplyColor(_displayColor);

                Sequence sequence = DOTween.Sequence();
                sequence.Append(DOTween.To(
                    () => _displayColor,
                    value =>
                    {
                        _displayColor = value;
                        ApplyColor(_displayColor);
                    },
                    Color.red,
                    _settings.InvalidHighlightDuration));
                sequence.Append(DOTween.To(
                    () => _displayColor,
                    value =>
                    {
                        _displayColor = value;
                        ApplyColor(_displayColor);
                    },
                    _baseColor,
                    _settings.InvalidHighlightDuration));
                sequence.SetLoops(_settings.InvalidHighlightLoops);
                _invalidTween = sequence;
            }

            /// <summary>
            /// Tween과 Runtime Primitive Root를 정리합니다.
            /// </summary>
            public void Dispose()
            {
                _selectionTween?.Kill();
                _invalidTween?.Kill();

                if (_root != null)
                    UnityEngine.Object.Destroy(_root);
            }

            /// <summary>
            /// Footprint 회전 결과를 기반으로 셀별 Cube와 방향 마커를 다시 만듭니다.
            /// </summary>
            private void Rebuild(MapPlacementRecord placement, MapPlaceableDefinitionSO definition)
            {
                _selectionTween?.Kill();
                _invalidTween?.Kill();
                ClearChildren();

                _definitionId = placement.DefinitionId;
                _anchorCoordinate = placement.AnchorCoordinate;
                _rotationQuarterTurns = placement.RotationQuarterTurns;
                _baseColor = definition.BaseColor;
                _displayColor = _baseColor;

                MapFootprintUtility.GetOccupiedCoordinates(definition, placement.AnchorCoordinate, placement.RotationQuarterTurns, _coordinateBuffer);

                for (int i = 0; i < _coordinateBuffer.Count; i++)
                    CreateCellPrimitive(_coordinateBuffer[i], definition, placement.RotationQuarterTurns);

                if (definition.ShowDirectionMarker)
                    CreateDirectionMarker(placement, definition);

                ApplyColor(_displayColor);
            }

            /// <summary>
            /// Definition이 동일한 이동/회전에서는 Primitive를 재생성하지 않고 Transform만 갱신합니다.
            /// </summary>
            private void UpdatePose(MapPlacementRecord placement, MapPlaceableDefinitionSO definition)
            {
                _anchorCoordinate = placement.AnchorCoordinate;
                _rotationQuarterTurns = placement.RotationQuarterTurns;
                MapFootprintUtility.GetOccupiedCoordinates(definition, placement.AnchorCoordinate, placement.RotationQuarterTurns, _coordinateBuffer);

                if (_coordinateBuffer.Count != _cellTransforms.Count)
                {
                    Rebuild(placement, definition);
                    return;
                }

                for (int i = 0; i < _coordinateBuffer.Count; i++)
                    ApplyCellTransform(_cellTransforms[i], _coordinateBuffer[i], definition, placement.RotationQuarterTurns);

                if (_directionMarkerTransform != null)
                    ApplyDirectionMarkerTransform(_directionMarkerTransform, placement, definition);
            }

            /// <summary>
            /// 한 점유 셀을 카테고리 높이에 맞는 Cube Primitive로 표현합니다.
            /// </summary>
            private void CreateCellPrimitive(Vector2Int coordinate, MapPlaceableDefinitionSO definition, int rotationQuarterTurns)
            {
                GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.name = $"Cell_{coordinate.x}_{coordinate.y}";
                cube.transform.SetParent(_root.transform, false);
                ApplyCellTransform(cube.transform, coordinate, definition, rotationQuarterTurns);

                Collider collider = cube.GetComponent<Collider>();

                if (collider != null)
                    UnityEngine.Object.Destroy(collider);

                Renderer renderer = cube.GetComponent<Renderer>();
                renderer.sharedMaterial = _sharedMaterial;
                renderer.shadowCastingMode = definition.Category == MapPlaceableCategory.Water
                    ? ShadowCastingMode.Off
                    : ShadowCastingMode.On;
                renderer.receiveShadows = true;
                _renderers.Add(renderer);
                _cellTransforms.Add(cube.transform);
            }

            /// <summary>
            /// 건물은 외벽 출입구를, 기타 회전 가능 배치물은 방향 마커를 생성합니다.
            /// </summary>
            private void CreateDirectionMarker(MapPlacementRecord placement, MapPlaceableDefinitionSO definition)
            {
                GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
                marker.name = definition.Category == MapPlaceableCategory.Building
                    ? "Door Marker"
                    : "Direction Marker";
                marker.transform.SetParent(_root.transform, false);
                ApplyDirectionMarkerTransform(marker.transform, placement, definition);

                Collider collider = marker.GetComponent<Collider>();

                if (collider != null)
                    UnityEngine.Object.Destroy(collider);

                Renderer renderer = marker.GetComponent<Renderer>();
                renderer.sharedMaterial = _sharedMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.On;
                renderer.receiveShadows = true;
                _renderers.Add(renderer);
                _directionMarkerTransform = marker.transform;
            }

            /// <summary>
            /// 셀 Primitive의 위치, 크기, 도로 방향을 현재 논리 Pose에서 계산합니다.
            /// </summary>
            private void ApplyCellTransform(Transform cellTransform, Vector2Int coordinate, MapPlaceableDefinitionSO definition, int rotationQuarterTurns)
            {
                float cellSize = _settings.CellSize;
                float horizontalSize = cellSize * (1f - CELL_GAP_RATIO);
                float height = ResolveVisualHeight(definition, cellSize);
                float sizeX = horizontalSize;
                float sizeZ = horizontalSize;
                float rotationY = 0f;

                if (definition.Category == MapPlaceableCategory.Road)
                {
                    sizeX = horizontalSize * ROAD_WIDTH_RATIO;
                    sizeZ = horizontalSize * ROAD_LENGTH_RATIO;
                    rotationY = MapFootprintUtility.NormalizeRotation(rotationQuarterTurns) * QUARTER_TURN_DEGREES;
                }

                Vector3 center = GridToWorld(coordinate);
                center.y = height * 0.5f + GROUND_CLEARANCE;
                cellTransform.localPosition = center;
                cellTransform.localRotation = Quaternion.Euler(0f, rotationY, 0f);
                cellTransform.localScale = new Vector3(sizeX, height, sizeZ);
            }

            /// <summary>
            /// 건물은 외벽 출입구로, 기타 배치물은 기존 방향 마커 방식으로 Pose를 갱신합니다.
            /// </summary>
            private void ApplyDirectionMarkerTransform(Transform markerTransform, MapPlacementRecord placement, MapPlaceableDefinitionSO definition)
            {
                if (definition.Category == MapPlaceableCategory.Building)
                {
                    ApplyBuildingDoorTransform(markerTransform, placement, definition);
                    return;
                }

                float cellSize = _settings.CellSize;
                float visualHeight = ResolveVisualHeight(definition, cellSize);
                Vector2Int direction2D = MapFootprintUtility.DirectionToVector(
                    MapFootprintUtility.RotationToDirection(placement.RotationQuarterTurns));
                Vector3 direction = new Vector3(direction2D.x, 0f, direction2D.y);
                Vector3 anchorWorld = GridToWorld(placement.AnchorCoordinate);
                Vector3 markerPosition = anchorWorld + direction * (cellSize * MARKER_FORWARD_OFFSET_RATIO);
                markerPosition.y = visualHeight + cellSize * MARKER_HEIGHT_RATIO;
                markerTransform.localPosition = markerPosition;
                markerTransform.localRotation = Quaternion.Euler(0f, placement.RotationQuarterTurns * QUARTER_TURN_DEGREES, 0f);
                markerTransform.localScale = new Vector3(
                    cellSize * MARKER_WIDTH_RATIO,
                    cellSize * MARKER_HEIGHT_RATIO,
                    cellSize * MARKER_LENGTH_RATIO);
            }

            /// <summary>
            /// 건물의 진행 방향을 따라 Footprint 외곽 셀을 찾고 해당 외벽에 수직 출입구 Primitive를 배치합니다.
            /// </summary>
            private void ApplyBuildingDoorTransform(
                Transform doorTransform,
                MapPlacementRecord placement,
                MapPlaceableDefinitionSO definition)
            {
                float cellSize = _settings.CellSize;
                float visualHeight = ResolveVisualHeight(definition, cellSize);
                float horizontalSize = cellSize * (1f - CELL_GAP_RATIO);
                float doorWidth = cellSize * DOOR_WIDTH_RATIO;
                float doorHeight = Mathf.Min(cellSize * DOOR_HEIGHT_RATIO, visualHeight * 0.72f);
                float doorDepth = cellSize * DOOR_DEPTH_RATIO;
                Vector2Int direction2D = MapFootprintUtility.DirectionToVector(
                    MapFootprintUtility.RotationToDirection(placement.RotationQuarterTurns));
                Vector2Int doorCell = ResolveDoorBoundaryCell(placement.AnchorCoordinate, direction2D);
                Vector3 direction = new Vector3(direction2D.x, 0f, direction2D.y);
                float faceOffset = horizontalSize * 0.5f
                    + doorDepth * 0.5f
                    + cellSize * DOOR_FACE_CLEARANCE_RATIO;
                Vector3 doorPosition = GridToWorld(doorCell) + direction * faceOffset;
                doorPosition.y = GROUND_CLEARANCE + doorHeight * 0.5f;

                doorTransform.localPosition = doorPosition;
                doorTransform.localRotation = Quaternion.Euler(
                    0f,
                    MapFootprintUtility.NormalizeRotation(placement.RotationQuarterTurns) * QUARTER_TURN_DEGREES,
                    0f);
                doorTransform.localScale = new Vector3(doorWidth, doorHeight, doorDepth);
            }

            /// <summary>
            /// Anchor에서 건물이 바라보는 방향으로 이동하며 같은 건물 셀이 끝나는 가장 바깥 셀을 반환합니다.
            /// </summary>
            private Vector2Int ResolveDoorBoundaryCell(Vector2Int anchorCoordinate, Vector2Int direction)
            {
                Vector2Int current = anchorCoordinate;

                while (ContainsCoordinate(_coordinateBuffer, current + direction))
                    current += direction;

                return current;
            }

            /// <summary>
            /// 현재 회전된 Footprint 좌표 버퍼에 지정 좌표가 포함되어 있는지 검사합니다.
            /// </summary>
            private static bool ContainsCoordinate(IReadOnlyList<Vector2Int> coordinates, Vector2Int target)
            {
                for (int i = 0; i < coordinates.Count; i++)
                {
                    if (coordinates[i] == target)
                        return true;
                }

                return false;
            }

            /// <summary>
            /// 카테고리별 POC 바닥 타일 높이와 건물 정의 높이를 결정합니다.
            /// </summary>
            private static float ResolveVisualHeight(MapPlaceableDefinitionSO definition, float cellSize)
            {
                switch (definition.Category)
                {
                    case MapPlaceableCategory.Road:
                        return cellSize * ROAD_HEIGHT_FACTOR;
                    case MapPlaceableCategory.Water:
                        return cellSize * WATER_HEIGHT_FACTOR;
                    default:
                        return definition.VisualHeight;
                }
            }

            /// <summary>
            /// Grid 좌표를 XZ 월드 좌표로 변환합니다.
            /// </summary>
            private Vector3 GridToWorld(Vector2Int coordinate)
            {
                return new Vector3(coordinate.x * _settings.CellSize, 0f, coordinate.y * _settings.CellSize);
            }

            /// <summary>
            /// 기존 Primitive 자식과 Renderer 캐시를 정리합니다.
            /// </summary>
            private void ClearChildren()
            {
                _renderers.Clear();
                _cellTransforms.Clear();
                _directionMarkerTransform = null;

                for (int i = _root.transform.childCount - 1; i >= 0; i--)
                    UnityEngine.Object.Destroy(_root.transform.GetChild(i).gameObject);
            }

            /// <summary>
            /// Material 인스턴스를 만들지 않고 PropertyBlock으로 모든 자식 Renderer 색상을 변경합니다.
            /// </summary>
            private void ApplyColor(Color color)
            {
                _propertyBlock.Clear();
                RuntimeMaterialUtility.SetPropertyBlockColor(_propertyBlock, color);

                for (int i = 0; i < _renderers.Count; i++)
                {
                    if (_renderers[i] != null)
                        _renderers[i].SetPropertyBlock(_propertyBlock);
                }
            }
        }
    }
}
