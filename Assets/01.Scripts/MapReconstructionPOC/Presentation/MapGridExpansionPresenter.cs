using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MapReconstruction.Poc
{
    /// <summary>
    /// 현재 활성 Grid 외곽의 확장 가능한 셀 위치에 + 모양 마커를 표시합니다.
    /// </summary>
    public sealed class MapGridExpansionPresenter : IDisposable
    {
        private static readonly Vector2Int[] CARDINAL_OFFSETS =
        {
            Vector2Int.up,
            Vector2Int.right,
            Vector2Int.down,
            Vector2Int.left
        };

        private readonly MapGridModel _gridModel;
        private readonly MapPocSettingsSO _settings;
        private readonly MapEventHub _eventHub;
        private readonly GameObject _root;
        private readonly Material _material;
        private readonly HashSet<Vector2Int> _candidateSet = new HashSet<Vector2Int>();

        /// <summary>
        /// Grid 변경을 구독하고 첫 + 마커 집합을 구성합니다.
        /// </summary>
        public MapGridExpansionPresenter(Transform parent, MapGridModel gridModel, MapPocSettingsSO settings, MapEventHub eventHub)
        {
            _gridModel = gridModel;
            _settings = settings;
            _eventHub = eventHub;
            _root = new GameObject("Grid Expansion Markers");
            _root.transform.SetParent(parent, false);
            _material = RuntimeMaterialUtility.CreateUnlitMaterial("POC Grid Expansion Marker", _settings.GridExpansionMarkerColor);
            _eventHub.GridChanged += Rebuild;
            Rebuild();
        }

        /// <summary>
        /// 이벤트와 Runtime 오브젝트를 정리합니다.
        /// </summary>
        public void Dispose()
        {
            _eventHub.GridChanged -= Rebuild;

            if (_material != null)
                UnityEngine.Object.Destroy(_material);

            if (_root != null)
                UnityEngine.Object.Destroy(_root);
        }

        /// <summary>
        /// 모든 활성 셀의 상하좌우를 검사해 중복 없는 확장 후보 마커를 다시 만듭니다.
        /// </summary>
        private void Rebuild()
        {
            ClearChildren();
            _candidateSet.Clear();
            IReadOnlyList<Vector2Int> activeCells = _gridModel.ActiveCells;

            for (int i = 0; i < activeCells.Count; i++)
            {
                for (int directionIndex = 0; directionIndex < CARDINAL_OFFSETS.Length; directionIndex++)
                {
                    Vector2Int candidate = activeCells[i] + CARDINAL_OFFSETS[directionIndex];

                    if (_gridModel.CanAddAdjacentCell(candidate))
                        _candidateSet.Add(candidate);
                }
            }

            foreach (Vector2Int candidate in _candidateSet)
                CreatePlus(candidate);
        }

        /// <summary>
        /// 한 Grid 좌표에 얇은 Cube 두 개를 교차시켜 + 표시를 생성합니다.
        /// </summary>
        private void CreatePlus(Vector2Int coordinate)
        {
            float cellSize = _settings.CellSize;
            Vector3 center = new Vector3(coordinate.x * cellSize, 0.055f, coordinate.y * cellSize);
            CreateBar(center, new Vector3(cellSize * 0.46f, 0.045f, cellSize * 0.09f));
            CreateBar(center, new Vector3(cellSize * 0.09f, 0.045f, cellSize * 0.46f));
        }

        /// <summary>
        /// + 마커를 구성하는 한 개의 얇은 Bar Primitive를 생성합니다.
        /// </summary>
        private void CreateBar(Vector3 position, Vector3 scale)
        {
            GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bar.transform.SetParent(_root.transform, false);
            bar.transform.localPosition = position;
            bar.transform.localScale = scale;
            Collider collider = bar.GetComponent<Collider>();

            if (collider != null)
                UnityEngine.Object.Destroy(collider);

            Renderer renderer = bar.GetComponent<Renderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        /// <summary>
        /// Grid가 바뀔 때 기존 + 마커 GameObject만 제거합니다.
        /// </summary>
        private void ClearChildren()
        {
            for (int i = _root.transform.childCount - 1; i >= 0; i--)
                UnityEngine.Object.Destroy(_root.transform.GetChild(i).gameObject);
        }
    }
}
