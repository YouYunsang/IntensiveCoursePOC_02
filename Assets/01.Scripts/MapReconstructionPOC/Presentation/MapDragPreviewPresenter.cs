using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MapReconstruction.Poc
{
    /// <summary>
    /// 마우스로 들고 있는 축소 오브젝트와 예상 배치 셀 하이라이트를 표시합니다.
    /// </summary>
    public sealed class MapDragPreviewPresenter : IDisposable
    {
        private const float PREVIEW_CELL_Y = 0.035f;
        private const float PREVIEW_CELL_HEIGHT = 0.045f;
        private const float ROAD_HEIGHT_FACTOR = 0.12f;
        private const float WATER_HEIGHT_FACTOR = 0.06f;
        private const float ROAD_WIDTH_RATIO = 0.42f;
        private const float ROAD_LENGTH_RATIO = 0.9f;

        private readonly MapPlaceableCatalogSO _catalog;
        private readonly MapPocSettingsSO _settings;
        private readonly MapEventHub _eventHub;
        private readonly GameObject _root;
        private readonly GameObject _ghostRoot;
        private readonly GameObject _highlightRoot;
        private readonly Material _sharedLitMaterial;
        private readonly Material _sharedUnlitMaterial;
        private readonly MaterialPropertyBlock _propertyBlock = new MaterialPropertyBlock();

        /// <summary>
        /// Drag 이벤트를 구독하고 Ghost/Highlight 전용 Root와 공유 Material을 준비합니다.
        /// </summary>
        public MapDragPreviewPresenter(Transform parent, MapPlaceableCatalogSO catalog, MapPocSettingsSO settings, MapEventHub eventHub)
        {
            _catalog = catalog;
            _settings = settings;
            _eventHub = eventHub;
            _root = new GameObject("Map Drag Preview");
            _root.transform.SetParent(parent, false);
            _ghostRoot = new GameObject("Held Object Ghost");
            _ghostRoot.transform.SetParent(_root.transform, false);
            _highlightRoot = new GameObject("Expected Cells");
            _highlightRoot.transform.SetParent(_root.transform, false);
            _sharedLitMaterial = RuntimeMaterialUtility.CreateLitMaterial("POC Drag Ghost Material");
            _sharedUnlitMaterial = RuntimeMaterialUtility.CreateUnlitMaterial("POC Drag Cell Material", Color.white);
            _eventHub.DragPresentationChanged += Refresh;
        }

        /// <summary>
        /// 이벤트와 Runtime 프리뷰 리소스를 제거합니다.
        /// </summary>
        public void Dispose()
        {
            _eventHub.DragPresentationChanged -= Refresh;

            if (_sharedLitMaterial != null)
                UnityEngine.Object.Destroy(_sharedLitMaterial);

            if (_sharedUnlitMaterial != null)
                UnityEngine.Object.Destroy(_sharedUnlitMaterial);

            if (_root != null)
                UnityEngine.Object.Destroy(_root);
        }

        /// <summary>
        /// 새 Drag 상태에 맞춰 Ghost와 예상 Cell 하이라이트를 다시 생성합니다.
        /// </summary>
        private void Refresh(MapDragPresentationState state)
        {
            ClearChildren(_ghostRoot.transform);
            ClearChildren(_highlightRoot.transform);

            if (state == null || !state.IsActive || !state.HasTarget
                || !_catalog.TryGetDefinition(state.DefinitionId, out MapPlaceableDefinitionSO definition))
                return;

            for (int i = 0; i < state.PreviewCells.Count; i++)
            {
                Vector2Int coordinate = state.PreviewCells[i];
                bool blocked = Contains(state.BlockedCells, coordinate);
                CreateHighlightCell(coordinate, blocked ? _settings.InvalidPreviewColor : _settings.ValidPreviewColor);
                CreateGhostCell(coordinate, definition, state.RotationQuarterTurns, blocked || !state.CanDrop);
            }
        }

        /// <summary>
        /// 예상 점유 Cell 위에 얇은 초록/빨강 Cube를 생성합니다.
        /// </summary>
        private void CreateHighlightCell(Vector2Int coordinate, Color color)
        {
            float cellSize = _settings.CellSize;
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.transform.SetParent(_highlightRoot.transform, false);
            cube.transform.localPosition = new Vector3(coordinate.x * cellSize, PREVIEW_CELL_Y, coordinate.y * cellSize);
            cube.transform.localScale = new Vector3(cellSize * 0.94f, PREVIEW_CELL_HEIGHT, cellSize * 0.94f);
            RemoveCollider(cube);
            Renderer renderer = cube.GetComponent<Renderer>();
            renderer.sharedMaterial = _sharedUnlitMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            ApplyColor(renderer, color);
        }

        /// <summary>
        /// 현재 Placeable 형태를 축소한 Primitive Ghost를 예상 위치 위에 표시합니다.
        /// </summary>
        private void CreateGhostCell(Vector2Int coordinate, MapPlaceableDefinitionSO definition, int rotationQuarterTurns, bool invalid)
        {
            float cellSize = _settings.CellSize;
            float horizontalSize = cellSize * 0.92f * _settings.HeldObjectScale;
            float height = ResolveVisualHeight(definition, cellSize) * _settings.HeldObjectScale;
            float sizeX = horizontalSize;
            float sizeZ = horizontalSize;
            float rotationY = 0f;

            if (definition.Category == MapPlaceableCategory.Road)
            {
                sizeX = horizontalSize * ROAD_WIDTH_RATIO;
                sizeZ = horizontalSize * ROAD_LENGTH_RATIO;
                rotationY = MapFootprintUtility.NormalizeRotation(rotationQuarterTurns) * 90f;
            }

            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.transform.SetParent(_ghostRoot.transform, false);
            cube.transform.localPosition = new Vector3(
                coordinate.x * cellSize,
                _settings.HeldObjectLiftHeight + height * 0.5f,
                coordinate.y * cellSize);
            cube.transform.localRotation = Quaternion.Euler(0f, rotationY, 0f);
            cube.transform.localScale = new Vector3(sizeX, height, sizeZ);
            RemoveCollider(cube);
            Renderer renderer = cube.GetComponent<Renderer>();
            renderer.sharedMaterial = _sharedLitMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            ApplyColor(renderer, invalid ? _settings.InvalidPreviewColor : definition.BaseColor);
        }

        /// <summary>
        /// POC Primitive 카테고리에 따라 배치물 높이를 계산합니다.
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
        /// Material 인스턴스 증가 없이 Renderer별 색상을 지정합니다.
        /// </summary>
        private void ApplyColor(Renderer renderer, Color color)
        {
            _propertyBlock.Clear();
            RuntimeMaterialUtility.SetPropertyBlockColor(_propertyBlock, color);
            renderer.SetPropertyBlock(_propertyBlock);
        }

        /// <summary>
        /// 좌표 목록에 대상 셀이 포함되는지 검사합니다.
        /// </summary>
        private static bool Contains(IReadOnlyList<Vector2Int> coordinates, Vector2Int target)
        {
            for (int i = 0; i < coordinates.Count; i++)
            {
                if (coordinates[i] == target)
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Ghost/Highlight Primitive의 Collider를 제거합니다.
        /// </summary>
        private static void RemoveCollider(GameObject gameObject)
        {
            Collider collider = gameObject.GetComponent<Collider>();

            if (collider != null)
                UnityEngine.Object.Destroy(collider);
        }

        /// <summary>
        /// 지정 Root의 기존 Runtime 자식들을 제거합니다.
        /// </summary>
        private static void ClearChildren(Transform root)
        {
            for (int i = root.childCount - 1; i >= 0; i--)
                UnityEngine.Object.Destroy(root.GetChild(i).gameObject);
        }
    }
}
