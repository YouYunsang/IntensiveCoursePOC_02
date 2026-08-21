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
        /// Stage 1: 브람 구시가지 중심 거리의 첫 기준점을 복원하는 문제를 구성합니다.
        /// </summary>
        private static MapStageDefinitionSO ConfigureStage01(MapPlaceableDefinitionSO house, MapPlaceableDefinitionSO hall, MapPlaceableDefinitionSO road, MapPlaceableDefinitionSO water)
        {
            string folder = EnsureStageFolder("Stage01");
            MapSolutionSO solution = CreateSolution(folder, "Solution_Stage01.asset", new[]
            {
                CreateSolutionEntry("core_hana_house", house, new Vector2Int(-1, 0), 1),
                CreateSolutionEntry("core_center_road", road, new Vector2Int(0, 0), 0),
                CreateSolutionEntry("core_old_well", water, new Vector2Int(1, 0), 0)
            });

            List<ClueDefinitionSO> clues = new List<ClueDefinitionSO>
            {
                CreateClue(folder, "Clue01.asset", "s1_c1", "시청 기록보관실에서 구시가지 중심부가 남아 있는 측량도 한 장을 찾았다. 지도 한가운데에는 남북으로 난 좁은 길이 표시되어 있다.", "구시가지 측량도", "문서", new[] { "core_center_road" }),
                CreateClue(folder, "Clue02.asset", "s1_c2", "우리 집은 그 길 바로 서쪽에 붙어 있었어요. 현관을 열면 길이 정면 오른쪽에 보여서 문은 동쪽을 향했습니다.", "주민 한나", "증언", new[] { "core_hana_house", "core_center_road" }),
                CreateClue(folder, "Clue03.asset", "s1_c3", "길 건너편에는 오래된 공동 우물이 있었어요. 한나 씨 집에서 보면 길을 사이에 두고 정확히 동쪽이었죠.", "우편배달부 에른", "증언", new[] { "core_old_well", "core_hana_house", "core_center_road" }),
                CreateClue(folder, "Clue04.asset", "s1_c4", "측량도에 남은 세 표식은 같은 가로 눈금 위에 있다. 서쪽부터 주택, 중앙 길, 공동 우물 순서다.", "측량도 뒷면 메모", "현장 기록", new[] { "core_hana_house", "core_center_road", "core_old_well" }),
                CreateClue(folder, "Clue05.asset", "s1_c5", "우선 남아 있는 중심 구역부터 맞춰 보자. 측량도 가장자리의 잘린 선을 보면 이후 조사에서 바깥 구역이 더 이어질 가능성이 있다.", "복원가의 작업 일지", "조사 기록", new[] { "core_hana_house", "core_center_road", "core_old_well" })
            };

            return CreateStage(folder, "Stage01.asset", "stage_01", "남아 있는 중심 거리", "기록에서 사라진 브람 구시가지를 복원하는 첫 조사입니다. 남아 있는 측량도와 주민의 기억을 맞춰 중심 거리의 기준점을 복원하세요.", solution, clues, CreateInitialThreeByThree(), 12f);
        }
        /// <summary>
        /// Stage 2: Stage 1 지도를 유지한 채 북쪽 광장과 회관을 누적 확장하는 문제를 구성합니다.
        /// </summary>
        private static MapStageDefinitionSO ConfigureStage02(MapPlaceableDefinitionSO house, MapPlaceableDefinitionSO hall, MapPlaceableDefinitionSO road, MapPlaceableDefinitionSO water)
        {
            string folder = EnsureStageFolder("Stage02");
            MapSolutionSO solution = CreateSolution(folder, "Solution_Stage02.asset", new[]
            {
                CreateSolutionEntry("core_hana_house", house, new Vector2Int(-1, 0), 1),
                CreateSolutionEntry("core_center_road", road, new Vector2Int(0, 0), 0),
                CreateSolutionEntry("core_old_well", water, new Vector2Int(1, 0), 0),
                CreateSolutionEntry("north_marta_house", house, new Vector2Int(-1, 1), 2),
                CreateSolutionEntry("north_road", road, new Vector2Int(0, 1), 0),
                CreateSolutionEntry("north_town_hall", hall, new Vector2Int(1, 2), 2)
            });

            List<ClueDefinitionSO> clues = new List<ClueDefinitionSO>
            {
                CreateClue(folder, "Clue01.asset", "s2_c1", "중심 거리의 북쪽 끝에서도 같은 포장 흔적이 발견됐다. 첫 지도 중앙의 길은 북쪽으로 한 칸 더 이어져 있었다.", "도로 조사 기록", "현장 기록", new[] { "core_center_road", "north_road" }),
                CreateClue(folder, "Clue02.asset", "s2_c2", "옛 주소 대장에는 '한나의 집 바로 북쪽, 마르타의 집. 현관은 남쪽'이라고 적혀 있다.", "구시가지 주소 대장", "문서", new[] { "core_hana_house", "north_marta_house" }),
                CreateClue(folder, "Clue03.asset", "s2_c3", "회관 도면은 북쪽 경계 밖까지 이어진다. 위쪽에 두 칸이 나란히 있고 그중 동쪽 칸에서 한 칸 아래로 내려오는 L자 형태이며, 출입구는 남쪽을 향한다.", "옛 회관 건축 도면", "문서", new[] { "north_town_hall" }),
                CreateClue(folder, "Clue04.asset", "s2_c4", "기존 측량도의 윗부분이 잘려 있었다. 회관의 북쪽 두 칸은 첫 측량도 경계 바깥에 이어져 있어, 복원 지도도 북쪽으로 더 넓혀야 한다.", "찢어진 측량도 조각", "물리 단서", new[] { "north_town_hall" }),
                CreateClue(folder, "Clue05.asset", "s2_c5", "회관은 길 서쪽에 있었던 것 같아요. 마르타 씨 집 너머였다고 기억합니다.", "노인 로웰", "증언", new[] { "north_town_hall", "north_marta_house" }),
                CreateClue(folder, "Clue06.asset", "s2_c6", "회관 허가도에는 북쪽 길의 동쪽이 회관 부지로 명확히 표시되어 있다. 로웰의 기억과는 반대다.", "건축 허가도", "공식 기록", new[] { "north_town_hall", "north_road" })
            };

            return CreateStage(folder, "Stage02.asset", "stage_02", "북쪽 광장의 기록", "중심 거리의 북쪽에서 새 기록이 발견되었습니다. 이전에 복원한 지도는 그대로 둔 채 북쪽 경계를 넓혀 광장과 회관을 이어 붙이세요.", solution, clues, CreateInitialThreeByThree(), 12f);
        }
        /// <summary>
        /// Stage 3: 중심 지도의 동쪽으로 도로와 주거 구역을 누적 확장하는 문제를 구성합니다.
        /// </summary>
        private static MapStageDefinitionSO ConfigureStage03(MapPlaceableDefinitionSO house, MapPlaceableDefinitionSO hall, MapPlaceableDefinitionSO road, MapPlaceableDefinitionSO water)
        {
            string folder = EnsureStageFolder("Stage03");
            MapSolutionSO solution = CreateSolution(folder, "Solution_Stage03.asset", new[]
            {
                CreateSolutionEntry("core_hana_house", house, new Vector2Int(-1, 0), 1),
                CreateSolutionEntry("core_center_road", road, new Vector2Int(0, 0), 0),
                CreateSolutionEntry("core_old_well", water, new Vector2Int(1, 0), 0),
                CreateSolutionEntry("north_marta_house", house, new Vector2Int(-1, 1), 2),
                CreateSolutionEntry("north_road", road, new Vector2Int(0, 1), 0),
                CreateSolutionEntry("north_town_hall", hall, new Vector2Int(1, 2), 2),
                CreateSolutionEntry("east_turn_road", road, new Vector2Int(0, -1), 1),
                CreateSolutionEntry("east_road_1", road, new Vector2Int(1, -1), 1),
                CreateSolutionEntry("east_road_2", road, new Vector2Int(2, -1), 1),
                CreateSolutionEntry("east_fisher_house", house, new Vector2Int(3, -1), 3),
                CreateSolutionEntry("east_water", water, new Vector2Int(3, 0), 0)
            });

            List<ClueDefinitionSO> clues = new List<ClueDefinitionSO>
            {
                CreateClue(folder, "Clue01.asset", "s3_c1", "배달 노선표에는 중심 길의 남쪽 한 칸에서 길이 동쪽으로 꺾였다고 적혀 있다. 그 칸을 포함해 동서 방향 길이 세 칸 이어진다.", "우편 배달 노선표", "문서", new[] { "core_center_road", "east_turn_road", "east_road_1", "east_road_2" }),
                CreateClue(folder, "Clue02.asset", "s3_c2", "찢어진 지도의 동쪽 끝에서 도로 선이 종이 밖으로 계속 이어진다. 경계 너머에도 길이 적어도 두 구획 더 이어졌던 흔적이 남아 있다.", "동쪽 측량도 조각", "물리 단서", new[] { "east_road_2", "east_fisher_house" }),
                CreateClue(folder, "Clue03.asset", "s3_c3", "우리 집은 그 동쪽 길의 맨 끝에 있었어요. 현관을 열면 바로 서쪽으로 길이 이어졌습니다.", "어부 요한", "증언", new[] { "east_fisher_house", "east_road_2" }),
                CreateClue(folder, "Clue04.asset", "s3_c4", "요한의 집 북쪽 벽 옆에는 작은 물터가 있었다. 집에서 한 칸 북쪽 자리다.", "어부의 작업 메모", "현장 기록", new[] { "east_water", "east_fisher_house" }),
                CreateClue(folder, "Clue05.asset", "s3_c5", "종이가 끝난 곳이 마을의 끝은 아니었습니다. 동쪽 길을 따라가면 집과 물터가 더 있었어요.", "배달원 에른", "증언", new[] { "east_fisher_house", "east_water" })
            };

            return CreateStage(folder, "Stage03.asset", "stage_03", "동쪽으로 끊긴 길", "복원한 중심 거리에서 동쪽으로 이어지는 배달 노선이 확인되었습니다. 기존 지도를 보존한 채 필요한 가장자리 셀을 확장해 동쪽 거리를 복원하세요.", solution, clues, CreateInitialThreeByThree(), 12f);
        }
        /// <summary>
        /// Stage 4: 남서쪽 L자 별관을 누적 지도에 연결하며 회전을 해석하는 문제를 구성합니다.
        /// </summary>
        private static MapStageDefinitionSO ConfigureStage04(MapPlaceableDefinitionSO house, MapPlaceableDefinitionSO hall, MapPlaceableDefinitionSO road, MapPlaceableDefinitionSO water)
        {
            string folder = EnsureStageFolder("Stage04");
            MapSolutionSO solution = CreateSolution(folder, "Solution_Stage04.asset", new[]
            {
                CreateSolutionEntry("core_hana_house", house, new Vector2Int(-1, 0), 1),
                CreateSolutionEntry("core_center_road", road, new Vector2Int(0, 0), 0),
                CreateSolutionEntry("core_old_well", water, new Vector2Int(1, 0), 0),
                CreateSolutionEntry("north_marta_house", house, new Vector2Int(-1, 1), 2),
                CreateSolutionEntry("north_road", road, new Vector2Int(0, 1), 0),
                CreateSolutionEntry("north_town_hall", hall, new Vector2Int(1, 2), 2),
                CreateSolutionEntry("east_turn_road", road, new Vector2Int(0, -1), 1),
                CreateSolutionEntry("east_road_1", road, new Vector2Int(1, -1), 1),
                CreateSolutionEntry("east_road_2", road, new Vector2Int(2, -1), 1),
                CreateSolutionEntry("east_fisher_house", house, new Vector2Int(3, -1), 3),
                CreateSolutionEntry("east_water", water, new Vector2Int(3, 0), 0),
                CreateSolutionEntry("southwest_annex", hall, new Vector2Int(-2, -1), 1),
                CreateSolutionEntry("southwest_cistern", water, new Vector2Int(-1, -2), 0),
                CreateSolutionEntry("southwest_keeper_house", house, new Vector2Int(0, -2), 0)
            });

            List<ClueDefinitionSO> clues = new List<ClueDefinitionSO>
            {
                CreateClue(folder, "Clue01.asset", "s4_c1", "화재 뒤 작성된 소방대 기록에 '중심 구역 남서쪽 바깥의 회관 별관'이라는 문장이 남아 있다. 지금까지 복원한 구역보다 서쪽과 남쪽으로 더 이어졌다는 뜻이다.", "소방대 복구 기록", "문서", new[] { "southwest_annex" }),
                CreateClue(folder, "Clue02.asset", "s4_c2", "별관 도면은 L자다. 서쪽 바깥에서 위아래 두 칸이 붙어 있고, 그중 위쪽 칸에서 동쪽으로 한 칸 뻗는다. 출입구는 동쪽을 향했다.", "별관 건축 도면", "문서", new[] { "southwest_annex" }),
                CreateClue(folder, "Clue03.asset", "s4_c3", "별관 아래쪽 날개 바로 동쪽에는 소방용 물 저장고가 있었다.", "소방 장비 목록", "문서", new[] { "southwest_annex", "southwest_cistern" }),
                CreateClue(folder, "Clue04.asset", "s4_c4", "관리인 집은 물 저장고 바로 동쪽이었어요. 현관은 북쪽을 향해서 중심 거리 쪽을 바라봤습니다.", "관리인 딸 엘라", "증언", new[] { "southwest_keeper_house", "southwest_cistern" }),
                CreateClue(folder, "Clue05.asset", "s4_c5", "그을린 지적도 조각을 기존 지도와 맞추자 별관, 물 저장고, 관리인 집이 남서쪽 가장자리에 연속해서 이어진다.", "그을린 지적도", "물리 단서", new[] { "southwest_annex", "southwest_cistern", "southwest_keeper_house" })
            };

            return CreateStage(folder, "Stage04.asset", "stage_04", "남서쪽 별관", "화재 복구 기록에서 중심 구역 남서쪽의 회관 별관이 확인되었습니다. L자 도면의 회전을 해석하고 이전 지도에 남서쪽 구역을 이어 붙이세요.", solution, clues, CreateInitialThreeByThree(), 12f);
        }
        /// <summary>
        /// Stage 5: 누적 지도 전체와 19시 그림자를 이용하는 최종 문제를 구성합니다.
        /// </summary>
        private static MapStageDefinitionSO ConfigureStage05(MapPlaceableDefinitionSO house, MapPlaceableDefinitionSO hall, MapPlaceableDefinitionSO road, MapPlaceableDefinitionSO water)
        {
            string folder = EnsureStageFolder("Stage05");
            MapSolutionSO solution = CreateSolution(folder, "Solution_Stage05.asset", new[]
            {
                CreateSolutionEntry("core_hana_house", house, new Vector2Int(-1, 0), 1),
                CreateSolutionEntry("core_center_road", road, new Vector2Int(0, 0), 0),
                CreateSolutionEntry("core_old_well", water, new Vector2Int(1, 0), 0),
                CreateSolutionEntry("north_marta_house", house, new Vector2Int(-1, 1), 2),
                CreateSolutionEntry("north_road", road, new Vector2Int(0, 1), 0),
                CreateSolutionEntry("north_town_hall", hall, new Vector2Int(1, 2), 2),
                CreateSolutionEntry("east_turn_road", road, new Vector2Int(0, -1), 1),
                CreateSolutionEntry("east_road_1", road, new Vector2Int(1, -1), 1),
                CreateSolutionEntry("east_road_2", road, new Vector2Int(2, -1), 1),
                CreateSolutionEntry("east_fisher_house", house, new Vector2Int(3, -1), 3),
                CreateSolutionEntry("east_water", water, new Vector2Int(3, 0), 0),
                CreateSolutionEntry("southwest_annex", hall, new Vector2Int(-2, -1), 1),
                CreateSolutionEntry("southwest_cistern", water, new Vector2Int(-1, -2), 0),
                CreateSolutionEntry("southwest_keeper_house", house, new Vector2Int(0, -2), 0),
                CreateSolutionEntry("final_east_road", road, new Vector2Int(2, 1), 1),
                CreateSolutionEntry("final_watch_house", house, new Vector2Int(3, 1), 3),
                CreateSolutionEntry("final_water", water, new Vector2Int(3, 2), 0)
            });

            List<ClueDefinitionSO> clues = new List<ClueDefinitionSO>
            {
                CreateClue(folder, "Clue01.asset", "s5_c1", "마지막 봉투에는 오후 7시 무렵 북쪽 회관을 찍은 사진이 들어 있었다. 높은 회관의 그림자가 동쪽으로 뻗어 길 하나를 가로지른 뒤 작은 집에 닿는다.", "19시 사진", "물리 단서", new[] { "north_town_hall", "final_east_road", "final_watch_house" }),
                CreateClue(folder, "Clue02.asset", "s5_c2", "도로 관리 장부에는 '회관 동쪽 한 칸, 경비원 집 서쪽 한 칸 사이의 동서 방향 길'이라고 적혀 있다.", "도로 관리 장부", "문서", new[] { "final_east_road", "north_town_hall", "final_watch_house" }),
                CreateClue(folder, "Clue03.asset", "s5_c3", "경비원 집 현관은 회관 쪽을 향했습니다. 집에서 회관은 서쪽이었으니 문도 서쪽을 봤죠.", "경비원 아내", "증언", new[] { "final_watch_house", "north_town_hall" }),
                CreateClue(folder, "Clue04.asset", "s5_c4", "현장 스케치에는 경비원 집 바로 북쪽 한 칸에 작은 물터가 표시되어 있다.", "현장 스케치", "현장 기록", new[] { "final_water", "final_watch_house" }),
                CreateClue(folder, "Clue05.asset", "s5_c5", "사진 필름의 촬영 기록은 19:03이다. 지도 시간을 19:00 전후로 맞추면 서쪽의 낮은 해 때문에 회관 그림자가 동쪽으로 길게 뻗는 것을 확인할 수 있다.", "필름 감정 보고서", "감정 기록", new[] { "north_town_hall", "final_watch_house" }),
                CreateClue(folder, "Clue06.asset", "s5_c6", "회관은 경비원 집 동쪽에 있었어요. 해 질 무렵에도 그 위치는 분명했습니다.", "목격자 빈센트", "증언", new[] { "north_town_hall", "final_watch_house" })
            };

            return CreateStage(folder, "Stage05.asset", "stage_05", "19시의 마지막 사진", "지금까지 복원한 지도와 마지막 사진을 연결할 차례입니다. 동쪽 가장자리를 조금 더 넓히고 19시의 실제 그림자를 이용해 마지막 모순을 해결하세요.", solution, clues, CreateInitialThreeByThree(), 19f);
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
