#if UNITY_EDITOR
using System.Collections.Generic;
using MapReconstruction.Poc;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MapReconstruction.Poc.Editor
{
    /// <summary>
    /// Primitive 리소스만으로 즉시 실행 가능한 POC 데이터와 Scene을 자동 생성합니다.
    /// </summary>
    public static class MapPocSceneBuilder
    {
        private const string DATA_ROOT_FOLDER = "Assets/07.Data/MapReconstructionPOC";
        private const string GENERATED_FOLDER = DATA_ROOT_FOLDER + "/POC";
        private const string SCENE_FOLDER = "Assets/00.Scenes";
        private const string SCENE_PATH = SCENE_FOLDER + "/MapReconstructionPOC.unity";

        /// <summary>
        /// 메뉴에서 POC용 SO, 예제 정답/단서, 실행 Scene을 한 번에 생성하거나 갱신합니다.
        /// </summary>
        [MenuItem("Tools/Map Reconstruction POC/Create or Refresh POC Scene")]
        public static void CreateOrRefreshPocScene()
        {
            EnsureFolder(DATA_ROOT_FOLDER);
            EnsureFolder(GENERATED_FOLDER);
            EnsureFolder(SCENE_FOLDER);

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(SCENE_PATH) != null)
            {
                bool overwrite = EditorUtility.DisplayDialog(
                    "Map Reconstruction POC",
                    "기존 MapReconstructionPOC Scene을 새 POC 구성으로 덮어쓸까요? Generated SO 데이터도 갱신됩니다.",
                    "덮어쓰기",
                    "취소");

                if (!overwrite)
                    return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            MapPocSettingsSO settings = GetOrCreateAsset<MapPocSettingsSO>(GENERATED_FOLDER + "/MapPocSettings.asset");
            MapPlaceableDefinitionSO house = GetOrCreateAsset<MapPlaceableDefinitionSO>(GENERATED_FOLDER + "/Placeable_House.asset");
            MapPlaceableDefinitionSO hall = GetOrCreateAsset<MapPlaceableDefinitionSO>(GENERATED_FOLDER + "/Placeable_HallL.asset");
            MapPlaceableDefinitionSO road = GetOrCreateAsset<MapPlaceableDefinitionSO>(GENERATED_FOLDER + "/Placeable_Road.asset");
            MapPlaceableDefinitionSO water = GetOrCreateAsset<MapPlaceableDefinitionSO>(GENERATED_FOLDER + "/Placeable_Water.asset");

            ConfigureDefinitions(house, hall, road, water);

            MapPlaceableCatalogSO catalog = GetOrCreateAsset<MapPlaceableCatalogSO>(GENERATED_FOLDER + "/PlaceableCatalog.asset");
            catalog.Configure(new[] { house, hall, road, water });
            EditorUtility.SetDirty(catalog);

            MapSolutionSO solution = GetOrCreateAsset<MapSolutionSO>(GENERATED_FOLDER + "/MapSolution_POC.asset");
            ConfigureSolution(solution, house, hall, road, water);

            List<ClueDefinitionSO> clues = ConfigureClues();
            AssetDatabase.SaveAssets();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject root = new GameObject("Map Reconstruction POC");
            MapPocBootstrap bootstrap = root.AddComponent<MapPocBootstrap>();
            bootstrap.Configure(settings, catalog, solution, clues);
            EditorUtility.SetDirty(bootstrap);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, SCENE_PATH);
            Selection.activeGameObject = root;
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            EditorUtility.DisplayDialog(
                "Map Reconstruction POC",
                "POC Scene 생성이 완료되었습니다. Assets/00.Scenes/MapReconstructionPOC.unity를 열고 Play 하세요.",
                "확인");
        }

        /// <summary>
        /// 예제 건물, 비정형 L 건물, 도로, 물의 Footprint와 Primitive 표현 데이터를 설정합니다.
        /// </summary>
        private static void ConfigureDefinitions(
            MapPlaceableDefinitionSO house,
            MapPlaceableDefinitionSO hall,
            MapPlaceableDefinitionSO road,
            MapPlaceableDefinitionSO water)
        {
            house.Configure(
                "house_small",
                "작은 주택",
                MapPlaceableCategory.Building,
                new[] { Vector2Int.zero },
                1.15f,
                new Color(0.48f, 0.47f, 0.44f, 1f),
                true,
                true);

            hall.Configure(
                "hall_l_shape",
                "L자 회관",
                MapPlaceableCategory.Building,
                new[] { Vector2Int.zero, Vector2Int.right, Vector2Int.up },
                1.85f,
                new Color(0.28f, 0.28f, 0.27f, 1f),
                true,
                true);

            road.Configure(
                "road_basic",
                "도로",
                MapPlaceableCategory.Road,
                new[] { Vector2Int.zero },
                0.1f,
                new Color(0.18f, 0.18f, 0.18f, 1f),
                true,
                false);

            water.Configure(
                "water_basic",
                "물",
                MapPlaceableCategory.Water,
                new[] { Vector2Int.zero },
                0.06f,
                new Color(0.32f, 0.39f, 0.42f, 1f),
                false,
                false);

            EditorUtility.SetDirty(house);
            EditorUtility.SetDirty(hall);
            EditorUtility.SetDirty(road);
            EditorUtility.SetDirty(water);
        }

        /// <summary>
        /// 초기 3x3 안에 들어가는 절대 정답 배치를 종류+Anchor+회전으로 작성합니다.
        /// </summary>
        private static void ConfigureSolution(
            MapSolutionSO solution,
            MapPlaceableDefinitionSO house,
            MapPlaceableDefinitionSO hall,
            MapPlaceableDefinitionSO road,
            MapPlaceableDefinitionSO water)
        {
            MapSolutionSO.Entry houseEntry = CreateSolutionEntry("solution_house", house, new Vector2Int(-1, 0), 1);
            MapSolutionSO.Entry hallEntry = CreateSolutionEntry("solution_hall", hall, new Vector2Int(1, 1), 2);
            MapSolutionSO.Entry roadWestEntry = CreateSolutionEntry("solution_road_west", road, new Vector2Int(-1, -1), 1);
            MapSolutionSO.Entry roadCenterEntry = CreateSolutionEntry("solution_road_center", road, new Vector2Int(0, -1), 1);
            MapSolutionSO.Entry waterEntry = CreateSolutionEntry("solution_water", water, new Vector2Int(1, -1), 0);

            solution.Configure(new[] { houseEntry, hallEntry, roadWestEntry, roadCenterEntry, waterEntry });
            EditorUtility.SetDirty(solution);
        }

        /// <summary>
        /// 검증에서 누락된 정답 항목과 연결할 자연어 예제 단서 5개를 생성합니다.
        /// </summary>
        private static List<ClueDefinitionSO> ConfigureClues()
        {
            ClueDefinitionSO houseClue = GetOrCreateAsset<ClueDefinitionSO>(GENERATED_FOLDER + "/Clue_House.asset");
            houseClue.Configure(
                "clue_house",
                "작은 주택은 복원 구역의 서쪽 가장자리 중앙에 있었고, 현관은 동쪽을 향하고 있었어요.",
                "우편배달부",
                "증언",
                new[] { "solution_house" });

            ClueDefinitionSO hallClue = GetOrCreateAsset<ClueDefinitionSO>(GENERATED_FOLDER + "/Clue_Hall.asset");
            hallClue.Configure(
                "clue_hall",
                "큰 회관은 북동쪽에 있었습니다. 세 칸짜리 L자 부지였고 기준 입구는 남쪽을 향했죠.",
                "전직 관리인",
                "증언",
                new[] { "solution_hall" });

            ClueDefinitionSO roadClue = GetOrCreateAsset<ClueDefinitionSO>(GENERATED_FOLDER + "/Clue_Road.asset");
            roadClue.Configure(
                "clue_road",
                "남쪽 가장자리의 서쪽 두 칸에는 동서 방향으로 곧은 도로가 이어져 있었습니다.",
                "낡은 배달 기록",
                "문서",
                new[] { "solution_road_west", "solution_road_center" });

            ClueDefinitionSO waterClue = GetOrCreateAsset<ClueDefinitionSO>(GENERATED_FOLDER + "/Clue_Water.asset");
            waterClue.Configure(
                "clue_water",
                "그 도로의 동쪽 끝 바로 옆 칸에는 물이 있었습니다.",
                "현장 조사 메모",
                "현장 기록",
                new[] { "solution_water" });

            ClueDefinitionSO shadowClue = GetOrCreateAsset<ClueDefinitionSO>(GENERATED_FOLDER + "/Clue_Shadow.asset");
            shadowClue.Configure(
                "clue_shadow",
                "오후 7시 무렵에는 서쪽으로 기운 햇빛 때문에 높은 회관의 그림자가 길게 뻗었습니다. 시간 슬라이더로 같은 조건을 확인해 보세요.",
                "사진 뒷면의 메모",
                "물리 단서",
                new[] { "solution_hall" });

            EditorUtility.SetDirty(houseClue);
            EditorUtility.SetDirty(hallClue);
            EditorUtility.SetDirty(roadClue);
            EditorUtility.SetDirty(waterClue);
            EditorUtility.SetDirty(shadowClue);

            return new List<ClueDefinitionSO>
            {
                houseClue,
                hallClue,
                roadClue,
                waterClue,
                shadowClue
            };
        }

        /// <summary>
        /// 정답 한 항목을 생성해 ID, 정의, Anchor, 회전을 설정합니다.
        /// </summary>
        private static MapSolutionSO.Entry CreateSolutionEntry(
            string solutionId,
            MapPlaceableDefinitionSO definition,
            Vector2Int anchor,
            int rotationQuarterTurns)
        {
            MapSolutionSO.Entry entry = new MapSolutionSO.Entry();
            entry.Configure(solutionId, definition, anchor, rotationQuarterTurns);
            return entry;
        }

        /// <summary>
        /// 지정 경로의 SO가 있으면 재사용하고 없으면 새 Asset을 생성합니다.
        /// </summary>
        private static T GetOrCreateAsset<T>(string assetPath) where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(assetPath);

            if (asset != null)
                return asset;

            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, assetPath);
            return asset;
        }

        /// <summary>
        /// AssetDatabase 폴더가 없을 때 상위 폴더부터 안전하게 생성합니다.
        /// </summary>
        private static void EnsureFolder(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath))
                return;

            int separatorIndex = folderPath.LastIndexOf('/');

            if (separatorIndex <= 0)
                return;

            string parent = folderPath.Substring(0, separatorIndex);
            string folderName = folderPath.Substring(separatorIndex + 1);
            EnsureFolder(parent);

            if (!AssetDatabase.IsValidFolder(folderPath))
                AssetDatabase.CreateFolder(parent, folderName);
        }
    }
}
#endif
