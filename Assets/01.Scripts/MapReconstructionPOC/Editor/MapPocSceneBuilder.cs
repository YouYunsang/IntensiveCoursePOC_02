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
                CreateClue(folder, "Clue01.asset", "s1_c1", "낡은 구청 측량도에 연필 메모가 남아 있다. '마을의 중심을 남북으로 가르는 좁은 길 하나.' 도로는 지도 한가운데 칸에 있었다.", "구청 측량도", "문서", new[] { "s1_road" }),
                CreateClue(folder, "Clue02.asset", "s1_c2", "우리 집은 그 길 바로 서쪽에 붙어 있었어요. 아침마다 문을 열면 길이 오른쪽에 보였죠.", "주민 한나", "증언", new[] { "s1_house", "s1_road" }),
                CreateClue(folder, "Clue03.asset", "s1_c3", "한나 씨 집에 편지를 배달할 때는 길에서 서쪽으로 한 걸음 들어갔습니다. 현관문은 길을 향해, 그러니까 동쪽을 보고 있었어요.", "우편배달부", "증언", new[] { "s1_house" }),
                CreateClue(folder, "Clue04.asset", "s1_c4", "길 동쪽 가장자리에서 돌로 둘러싼 작은 물웅덩이 흔적이 발견됐다. 한나의 집과 길을 사이에 두고 마주 보는 자리다.", "현장 조사 메모", "현장 기록", new[] { "s1_water", "s1_road" }),
                CreateClue(folder, "Clue05.asset", "s1_c5", "찢어진 측량도에는 집, 도로, 물웅덩이 표시가 하나의 가로 눈금 위에 나란히 남아 있다.", "측량도 뒷면 메모", "현장 기록", new[] { "s1_house", "s1_road", "s1_water" })
            };

            return CreateStage(folder, "Stage01.asset", "stage_01", "기초 복원", "도심 복원 작업의 첫 구역입니다. 측량도와 주민 증언을 대조해 집·도로·물터의 위치와 방향을 복원하세요.", solution, clues, CreateInitialThreeByThree(), 12f);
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
                CreateClue(folder, "Clue01.asset", "s2_c1", "회관은 광장의 북동쪽 모서리에 있었어요. 위에서 보면 L자였고, 북동쪽 칸에서 서쪽 한 칸과 남쪽 한 칸으로 이어졌습니다. 회관의 앞면은 남쪽을 향했죠.", "전직 관리인", "증언", new[] { "s2_hall" }),
                CreateClue(folder, "Clue02.asset", "s2_c2", "옛 주소 대장에는 이렇게 적혀 있다. '북서쪽 모서리의 작은 집. 출입문은 남쪽을 향함.'", "옛 주소 대장", "문서", new[] { "s2_house" }),
                CreateClue(folder, "Clue03.asset", "s2_c3", "도로 보수 장부의 작업 구간은 광장 가운데 가로줄이다. 서쪽 모서리에서 중앙까지 두 칸을 동서 방향으로 포장했다고 적혀 있다.", "도로 보수 기록", "문서", new[] { "s2_road_w", "s2_road_c" }),
                CreateClue(folder, "Clue04.asset", "s2_c4", "배수구 사진을 자세히 보면 물웅덩이는 중앙 도로의 바로 남쪽 한 칸에 있다. 도로 경계석과 배수구가 함께 찍혀 있어 위치를 확인할 수 있다.", "배수구 사진", "물리 단서", new[] { "s2_water", "s2_road_c" }),
                CreateClue(folder, "Clue05.asset", "s2_c5", "아니에요. 물은 길 북쪽에 있었어요. 회관 가까이에 있었던 걸 분명히 기억합니다.", "주민 로웰", "증언", new[] { "s2_water" }),
                CreateClue(folder, "Clue06.asset", "s2_c6", "원본 필름과 날짜 기록을 대조한 결과, 배수구 사진은 로웰이 말한 바로 그날 촬영된 것이 맞다. 사진 속 물웅덩이는 중앙 도로 남쪽에 있다.", "사진 감정 보고서", "감정 기록", new[] { "s2_water" })
            };

            return CreateStage(folder, "Stage02.asset", "stage_02", "엇갈린 기억", "같은 장소를 두고 주민의 기억과 사진 기록이 엇갈립니다. 단서의 출처를 비교해 회관 주변 지도를 복원하세요.", solution, clues, CreateInitialThreeByThree(), 12f);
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
                CreateClue(folder, "Clue01.asset", "s3_c1", "찢어진 측량도에서 중앙 도로의 선은 동쪽 가장자리에서 끊기지 않는다. 중앙 칸에서 동쪽으로 한 칸 더 도로가 이어지고, 그 다음 칸에서 집 표시와 만난다.", "확장 측량 기록", "문서", new[] { "s3_road_c", "s3_road_e", "s3_house" }),
                CreateClue(folder, "Clue02.asset", "s3_c2", "우리 집은 옛 지도에 안 나온 동쪽 끝에 있었어요. 현관문을 열면 바로 서쪽의 길 끝이 보였습니다.", "집주인", "증언", new[] { "s3_house" }),
                CreateClue(folder, "Clue03.asset", "s3_c3", "그 집 바로 남쪽 한 칸에는 작은 물터가 있었습니다. 내가 그 옆에서 낚싯줄을 말리곤 해서 위치를 확실히 기억해요.", "어부의 메모", "현장 기록", new[] { "s3_water", "s3_house" }),
                CreateClue(folder, "Clue04.asset", "s3_c4", "건축 허가도에 따르면 회관은 기존 지도의 북서쪽 모서리 칸을 차지했다. 거기서 동쪽 한 칸, 그리고 북쪽 경계 밖으로 한 칸 더 이어지는 L자 건물이었다.", "건축 허가도", "문서", new[] { "s3_hall" }),
                CreateClue(folder, "Clue05.asset", "s3_c5", "찢어진 종이의 남은 선을 맞춰 보니 북서쪽 회관은 위쪽으로, 동쪽 길은 집과 물터 쪽으로 더 이어진다. 현재 보이는 지도 바깥에도 실제 공간이 있었다.", "찢어진 지도 뒷면", "복원 메모", new[] { "s3_hall", "s3_house", "s3_water" })
            };

            return CreateStage(folder, "Stage03.asset", "stage_03", "경계 밖의 거리", "오래된 지도의 가장자리가 찢겨 나갔습니다. 남은 기록을 따라 필요한 칸을 확장하고 지도 밖으로 이어진 거리까지 복원하세요.", solution, clues, CreateInitialThreeByThree(), 12f);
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
                CreateClue(folder, "Clue01.asset", "s4_c1", "회관 도면 한쪽에 '현장 설치 시 시계 방향 90° 회전'이라는 붉은 도장이 찍혀 있다. 실제 회관은 중앙 칸과 그 동쪽 한 칸, 남쪽 한 칸을 차지했다.", "건축 도면", "문서", new[] { "s4_hall" }),
                CreateClue(folder, "Clue02.asset", "s4_c2", "우편 기록에는 서쪽 집의 현관이 '회관 쪽'이라고 적혀 있다. 서쪽 집에서 회관은 동쪽에 있으므로 현관도 동쪽을 향했다.", "우편 기록", "문서", new[] { "s4_house_w", "s4_hall" }),
                CreateClue(folder, "Clue03.asset", "s4_c3", "남동쪽 집에서는 회관의 남쪽 부분이 대각선으로 보였어요. 우리 집 현관은 서쪽을 향하고 있었습니다.", "주민 증언", "증언", new[] { "s4_house_se", "s4_hall" }),
                CreateClue(folder, "Clue04.asset", "s4_c4", "남서쪽 모서리에서 낡은 도로 표지판이 발견됐다. 표지의 화살표가 좌우를 가리키고 있어 길은 동서 방향이었다.", "도로 표식", "현장 기록", new[] { "s4_road" }),
                CreateClue(folder, "Clue05.asset", "s4_c5", "토지 대장에는 북동쪽 모서리 칸이 '공용 물터'로 적혀 있다. 회관이나 어느 주택의 부지와도 겹치지 않는 자리다.", "토지 대장", "문서", new[] { "s4_water" })
            };

            return CreateStage(folder, "Stage04.asset", "stage_04", "돌아간 L자 회관", "회관 도면은 현장에서 90도 돌아간 채 시공되었습니다. 주변 기록을 대조해 실제 L자 모양과 건물 방향을 복원하세요.", solution, clues, CreateInitialThreeByThree(), 12f);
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
                CreateClue(folder, "Clue01.asset", "s5_c1", "도로 관리도에는 남쪽 가장자리 전체에 굵은 선 하나가 좌우로 이어져 있다. 서쪽, 가운데, 동쪽 세 칸이 모두 같은 동서 방향 도로다.", "도로 관리도", "문서", new[] { "s5_road_w", "s5_road_c", "s5_road_e" }),
                CreateClue(folder, "Clue02.asset", "s5_c2", "회관 원본 도면에는 회전 표시가 없다. 서쪽 가운데 칸에서 시작한 L자 건물이 오른쪽 한 칸과 위쪽 한 칸까지 이어져 있다.", "회관 도면", "문서", new[] { "s5_hall" }),
                CreateClue(folder, "Clue03.asset", "s5_c3", "회관의 오른쪽 끝을 지나 한 칸 더 가면 작은 집이 나왔어요. 그 집 현관은 회관을 바라보는 서쪽 방향이었습니다.", "배달원", "증언", new[] { "s5_house", "s5_hall" }),
                CreateClue(folder, "Clue04.asset", "s5_c4", "현장 스케치에는 작은 집의 바로 북쪽 한 칸에 물터 표시가 그려져 있다.", "현장 스케치", "현장 기록", new[] { "s5_water", "s5_house" }),
                CreateClue(folder, "Clue05.asset", "s5_c5", "오후 7시에 찍힌 사진이다. 해가 서쪽 낮은 곳에 있어 높은 회관의 그림자가 동쪽으로 길게 뻗고, 그림자 끝이 작은 집 쪽에 닿아 있다. 지도 시간을 19:00에 맞추면 같은 방향을 확인할 수 있다.", "19:00 사진", "물리 단서", new[] { "s5_hall", "s5_house" }),
                CreateClue(folder, "Clue06.asset", "s5_c6", "회관은 집의 동쪽에 있었어요. 그건 확실합니다. 해 질 무렵에도 두 건물 위치는 그대로였어요.", "목격자 빈센트", "증언", new[] { "s5_hall", "s5_house" })
            };

            return CreateStage(folder, "Stage05.asset", "stage_05", "19시의 그림자", "마지막 기록은 오후 7시에 찍힌 사진입니다. 위치 기록과 증언, 실제 태양 그림자를 함께 대조해 최종 지도를 완성하세요.", solution, clues, CreateInitialThreeByThree(), 19f);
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
