#if UNITY_EDITOR
using System.Collections.Generic;
using MapReconstruction.Poc;
using UnityEditor;
using UnityEngine;

namespace MapReconstruction.Poc.Tests.Editor
{
    /// <summary>
    /// 생성된 POC 데이터의 기본 무결성을 Unity Editor 메뉴에서 빠르게 검사합니다.
    /// </summary>
    public static class MapPocEditorSelfCheck
    {
        private const string GENERATED_FOLDER = "Assets/07.Data/MapReconstructionPOC/POC";
        private const string SETTINGS_PATH = GENERATED_FOLDER + "/MapPocSettings.asset";
        private const string CATALOG_PATH = GENERATED_FOLDER + "/PlaceableCatalog.asset";
        private const string SOLUTION_PATH = GENERATED_FOLDER + "/MapSolution_POC.asset";

        /// <summary>
        /// Grid 크기, Definition ID, Footprint, 정답 중복 점유를 검사하고 Console에 결과를 출력합니다.
        /// </summary>
        [MenuItem("Tools/Map Reconstruction POC/Run POC Self Check")]
        public static void RunSelfCheck()
        {
            List<string> errors = new List<string>();
            MapPocSettingsSO settings = AssetDatabase.LoadAssetAtPath<MapPocSettingsSO>(SETTINGS_PATH);
            MapPlaceableCatalogSO catalog = AssetDatabase.LoadAssetAtPath<MapPlaceableCatalogSO>(CATALOG_PATH);
            MapSolutionSO solution = AssetDatabase.LoadAssetAtPath<MapSolutionSO>(SOLUTION_PATH);

            ValidateSettings(settings, errors);
            ValidateCatalog(catalog, errors);
            ValidateSolution(settings, solution, errors);

            if (errors.Count == 0)
            {
                Debug.Log("[Map Reconstruction POC] Self Check PASS - POC 기본 데이터가 유효합니다.");
                return;
            }

            for (int i = 0; i < errors.Count; i++)
                Debug.LogError($"[Map Reconstruction POC] Self Check ERROR {i + 1}: {errors[i]}");
        }

        /// <summary>
        /// POC에서 합의한 초기 3x3, 최대 50x50, Snapshot 10개 설정을 검사합니다.
        /// </summary>
        private static void ValidateSettings(MapPocSettingsSO settings, List<string> errors)
        {
            if (settings == null)
            {
                errors.Add("MapPocSettings.asset이 없습니다. 먼저 Create or Refresh POC Scene을 실행하세요.");
                return;
            }

            if (settings.InitialGridWidth != 3 || settings.InitialGridHeight != 3)
                errors.Add("초기 Grid가 3x3이 아닙니다.");

            if (settings.MaxGridWidth != 50 || settings.MaxGridHeight != 50)
                errors.Add("최대 논리 Grid가 50x50이 아닙니다.");

            if (settings.MaxSnapshotCount != 10)
                errors.Add("POC Snapshot 최대 개수가 10이 아닙니다.");
        }

        /// <summary>
        /// 배치 Definition의 ID 중복과 Footprint 기본 유효성을 검사합니다.
        /// </summary>
        private static void ValidateCatalog(MapPlaceableCatalogSO catalog, List<string> errors)
        {
            if (catalog == null)
            {
                errors.Add("PlaceableCatalog.asset이 없습니다.");
                return;
            }

            HashSet<string> definitionIds = new HashSet<string>();

            for (int i = 0; i < catalog.Definitions.Count; i++)
            {
                MapPlaceableDefinitionSO definition = catalog.Definitions[i];

                if (definition == null || !definition.IsValid)
                {
                    errors.Add($"Catalog index {i}의 Definition이 유효하지 않습니다.");
                    continue;
                }

                if (!definitionIds.Add(definition.Id))
                    errors.Add($"Definition ID가 중복됩니다: {definition.Id}");

                HashSet<Vector2Int> cells = new HashSet<Vector2Int>();

                for (int cellIndex = 0; cellIndex < definition.OccupiedCells.Count; cellIndex++)
                {
                    if (!cells.Add(definition.OccupiedCells[cellIndex]))
                        errors.Add($"{definition.Id} Footprint에 중복 셀이 있습니다.");
                }

                if (!cells.Contains(Vector2Int.zero))
                    errors.Add($"{definition.Id} Footprint에 Anchor (0,0)가 없습니다.");
            }
        }

        /// <summary>
        /// 예제 정답이 초기 활성 Grid 안에 있고 서로 같은 셀을 점유하지 않는지 검사합니다.
        /// </summary>
        private static void ValidateSolution(MapPocSettingsSO settings, MapSolutionSO solution, List<string> errors)
        {
            if (settings == null || solution == null)
            {
                if (solution == null)
                    errors.Add("MapSolution_POC.asset이 없습니다.");

                return;
            }

            int initialMinX = -(settings.InitialGridWidth / 2);
            int initialMinY = -(settings.InitialGridHeight / 2);
            int initialMaxX = initialMinX + settings.InitialGridWidth - 1;
            int initialMaxY = initialMinY + settings.InitialGridHeight - 1;
            HashSet<string> solutionIds = new HashSet<string>();
            Dictionary<Vector2Int, string> occupiedBySolution = new Dictionary<Vector2Int, string>();
            List<Vector2Int> coordinateBuffer = new List<Vector2Int>(16);

            for (int i = 0; i < solution.Entries.Count; i++)
            {
                MapSolutionSO.Entry entry = solution.Entries[i];

                if (entry == null || entry.Definition == null)
                {
                    errors.Add($"Solution index {i}가 유효하지 않습니다.");
                    continue;
                }

                if (string.IsNullOrWhiteSpace(entry.SolutionId) || !solutionIds.Add(entry.SolutionId))
                    errors.Add($"Solution ID가 비어 있거나 중복됩니다: {entry.SolutionId}");

                MapFootprintUtility.GetOccupiedCoordinates(
                    entry.Definition,
                    entry.AnchorCoordinate,
                    entry.RotationQuarterTurns,
                    coordinateBuffer);

                for (int coordinateIndex = 0; coordinateIndex < coordinateBuffer.Count; coordinateIndex++)
                {
                    Vector2Int coordinate = coordinateBuffer[coordinateIndex];

                    if (coordinate.x < initialMinX || coordinate.x > initialMaxX
                        || coordinate.y < initialMinY || coordinate.y > initialMaxY)
                    {
                        errors.Add($"{entry.SolutionId}가 초기 3x3 밖의 {coordinate} 셀을 점유합니다.");
                    }

                    if (occupiedBySolution.TryGetValue(coordinate, out string existingId))
                    {
                        errors.Add($"정답 셀 {coordinate}이 {existingId}와 {entry.SolutionId}에 중복 점유됩니다.");
                    }
                    else
                    {
                        occupiedBySolution.Add(coordinate, entry.SolutionId);
                    }
                }
            }
        }
    }
}
#endif
