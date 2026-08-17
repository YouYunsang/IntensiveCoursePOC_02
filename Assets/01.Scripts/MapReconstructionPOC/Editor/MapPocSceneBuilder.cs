#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MapReconstruction.Poc.Editor
{
    /// <summary>
    /// 현재 프로젝트 폴더 규칙에 맞춰 POC 데이터와 5 Stage 테스트 Scene을 자동 생성합니다.
    /// </summary>
    public static class MapPocSceneBuilder
    {
        private const string DATA_ROOT_FOLDER = "Assets/07.Data/MapReconstructionPOC";
        private const string GENERATED_FOLDER = DATA_ROOT_FOLDER + "/POC";
        private const string STAGE_ROOT_FOLDER = GENERATED_FOLDER + "/Stages";
        private const string SCENE_FOLDER = "Assets/00.Scenes";
        private const string SCENE_PATH = SCENE_FOLDER + "/MapReconstructionPOC.unity";

        /// <summary>
        /// 메뉴에서 Placeable, 5 Stage 정답/단서, 실행 Scene을 한 번에 생성하거나 갱신합니다.
        /// </summary>
        [MenuItem("Tools/Map Reconstruction POC/Create or Refresh POC Scene")]
        public static void CreateOrRefreshPocScene()
        {
            EnsureFolder(DATA_ROOT_FOLDER);
            EnsureFolder(GENERATED_FOLDER);
            EnsureFolder(STAGE_ROOT_FOLDER);
            EnsureFolder(SCENE_FOLDER);

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(SCENE_PATH) != null)
            {
                bool overwrite = EditorUtility.DisplayDialog(
                    "Map Reconstruction POC",
                    "기존 POC Scene과 생성 데이터를 5 Stage + Drag 조작 기준으로 갱신할까요?",
                    "갱신",
                    "취소");

                if (!overwrite)
                    return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            MapPocSettingsSO settings = GetOrCreateAsset<MapPocSettingsSO>(GENERATED_FOLDER + "/MapPocSettings.asset");
            ApplyUpdatedPocSettings(settings);

            MapPlaceableDefinitionSO house = GetOrCreateAsset<MapPlaceableDefinitionSO>(GENERATED_FOLDER + "/Placeable_House.asset");
            MapPlaceableDefinitionSO hall = GetOrCreateAsset<MapPlaceableDefinitionSO>(GENERATED_FOLDER + "/Placeable_HallL.asset");
            MapPlaceableDefinitionSO road = GetOrCreateAsset<MapPlaceableDefinitionSO>(GENERATED_FOLDER + "/Placeable_Road.asset");
            MapPlaceableDefinitionSO water = GetOrCreateAsset<MapPlaceableDefinitionSO>(GENERATED_FOLDER + "/Placeable_Water.asset");
            ConfigureDefinitions(house, hall, road, water);

            MapPlaceableCatalogSO placeableCatalog = GetOrCreateAsset<MapPlaceableCatalogSO>(GENERATED_FOLDER + "/PlaceableCatalog.asset");
            placeableCatalog.Configure(new[] { house, hall, road, water });
            EditorUtility.SetDirty(placeableCatalog);

            List<MapStageDefinitionSO> stages = new List<MapStageDefinitionSO>
            {
                ConfigureStage01(house, hall, road, water),
                ConfigureStage02(house, hall, road, water),
                ConfigureStage03(house, hall, road, water),
                ConfigureStage04(house, hall, road, water),
                ConfigureStage05(house, hall, road, water)
            };

            MapStageCatalogSO stageCatalog = GetOrCreateAsset<MapStageCatalogSO>(GENERATED_FOLDER + "/StageCatalog.asset");
            stageCatalog.Configure(stages);
            EditorUtility.SetDirty(stageCatalog);
            AssetDatabase.SaveAssets();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject root = new GameObject("Map Reconstruction POC");
            MapPocBootstrap bootstrap = root.AddComponent<MapPocBootstrap>();
            bootstrap.Configure(settings, placeableCatalog, stageCatalog);
            EditorUtility.SetDirty(bootstrap);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, SCENE_PATH);
            Selection.activeGameObject = root;
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            EditorUtility.DisplayDialog(
                "Map Reconstruction POC",
                "5 Stage POC Scene 생성이 완료되었습니다. Assets/00.Scenes/MapReconstructionPOC.unity를 열고 Play 하세요.",
                "확인");
        }

        /// <summary>
        /// 기존 생성 Settings의 느린 Zoom 감도를 새 POC 기본값으로 갱신합니다.
        /// </summary>
        private static void ApplyUpdatedPocSettings(MapPocSettingsSO settings)
        {
            SerializedObject serializedObject = new SerializedObject(settings);
            SerializedProperty zoomSensitivity = serializedObject.FindProperty("_cameraZoomSensitivity");

            if (zoomSensitivity != null && zoomSensitivity.floatValue < 0.03f)
                zoomSensitivity.floatValue = 0.03f;

            serializedObject.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(settings);
        }

        /// <summary>
        /// 예제 건물, 비정형 L 건물, 도로, 물의 Footprint와 Primitive 데이터를 설정합니다.
        /// </summary>
        private static void ConfigureDefinitions(
            MapPlaceableDefinitionSO house,
            MapPlaceableDefinitionSO hall,
            MapPlaceableDefinitionSO road,
            MapPlaceableDefinitionSO water)
        {
            house.Configure("house_small", "작은 주택", MapPlaceableCategory.Building, new[] { Vector2Int.zero }, 1.15f, new Color(0.48f, 0.47f, 0.44f, 1f), true, true);
            hall.Configure("hall_l_shape", "L자 회관", MapPlaceableCategory.Building, new[] { Vector2Int.zero, Vector2Int.right, Vector2Int.up }, 1.85f, new Color(0.28f, 0.28f, 0.27f, 1f), true, true);
            road.Configure("road_basic", "도로", MapPlaceableCategory.Road, new[] { Vector2Int.zero }, 0.1f, new Color(0.18f, 0.18f, 0.18f, 1f), true, false);
            water.Configure("water_basic", "물", MapPlaceableCategory.Water, new[] { Vector2Int.zero }, 0.06f, new Color(0.32f, 0.39f, 0.42f, 1f), false, false);
            EditorUtility.SetDirty(house);
            EditorUtility.SetDirty(hall);
            EditorUtility.SetDirty(road);
            EditorUtility.SetDirty(water);
        }

        /// <summary>
        /// Stage 1: 기본 상대 위치와 방향 추론 문제를 구성합니다.
        /// </summary>
        private static MapStageDefinitionSO ConfigureStage01(MapPlaceableDefinitionSO house, MapPlaceableDefinitionSO hall, MapPlaceableDefinitionSO road, MapPlaceableDefinitionSO water)
        {
            string folder = EnsureStageFolder("Stage01");
            MapSolutionSO solution = CreateSolution(folder, "Solution_Stage01.asset", new[]
            {
                CreateSolutionEntry("s1_house", house, new Vector2Int(-1, 0), 1),
                CreateSolutionEntry("s1_road", road, new Vector2Int(0, 0), 0),
                CreateSolutionEntry("s1_water", water, new Vector2Int(1, 0), 0)
            });

            List<ClueDefinitionSO> clues = new List<ClueDefinitionSO>
            {
                CreateClue(folder, "Clue01.asset", "s1_c1", "측량 원본에는 복원 구역의 정중앙 한 칸을 남북으로 가르는 도로가 표시되어 있다.", "구청 측량도", "문서", new[] { "s1_road" }),
                CreateClue(folder, "Clue02.asset", "s1_c2", "우리 집은 그 도로 바로 서쪽에 붙어 있었어요.", "주민 한나", "증언", new[] { "s1_house", "s1_road" }),
                CreateClue(folder, "Clue03.asset", "s1_c3", "집 현관을 나서면 곧바로 동쪽의 도로를 바라보게 됐습니다.", "우편배달부", "증언", new[] { "s1_house" }),
                CreateClue(folder, "Clue04.asset", "s1_c4", "도로 반대편, 즉 동쪽 바로 옆 칸은 작은 물웅덩이였다.", "현장 조사 메모", "현장 기록", new[] { "s1_water", "s1_road" }),
                CreateClue(folder, "Clue05.asset", "s1_c5", "세 요소는 모두 지도 중앙과 같은 가로줄 위에 있었다.", "복원가의 메모", "추론 메모", new[] { "s1_house", "s1_road", "s1_water" })
            };

            return CreateStage(folder, "Stage01.asset", "stage_01", "기초 복원", "상대 위치와 건물 방향을 이용해 주택·도로·물을 배치하세요.", solution, clues, CreateInitialThreeByThree(), 12f);
        }

        /// <summary>
        /// Stage 2: 모순되는 증언 하나를 물리 기록과 대조하는 문제를 구성합니다.
        /// </summary>
        private static MapStageDefinitionSO ConfigureStage02(MapPlaceableDefinitionSO house, MapPlaceableDefinitionSO hall, MapPlaceableDefinitionSO road, MapPlaceableDefinitionSO water)
        {
            string folder = EnsureStageFolder("Stage02");
            MapSolutionSO solution = CreateSolution(folder, "Solution_Stage02.asset", new[]
            {
                CreateSolutionEntry("s2_house", house, new Vector2Int(-1, 1), 2),
                CreateSolutionEntry("s2_hall", hall, new Vector2Int(1, 1), 2),
                CreateSolutionEntry("s2_road_w", road, new Vector2Int(-1, 0), 1),
                CreateSolutionEntry("s2_road_c", road, new Vector2Int(0, 0), 1),
                CreateSolutionEntry("s2_water", water, new Vector2Int(0, -1), 0)
            });

            List<ClueDefinitionSO> clues = new List<ClueDefinitionSO>
            {
                CreateClue(folder, "Clue01.asset", "s2_c1", "회관은 북동 모서리에 있었다. L자 부지는 서쪽과 남쪽으로 한 칸씩 뻗었고 기준 입구는 남쪽을 향했다.", "전직 관리인", "증언", new[] { "s2_hall" }),
                CreateClue(folder, "Clue02.asset", "s2_c2", "북서 모서리의 작은 집은 남쪽을 향해 문이 나 있었다.", "옛 주소 대장", "문서", new[] { "s2_house" }),
                CreateClue(folder, "Clue03.asset", "s2_c3", "가운데 줄의 서쪽 두 칸에는 동서 방향 도로가 연속되어 있었다.", "도로 보수 기록", "문서", new[] { "s2_road_w", "s2_road_c" }),
                CreateClue(folder, "Clue04.asset", "s2_c4", "배수구 사진을 보면 물은 중앙 도로 바로 남쪽에 고여 있다.", "배수구 사진", "물리 단서", new[] { "s2_water", "s2_road_c" }),
                CreateClue(folder, "Clue05.asset", "s2_c5", "나는 물이 도로 북쪽에 있었다고 분명히 기억해요.", "주민 로웰", "증언", new[] { "s2_water" }),
                CreateClue(folder, "Clue06.asset", "s2_c6", "로웰의 증언은 같은 날 촬영된 배수구 사진과 동시에 참일 수 없다. 어느 쪽을 믿을지는 복원가가 판단해야 한다.", "조사 노트", "모순 기록", new[] { "s2_water" })
            };

            return CreateStage(folder, "Stage02.asset", "stage_02", "엇갈린 기억", "문서와 증언이 충돌합니다. 더 강한 물리 기록을 기준으로 3x3 지도를 복원하세요.", solution, clues, CreateInitialThreeByThree(), 12f);
        }

        /// <summary>
        /// Stage 3: + 마커를 이용한 비정형 Grid 확장을 필수로 사용하는 문제를 구성합니다.
        /// </summary>
        private static MapStageDefinitionSO ConfigureStage03(MapPlaceableDefinitionSO house, MapPlaceableDefinitionSO hall, MapPlaceableDefinitionSO road, MapPlaceableDefinitionSO water)
        {
            string folder = EnsureStageFolder("Stage03");
            MapSolutionSO solution = CreateSolution(folder, "Solution_Stage03.asset", new[]
            {
                CreateSolutionEntry("s3_hall", hall, new Vector2Int(-1, 1), 0),
                CreateSolutionEntry("s3_road_c", road, new Vector2Int(0, 0), 1),
                CreateSolutionEntry("s3_road_e", road, new Vector2Int(1, 0), 1),
                CreateSolutionEntry("s3_house", house, new Vector2Int(2, 0), 3),
                CreateSolutionEntry("s3_water", water, new Vector2Int(2, -1), 0)
            });

            List<ClueDefinitionSO> clues = new List<ClueDefinitionSO>
            {
                CreateClue(folder, "Clue01.asset", "s3_c1", "기존 3x3 경계 밖 동쪽에도 마을이 이어졌다. 중앙 줄의 도로는 중심에서 동쪽으로 두 칸 이어진 뒤 집 앞에서 끝났다.", "확장 측량 기록", "문서", new[] { "s3_road_c", "s3_road_e", "s3_house" }),
                CreateClue(folder, "Clue02.asset", "s3_c2", "동쪽 경계 밖의 집은 서쪽을 향해 도로 끝을 바라봤다.", "집주인", "증언", new[] { "s3_house" }),
                CreateClue(folder, "Clue03.asset", "s3_c3", "그 집 바로 남쪽에도 경계 밖 땅이 있었고 그 칸은 물이었다.", "어부의 메모", "현장 기록", new[] { "s3_water", "s3_house" }),
                CreateClue(folder, "Clue04.asset", "s3_c4", "L자 회관의 기준 칸은 북서 모서리였다. 회관은 동쪽 한 칸과 북쪽 경계 밖 한 칸까지 차지했다.", "건축 허가도", "문서", new[] { "s3_hall" }),
                CreateClue(folder, "Clue05.asset", "s3_c5", "따라서 이 문제는 초기 3x3만으로 완성할 수 없다. 필요한 외곽의 + 위치만 골라 지도를 확장해야 한다.", "복원가의 메모", "추론 메모", new[] { "s3_hall", "s3_house", "s3_water" })
            };

            return CreateStage(folder, "Stage03.asset", "stage_03", "경계 밖의 거리", "외곽 + 마커로 필요한 셀만 확장한 뒤 경계 밖 건물까지 복원하세요.", solution, clues, CreateInitialThreeByThree(), 12f);
        }

        /// <summary>
        /// Stage 4: 비정형 Footprint와 회전 해석을 집중적으로 테스트합니다.
        /// </summary>
        private static MapStageDefinitionSO ConfigureStage04(MapPlaceableDefinitionSO house, MapPlaceableDefinitionSO hall, MapPlaceableDefinitionSO road, MapPlaceableDefinitionSO water)
        {
            string folder = EnsureStageFolder("Stage04");
            MapSolutionSO solution = CreateSolution(folder, "Solution_Stage04.asset", new[]
            {
                CreateSolutionEntry("s4_hall", hall, new Vector2Int(0, 0), 1),
                CreateSolutionEntry("s4_house_w", house, new Vector2Int(-1, 0), 1),
                CreateSolutionEntry("s4_house_se", house, new Vector2Int(1, -1), 3),
                CreateSolutionEntry("s4_road", road, new Vector2Int(-1, -1), 1),
                CreateSolutionEntry("s4_water", water, new Vector2Int(1, 1), 0)
            });

            List<ClueDefinitionSO> clues = new List<ClueDefinitionSO>
            {
                CreateClue(folder, "Clue01.asset", "s4_c1", "회관의 기준점은 중앙이다. 원래 L자 도면을 시계 방향으로 90도 돌린 모양이라 중앙·동쪽·남쪽 세 칸을 차지한다.", "건축 도면", "문서", new[] { "s4_hall" }),
                CreateClue(folder, "Clue02.asset", "s4_c2", "서쪽 집은 중앙 회관을 바라보도록 동쪽을 향했다.", "우편 기록", "문서", new[] { "s4_house_w", "s4_hall" }),
                CreateClue(folder, "Clue03.asset", "s4_c3", "남동쪽 집은 서쪽을 향했다. 회관의 남쪽 날개와 대각선으로 맞닿은 자리였다.", "주민 증언", "증언", new[] { "s4_house_se", "s4_hall" }),
                CreateClue(folder, "Clue04.asset", "s4_c4", "남서 모서리에는 동서 방향의 짧은 도로 하나가 있었다.", "도로 표식", "현장 기록", new[] { "s4_road" }),
                CreateClue(folder, "Clue05.asset", "s4_c5", "물은 북동 모서리에 있었고 어떤 건물 Footprint와도 겹치지 않았다.", "토지 대장", "문서", new[] { "s4_water" })
            };

            return CreateStage(folder, "Stage04.asset", "stage_04", "뒤집힌 L자 회관", "비정형 3칸 회관의 Anchor와 90도 회전을 정확히 해석하세요.", solution, clues, CreateInitialThreeByThree(), 12f);
        }

        /// <summary>
        /// Stage 5: 저녁 태양과 그림자 단서를 활용하는 종합 문제를 구성합니다.
        /// </summary>
        private static MapStageDefinitionSO ConfigureStage05(MapPlaceableDefinitionSO house, MapPlaceableDefinitionSO hall, MapPlaceableDefinitionSO road, MapPlaceableDefinitionSO water)
        {
            string folder = EnsureStageFolder("Stage05");
            MapSolutionSO solution = CreateSolution(folder, "Solution_Stage05.asset", new[]
            {
                CreateSolutionEntry("s5_hall", hall, new Vector2Int(-1, 0), 0),
                CreateSolutionEntry("s5_house", house, new Vector2Int(1, 0), 3),
                CreateSolutionEntry("s5_road_w", road, new Vector2Int(-1, -1), 1),
                CreateSolutionEntry("s5_road_c", road, new Vector2Int(0, -1), 1),
                CreateSolutionEntry("s5_road_e", road, new Vector2Int(1, -1), 1),
                CreateSolutionEntry("s5_water", water, new Vector2Int(1, 1), 0)
            });

            List<ClueDefinitionSO> clues = new List<ClueDefinitionSO>
            {
                CreateClue(folder, "Clue01.asset", "s5_c1", "남쪽 가장자리 세 칸은 모두 하나의 동서 방향 도로였다.", "도로 관리도", "문서", new[] { "s5_road_w", "s5_road_c", "s5_road_e" }),
                CreateClue(folder, "Clue02.asset", "s5_c2", "L자 회관의 기준점은 서쪽 중앙이었다. 회전하지 않은 도면이라 동쪽과 북쪽으로 한 칸씩 더 차지했다.", "회관 도면", "문서", new[] { "s5_hall" }),
                CreateClue(folder, "Clue03.asset", "s5_c3", "작은 집은 회관의 동쪽 끝 바로 다음 칸에 있었고 문은 서쪽, 즉 회관 쪽을 향했다.", "배달원", "증언", new[] { "s5_house", "s5_hall" }),
                CreateClue(folder, "Clue04.asset", "s5_c4", "물은 그 집 바로 북쪽에 있었다.", "현장 스케치", "현장 기록", new[] { "s5_water", "s5_house" }),
                CreateClue(folder, "Clue05.asset", "s5_c5", "오후 7시 사진에서는 서쪽에서 낮게 들어온 빛 때문에 높은 회관의 그림자가 동쪽의 작은 집 쪽으로 길게 뻗어 있다. 시간 슬라이더를 19:00에 맞춰 확인할 수 있다.", "19:00 사진", "물리 단서", new[] { "s5_hall", "s5_house" }),
                CreateClue(folder, "Clue06.asset", "s5_c6", "한 목격자는 회관이 집의 동쪽이었다고 주장했지만, 그 배치라면 19:00의 그림자 방향과 사진을 동시에 설명할 수 없다.", "조사 노트", "모순 기록", new[] { "s5_hall", "s5_house" })
            };

            return CreateStage(folder, "Stage05.asset", "stage_05", "19시의 그림자", "문서·증언·태양 그림자를 함께 사용해 최종 배치를 복원하세요.", solution, clues, CreateInitialThreeByThree(), 19f);
        }

        /// <summary>
        /// Stage Asset을 생성하거나 갱신합니다.
        /// </summary>
        private static MapStageDefinitionSO CreateStage(
            string folder,
            string fileName,
            string id,
            string displayName,
            string objective,
            MapSolutionSO solution,
            IReadOnlyList<ClueDefinitionSO> clues,
            IReadOnlyList<Vector2Int> initialCells,
            float initialTime)
        {
            MapStageDefinitionSO stage = GetOrCreateAsset<MapStageDefinitionSO>($"{folder}/{fileName}");
            stage.Configure(id, displayName, objective, solution, clues, initialCells, initialTime);
            EditorUtility.SetDirty(stage);
            return stage;
        }

        /// <summary>
        /// Solution Asset을 생성하거나 갱신합니다.
        /// </summary>
        private static MapSolutionSO CreateSolution(string folder, string fileName, IReadOnlyList<MapSolutionSO.Entry> entries)
        {
            MapSolutionSO solution = GetOrCreateAsset<MapSolutionSO>($"{folder}/{fileName}");
            solution.Configure(entries);
            EditorUtility.SetDirty(solution);
            return solution;
        }

        /// <summary>
        /// 자연어 Clue Asset을 생성하거나 갱신합니다.
        /// </summary>
        private static ClueDefinitionSO CreateClue(
            string folder,
            string fileName,
            string id,
            string text,
            string speaker,
            string source,
            IReadOnlyList<string> relatedSolutionIds)
        {
            ClueDefinitionSO clue = GetOrCreateAsset<ClueDefinitionSO>($"{folder}/{fileName}");
            clue.Configure(id, text, speaker, source, relatedSolutionIds);
            EditorUtility.SetDirty(clue);
            return clue;
        }

        /// <summary>
        /// 정답 한 항목을 생성해 ID, 정의, Anchor, 회전을 설정합니다.
        /// </summary>
        private static MapSolutionSO.Entry CreateSolutionEntry(string solutionId, MapPlaceableDefinitionSO definition, Vector2Int anchor, int rotationQuarterTurns)
        {
            MapSolutionSO.Entry entry = new MapSolutionSO.Entry();
            entry.Configure(solutionId, definition, anchor, rotationQuarterTurns);
            return entry;
        }

        /// <summary>
        /// 모든 Stage의 시작 상태로 사용할 중앙 3x3 연결 Cell 목록을 생성합니다.
        /// </summary>
        private static List<Vector2Int> CreateInitialThreeByThree()
        {
            List<Vector2Int> cells = new List<Vector2Int>(9);

            for (int y = -1; y <= 1; y++)
            {
                for (int x = -1; x <= 1; x++)
                    cells.Add(new Vector2Int(x, y));
            }

            return cells;
        }

        /// <summary>
        /// Stage 전용 데이터 폴더를 보장하고 경로를 반환합니다.
        /// </summary>
        private static string EnsureStageFolder(string stageFolderName)
        {
            string folder = $"{STAGE_ROOT_FOLDER}/{stageFolderName}";
            EnsureFolder(folder);
            return folder;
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
