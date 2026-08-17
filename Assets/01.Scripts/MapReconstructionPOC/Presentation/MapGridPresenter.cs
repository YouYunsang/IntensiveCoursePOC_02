using System;
using System.Collections.Generic;
using UnityEngine;

namespace MapReconstruction.Poc
{
    /// <summary>
    /// 셀마다 GameObject를 만들지 않고 Mesh 두 개로 비정형 활성 Grid와 방위표를 표시합니다.
    /// </summary>
    public sealed class MapGridPresenter : IDisposable
    {
        private const float GRID_SURFACE_Y = 0f;
        private const float GRID_LINE_Y = 0.006f;
        private const float CARDINAL_Y = 0.02f;
        private const float CARDINAL_MARGIN_IN_CELLS = 0.85f;
        private const int CARDINAL_FONT_SIZE = 64;

        private readonly MapGridModel _gridModel;
        private readonly MapPocSettingsSO _settings;
        private readonly MapEventHub _eventHub;
        private readonly GameObject _root;
        private readonly MeshFilter _surfaceMeshFilter;
        private readonly MeshFilter _lineMeshFilter;
        private readonly Material _surfaceMaterial;
        private readonly Material _lineMaterial;
        private readonly TextMesh _northLabel;
        private readonly TextMesh _eastLabel;
        private readonly TextMesh _southLabel;
        private readonly TextMesh _westLabel;
        private readonly List<Vector3> _surfaceVertices = new List<Vector3>(256);
        private readonly List<int> _surfaceTriangles = new List<int>(384);
        private readonly List<Vector3> _lineVertices = new List<Vector3>(512);
        private readonly List<int> _lineIndices = new List<int>(512);
        private Mesh _surfaceMesh;
        private Mesh _lineMesh;

        /// <summary>
        /// Grid 모델 변경을 구독하고 런타임 Mesh와 방위표를 생성합니다.
        /// </summary>
        public MapGridPresenter(Transform parent, MapGridModel gridModel, MapPocSettingsSO settings, MapEventHub eventHub)
        {
            _gridModel = gridModel;
            _settings = settings;
            _eventHub = eventHub;

            _root = new GameObject("Map Grid Presentation");
            _root.transform.SetParent(parent, false);

            GameObject surfaceObject = new GameObject("Grid Surface");
            surfaceObject.transform.SetParent(_root.transform, false);
            _surfaceMeshFilter = surfaceObject.AddComponent<MeshFilter>();
            MeshRenderer surfaceRenderer = surfaceObject.AddComponent<MeshRenderer>();
            _surfaceMaterial = RuntimeMaterialUtility.CreateLitMaterial("POC Grid Surface");
            RuntimeMaterialUtility.SetMaterialColor(_surfaceMaterial, _settings.GridFillColor);
            surfaceRenderer.sharedMaterial = _surfaceMaterial;
            surfaceRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            surfaceRenderer.receiveShadows = true;

            GameObject lineObject = new GameObject("Grid Lines");
            lineObject.transform.SetParent(_root.transform, false);
            _lineMeshFilter = lineObject.AddComponent<MeshFilter>();
            MeshRenderer lineRenderer = lineObject.AddComponent<MeshRenderer>();
            _lineMaterial = RuntimeMaterialUtility.CreateUnlitMaterial("POC Grid Lines", _settings.GridLineColor);
            lineRenderer.sharedMaterial = _lineMaterial;
            lineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lineRenderer.receiveShadows = false;

            _northLabel = CreateCardinalLabel("North", "N");
            _eastLabel = CreateCardinalLabel("East", "E");
            _southLabel = CreateCardinalLabel("South", "S");
            _westLabel = CreateCardinalLabel("West", "W");

            _eventHub.GridChanged += Rebuild;
            Rebuild();
        }

        /// <summary>
        /// 이벤트 구독, Mesh, Material, Runtime GameObject를 정리합니다.
        /// </summary>
        public void Dispose()
        {
            _eventHub.GridChanged -= Rebuild;

            if (_surfaceMesh != null)
                UnityEngine.Object.Destroy(_surfaceMesh);

            if (_lineMesh != null)
                UnityEngine.Object.Destroy(_lineMesh);

            if (_surfaceMaterial != null)
                UnityEngine.Object.Destroy(_surfaceMaterial);

            if (_lineMaterial != null)
                UnityEngine.Object.Destroy(_lineMaterial);

            if (_root != null)
                UnityEngine.Object.Destroy(_root);
        }

        /// <summary>
        /// 현재 활성 Cell 집합을 기준으로 Surface와 Line Mesh를 다시 구성합니다.
        /// </summary>
        private void Rebuild()
        {
            BuildSurfaceMesh();
            BuildLineMesh();
            UpdateCardinalLabels();
        }

        /// <summary>
        /// 활성 Cell마다 Quad를 하나의 공유 Mesh에 합쳐 비정형 지도 바닥을 생성합니다.
        /// </summary>
        private void BuildSurfaceMesh()
        {
            if (_surfaceMesh == null)
                _surfaceMesh = new Mesh { name = "POC Grid Surface Mesh" };
            else
                _surfaceMesh.Clear();

            _surfaceVertices.Clear();
            _surfaceTriangles.Clear();
            IReadOnlyList<Vector2Int> activeCells = _gridModel.ActiveCells;
            float halfCell = _settings.CellSize * 0.5f;
            float cellSize = _settings.CellSize;

            for (int i = 0; i < activeCells.Count; i++)
            {
                Vector2Int cell = activeCells[i];
                float centerX = cell.x * cellSize;
                float centerZ = cell.y * cellSize;
                int vertexStart = _surfaceVertices.Count;

                _surfaceVertices.Add(new Vector3(centerX - halfCell, GRID_SURFACE_Y, centerZ - halfCell));
                _surfaceVertices.Add(new Vector3(centerX - halfCell, GRID_SURFACE_Y, centerZ + halfCell));
                _surfaceVertices.Add(new Vector3(centerX + halfCell, GRID_SURFACE_Y, centerZ + halfCell));
                _surfaceVertices.Add(new Vector3(centerX + halfCell, GRID_SURFACE_Y, centerZ - halfCell));

                _surfaceTriangles.Add(vertexStart);
                _surfaceTriangles.Add(vertexStart + 1);
                _surfaceTriangles.Add(vertexStart + 2);
                _surfaceTriangles.Add(vertexStart);
                _surfaceTriangles.Add(vertexStart + 2);
                _surfaceTriangles.Add(vertexStart + 3);
            }

            _surfaceMesh.SetVertices(_surfaceVertices);
            _surfaceMesh.SetTriangles(_surfaceTriangles, 0);
            _surfaceMesh.RecalculateNormals();
            _surfaceMesh.RecalculateBounds();
            _surfaceMeshFilter.sharedMesh = _surfaceMesh;
        }

        /// <summary>
        /// 활성 Cell의 네 변을 하나의 Line Mesh로 그려 셀마다 GameObject를 생성하지 않습니다.
        /// </summary>
        private void BuildLineMesh()
        {
            if (_lineMesh == null)
                _lineMesh = new Mesh { name = "POC Grid Line Mesh" };
            else
                _lineMesh.Clear();

            _lineVertices.Clear();
            _lineIndices.Clear();
            IReadOnlyList<Vector2Int> activeCells = _gridModel.ActiveCells;
            float halfCell = _settings.CellSize * 0.5f;
            float cellSize = _settings.CellSize;

            for (int i = 0; i < activeCells.Count; i++)
            {
                Vector2Int cell = activeCells[i];
                float centerX = cell.x * cellSize;
                float centerZ = cell.y * cellSize;
                Vector3 southWest = new Vector3(centerX - halfCell, GRID_LINE_Y, centerZ - halfCell);
                Vector3 northWest = new Vector3(centerX - halfCell, GRID_LINE_Y, centerZ + halfCell);
                Vector3 northEast = new Vector3(centerX + halfCell, GRID_LINE_Y, centerZ + halfCell);
                Vector3 southEast = new Vector3(centerX + halfCell, GRID_LINE_Y, centerZ - halfCell);

                AddLine(southWest, northWest);
                AddLine(northWest, northEast);
                AddLine(northEast, southEast);
                AddLine(southEast, southWest);
            }

            _lineMesh.SetVertices(_lineVertices);
            _lineMesh.SetIndices(_lineIndices, MeshTopology.Lines, 0);
            _lineMesh.RecalculateBounds();
            _lineMeshFilter.sharedMesh = _lineMesh;
        }

        /// <summary>
        /// Line Mesh에 선분 하나의 두 정점과 인덱스를 추가합니다.
        /// </summary>
        private void AddLine(Vector3 start, Vector3 end)
        {
            int startIndex = _lineVertices.Count;
            _lineVertices.Add(start);
            _lineVertices.Add(end);
            _lineIndices.Add(startIndex);
            _lineIndices.Add(startIndex + 1);
        }

        /// <summary>
        /// 비정형 Grid가 확장되어도 N/E/S/W 표기가 전체 활성 Cell Bounds 바깥에 붙도록 갱신합니다.
        /// </summary>
        private void UpdateCardinalLabels()
        {
            MapGridBounds bounds = _gridModel.Bounds;
            float cellSize = _settings.CellSize;
            float centerX = (bounds.MinX + bounds.MaxX) * 0.5f * cellSize;
            float centerZ = (bounds.MinY + bounds.MaxY) * 0.5f * cellSize;
            float margin = CARDINAL_MARGIN_IN_CELLS * cellSize;
            float northZ = (bounds.MaxY + 0.5f) * cellSize + margin;
            float southZ = (bounds.MinY - 0.5f) * cellSize - margin;
            float eastX = (bounds.MaxX + 0.5f) * cellSize + margin;
            float westX = (bounds.MinX - 0.5f) * cellSize - margin;

            _northLabel.transform.position = new Vector3(centerX, CARDINAL_Y, northZ);
            _southLabel.transform.position = new Vector3(centerX, CARDINAL_Y, southZ);
            _eastLabel.transform.position = new Vector3(eastX, CARDINAL_Y, centerZ);
            _westLabel.transform.position = new Vector3(westX, CARDINAL_Y, centerZ);
        }

        /// <summary>
        /// 월드 공간에 고정되는 방위 TextMesh를 생성합니다.
        /// </summary>
        private TextMesh CreateCardinalLabel(string objectName, string text)
        {
            GameObject labelObject = new GameObject(objectName);
            labelObject.transform.SetParent(_root.transform, false);
            labelObject.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            TextMesh label = labelObject.AddComponent<TextMesh>();
            Font font = LoadRuntimeFont();
            label.font = font;
            MeshRenderer textRenderer = labelObject.GetComponent<MeshRenderer>();

            if (textRenderer != null && font != null)
            {
                textRenderer.sharedMaterial = font.material;
                textRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                textRenderer.receiveShadows = false;
            }

            label.text = text;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.fontSize = CARDINAL_FONT_SIZE;
            label.characterSize = _settings.CellSize * 0.14f;
            label.color = _settings.GridLineColor;
            return label;
        }

        /// <summary>
        /// 방위표에 사용할 Unity 기본 Font를 가져오고 필요하면 OS Font로 보완합니다.
        /// </summary>
        private static Font LoadRuntimeFont()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            if (font != null)
                return font;

            return Font.CreateDynamicFontFromOSFont("Arial", CARDINAL_FONT_SIZE);
        }

    }
}
