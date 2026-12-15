using System.IO;
using System.Linq;
using JobExperienceWorld.Character;
using JobExperienceWorld.Maze;
using JobExperienceWorld.Paint;
using JobExperienceWorld.Player;
using JobExperienceWorld.Race;
using JobExperienceWorld.World;
using Oculus.Interaction.Editor.QuickActions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 체험 월드 씬(World.unity)을 만든다. 오픈월드: 중앙 광장에서 사방 구역으로 자유롭게 걸어간다.
/// TestScene을 복사해 네트워크·VR 리그·캐릭터 패널·거울을 그대로 가져오고, 텔레포트를 끄고, 앉아서 하는 스틱 이동을 붙인다.
/// 다시 실행하면 World.unity를 처음부터 다시 만든다 (직접 고친 내용은 사라짐).
///
/// 배치 (단위 m, 광장 중심 = 원점, 북쪽 = +z, 땅 윗면 y=0, 땅 x -70~70 · z -60~105):
///   중앙 광장 26×26 — 북쪽 벽 가운데 거울·그 왼쪽 캐릭터 선택 패널, 남쪽 절반에 스폰 20곳, 사방 출구 안내판
///   동쪽: 트램폴린 구역 — 매트 바닥 전체가 트램폴린 (그 자리에서 계속 튐)
///   북쪽: 정원 공원 (땅 위, 분수·나무·꽃밭·라운지), 동쪽 x=14 길로 호수와 이어짐
///   서쪽: 물감총 아레나(문 앞 로비), 남쪽: 캐릭터 전시 정원 · 꽃 포토존
///   빈 땅: 공원 자연 (Polytope Low Poly Environment 나무·덤불·바위·풀꽃, 가장자리 소나무 숲)
/// </summary>
public static class WorldBuilder
{
    private const string SourceScenePath = "Assets/_Project/Scenes/TestScene.unity";
    private const string WorldScenePath = "Assets/_Project/Scenes/World.unity";
    private const string MaterialFolder = "Assets/_Project/Art/Materials";
    private const string VignetteShader = "JobExperience/ComfortVignette";
    private const int SpawnCount = 20;

    private static Font _font;
    private static Sprite _uiSprite;

    [MenuItem("Tools/Setup/Build World Scene")]
    public static void Build() => Build(true);

    // askToReplace=false: 확인 창 없이 다시 만든다 (MCP·스크립트용)
    public static void Build(bool askToReplace)
    {
        if (askToReplace && File.Exists(WorldScenePath) &&
            !EditorUtility.DisplayDialog("World Scene", $"{WorldScenePath} 를 다시 만듭니다. 이 씬에서 직접 고친 내용은 사라집니다.", "다시 만들기", "취소"))
        {
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        // 이미 있으면 파일만 덮어써 .meta(GUID)를 유지한다 (CopyAsset은 매번 새 GUID를 만들어 Build Settings 참조가 어긋난다)
        if (File.Exists(WorldScenePath))
        {
            File.Copy(SourceScenePath, WorldScenePath, true);
            AssetDatabase.ImportAsset(WorldScenePath, ImportAssetOptions.ForceUpdate);
        }
        else if (!AssetDatabase.CopyAsset(SourceScenePath, WorldScenePath))
        {
            Debug.LogError($"[WorldBuilder] {SourceScenePath} 복사 실패");
            return;
        }

        var scene = EditorSceneManager.OpenScene(WorldScenePath, OpenSceneMode.Single);
        _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        _uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        _naturePrefabs = null;
        _groundShapes.Clear();
        _terrain = null;

        // 캐릭터 구성(플레이어 프리팹 아바타, 선택 패널, 깊이 비우기까지 포함한 최신 거울)을 이 씬에도 맞춘다.
        CharacterSetupBuilder.Apply();

        RemoveTestOnlyObjects();
        DisableTeleport();
        var environment = new GameObject("Environment").transform;

        BuildGround(environment);
        BuildPlaza(environment);
        BuildGardenPark(environment);
        var arenaRoom = BuildArenaRoom();
        BuildArenaGate(environment);
        var raceRoom = BuildRaceRoom();
        BuildRaceGate(environment);
        var mazeRoom = BuildMazeRoom();
        BuildMazeGate(environment);
        BuildGallery(environment);
        BuildDecor(environment);
        BuildNature(environment);
        ReplaceRailsWithFences(environment);
        PaintTerrain();
        SetupSpawnPoints();
        SetupLocomotion();
        SetupPhotoCamera();
        BuildSettingsMenu();
        SetupZones(environment, arenaRoom, raceRoom, mazeRoom);
        KeepExp2FogVariants();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        SetAsFirstBuildScene();
        AssetDatabase.SaveAssets();

        Debug.Log($"[WorldBuilder] {WorldScenePath} 생성 완료 (허브: 광장 · 마을(포토존) · 정원 공원 · 호수 · 아레나 입구 · 전시관 + 물감총 경기장 방). Build Settings: Title(0) · World(1)");

        // 도메인 리로드가 꺼진 프로젝트라, 닫힌 씬의 OVRCameraRig가 Application.onBeforeRender에 남긴 콜백이
        // 계속 불려 MissingReferenceException이 난다. 스크립트를 다시 불러와 정적 이벤트를 비운다.
        EditorUtility.RequestScriptReload();
    }

    // ───────────────────────────── 준비 ─────────────────────────────

    private static void RemoveTestOnlyObjects()
    {
        DestroyRoot("Floor");
        DestroyRoot("ISDK_TeleportInteraction");

        // TestScene의 잡기 연습(탁자·큐브·스냅 존)은 월드에 넣지 않는다
        foreach (var go in EditorSceneManager.GetActiveScene().GetRootGameObjects()
                     .Where(g => g.name == "Table" || g.name.StartsWith("GrabCube") || g.name.StartsWith("ISDK_SnapZone")).ToArray())
        {
            Object.DestroyImmediate(go);
        }
    }

    // Interaction SDK 이동(텔레포트·회전·터널 효과)은 스틱 이동과 겹치므로 오브젝트째 끈다 (잡기·UI 레이는 유지).
    // 컴포넌트만 골라 끄면 터널 효과(TunnelingEffect)는 켜진 채 세기 조절만 멈춰 시야를 계속 가린다.
    private static readonly string[] SdkLocomotionObjects =
    {
        "Locomotor",                                  // 몸 텔레포트, 이동 터널 효과
        "LocomotionControllerInteractorGroup",        // 컨트롤러 텔레포트·회전 (양손)
        "MicroGesturesLocomotionHandInteractorGroup", // 손 제스처 텔레포트·회전 (양손)
    };

    internal static void DisableTeleport()
    {
        var rig = Object.FindAnyObjectByType<OVRCameraRig>(FindObjectsInactive.Include);
        if (rig == null)
        {
            return;
        }

        var disabled = 0;
        foreach (var t in rig.GetComponentsInChildren<Transform>(true))
        {
            if (System.Array.IndexOf(SdkLocomotionObjects, t.name) >= 0 && t.gameObject.activeSelf)
            {
                t.gameObject.SetActive(false);
                disabled++;
            }
        }

        Debug.Log($"[WorldBuilder] Interaction SDK 이동(텔레포트·회전·터널 효과) 오브젝트 {disabled}개 비활성화");
    }

    private static void DestroyRoot(string name)
    {
        foreach (var go in EditorSceneManager.GetActiveScene().GetRootGameObjects().Where(g => g.name == name))
        {
            Object.DestroyImmediate(go);
        }
    }

    // ───────────────────────────── 땅 ─────────────────────────────

    // 2026-11-16 축소 (트램폴린 삭제, 숲속 마을을 광장 동쪽으로): 예전 x −70~70, z −60~105
    private const float GroundMinX = -42f, GroundMaxX = 68f, GroundMinZ = -58f, GroundMaxZ = 76f;

    // 어디든 걸어 다닐 수 있는 잔디 바닥 (윗면 y=0) + 가장자리 낮은 울타리.
    // 탑에서 떨어져도 땅에 내려설 뿐이고, 땅 밑으로 빠지면 PlayerLocomotion(_fallRespawnY)이 마지막 체크포인트로 돌려보낸다.
    private static void BuildGround(Transform parent)
    {
        var ground = new GameObject("Ground").transform;
        ground.SetParent(parent, false);

        var sizeX = GroundMaxX - GroundMinX;
        var sizeZ = GroundMaxZ - GroundMinZ;
        var centerX = (GroundMinX + GroundMaxX) / 2f;
        var centerZ = (GroundMinZ + GroundMaxZ) / 2f;
        if (!AssetDatabase.IsValidFolder(TerrainFolder))
        {
            AssetDatabase.CreateFolder("Assets/_Project/Art", "Terrain");
        }

        var dataPath = $"{TerrainFolder}/WorldTerrain.asset";
        var data = AssetDatabase.LoadAssetAtPath<TerrainData>(dataPath);
        if (data == null)
        {
            data = new TerrainData();
            AssetDatabase.CreateAsset(data, dataPath);
        }

        data.heightmapResolution = TerrainHeightRes;
        data.size = new Vector3(sizeX, TerrainHeight, sizeZ);
        data.alphamapResolution = TerrainSplatRes;
        data.SetDetailResolution(TerrainDetailRes, 32);
        data.baseMapResolution = 512;
        var heights = new float[TerrainHeightRes, TerrainHeightRes];
        for (var z = 0; z < TerrainHeightRes; z++)
        {
            for (var x = 0; x < TerrainHeightRes; x++)
            {
                var p = new Vector2(GroundMinX + (float)x / (TerrainHeightRes - 1) * sizeX,
                    GroundMinZ + (float)z / (TerrainHeightRes - 1) * sizeZ);
                heights[z, x] = LakeHeight(p);
            }
        }

        data.SetHeights(0, 0, heights);
        data.terrainLayers = new[]
        {
            GroundLayer("Grass", "Grass/Grass_lighted/Grass_lighted_up", 4f),
            GroundLayer("Path", "Dirt/dirt_lighted/dirt_lighted_up", 3f),
            GroundLayer("Plaza", "Dirt/dirt_lighted_rocks/dirt_lighted_rocks_up", 5f),
            GroundLayer("GrassLarge", "Grass/Grass_lighted/Grass_lighted_up", 9.3f),
        };
        // 같은 잔디를 다른 크기·위치·조금 어둡게 깔아 PaintTerrain이 노이즈로 섞는다 → 4 m 반복 무늬와 단조로운 색을 깬다
        data.terrainLayers[3].tileOffset = new Vector2(3.1f, 5.7f);
        data.terrainLayers[3].diffuseRemapMax = new Vector4(0.85f, 0.9f, 0.82f, 1f);

        var materialPath = $"{MaterialFolder}/World_Terrain.mat";
        var shader = Shader.Find("Universal Render Pipeline/Terrain/Lit");
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, materialPath);
        }

        material.shader = shader;
        EditorUtility.SetDirty(material);
        var go = Terrain.CreateTerrainGameObject(data);
        go.name = "Terrain";
        go.transform.SetParent(ground, false);
        go.transform.position = new Vector3(GroundMinX, TerrainBaseY, GroundMinZ);
        _terrain = go.GetComponent<Terrain>();
        _terrain.materialTemplate = material;
        _terrain.drawInstanced = true;
        _terrain.heightmapPixelError = 5f;
        _terrain.basemapDistance = 1000f;
        _terrain.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _terrain.detailObjectDistance = TerrainGrassDistance;
        _terrain.detailObjectDensity = TerrainGrassDensity;
        _terrain.treeDistance = 0f;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.ContributeGI | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.OccluderStatic);
        EditorUtility.SetDirty(data);

        var fence = Mat("World_Fence", new Color(0.55f, 0.42f, 0.3f));
        Block(ground, "Fence_N", new Vector3(centerX, 0.6f, GroundMaxZ - 0.15f), new Vector3(sizeX, 1.2f, 0.3f), fence);
        Block(ground, "Fence_S", new Vector3(centerX, 0.6f, GroundMinZ + 0.15f), new Vector3(sizeX, 1.2f, 0.3f), fence);
        Block(ground, "Fence_E", new Vector3(GroundMaxX - 0.15f, 0.6f, centerZ), new Vector3(0.3f, 1.2f, sizeZ), fence);
        Block(ground, "Fence_W", new Vector3(GroundMinX + 0.15f, 0.6f, centerZ), new Vector3(0.3f, 1.2f, sizeZ), fence);
    }

    // 흙길 (Terrain 길 레이어에 그린다, 오브젝트 없음). from·to는 x나 z 한 축으로만 다르다.
    private static void PathStrip(Vector3 from, Vector3 to, float width)
    {
        var horizontal = Mathf.Abs(to.x - from.x) > Mathf.Abs(to.z - from.z);
        var half = horizontal ? new Vector2(0f, width / 2f) : new Vector2(width / 2f, 0f);
        GroundRect(0, Mathf.Min(from.x, to.x) - half.x, Mathf.Min(from.z, to.z) - half.y, Mathf.Max(from.x, to.x) + half.x, Mathf.Max(from.z, to.z) + half.y);
    }

    // ───────────────────────────── 중앙 광장 (스폰) ─────────────────────────────

    private const float PlazaHalf = 13f;
    // 아치(Daniel EntranceArch, 들보 위 4.9 m) 앞 안내판: 아치 가운데에서 보는 사람 쪽으로 0.75 m, 가운데 높이 4.2 m (사용자가 맞춘 정렬, 2026-11-16)
    private const float ArchSignOut = 0.75f, ArchSignY = 4.2f;
    private const float PanelWallZ = 12.85f;

    private static void BuildPlaza(Transform parent)
    {
        var plaza = new GameObject("CentralPlaza").transform;
        plaza.SetParent(parent, false);

        var wall = Mat("World_LobbyWall", new Color(0.55f, 0.65f, 0.8f));

        GroundRect(1, -PlazaHalf, -PlazaHalf, PlazaHalf, PlazaHalf); // 광장 바닥: 땅 마스크 G 채널 (돌 섞인 흙)
        Block(plaza, "PanelWall", new Vector3(0f, 1.75f, PanelWallZ), new Vector3(12f, 3.5f, 0.3f), wall);

        const float signZ = PanelWallZ - 0.2f;
        Sign(plaza, "Sign_Title", new Vector3(0f, 3.1f, signZ), Vector3.back, 4.5f, 0.7f, "VR 월드", null, 240);

        // 벽에 거울 5개 한 줄, 거울마다 위에 캐릭터 선택 패널 (지시서 027, 조작법 판은 사용자 요청으로 뺐음 2026-11-16)
        PlaceMirrorRow();

        // 광장 출구 안내판 (광장 안쪽을 본다, 제목만 크게 — 사용자 수정 2026-11-16, 북쪽 판은 삭제)
        const float gateSign = PlazaHalf + 1.6f - ArchSignOut; // 동·서·남 출구 아치(BuildPlazaDecor edge) 앞
        Sign(plaza, "Sign_ToVillage", new Vector3(gateSign, ArchSignY, 0f), Vector3.left, 3f, 1f, "마을", null, 240);
        Sign(plaza, "Sign_ToArena", new Vector3(-gateSign, ArchSignY, 0f), Vector3.right, 3f, 1f, PlazaWestSign, null, 240);
        Sign(plaza, "Sign_ToSouth", new Vector3(0f, ArchSignY, -gateSign), Vector3.forward, 3.4f, 1f, "캐릭터 전시관", null, 240);
        BuildPhotoSign(plaza, wall);

        // 광장에서 각 구역으로 가는 길
        PathStrip(new Vector3(-8.5f, 0f, PlazaHalf), new Vector3(-8.5f, 0f, 16f), 3f);
        PathStrip(new Vector3(8.5f, 0f, PlazaHalf), new Vector3(8.5f, 0f, 16f), 3f);
        PathStrip(new Vector3(-10f, 0f, 16f), new Vector3(15.5f, 0f, 16f), 3f);
        PathStrip(new Vector3(PlazaHalf, 0f, 0f), new Vector3(20f, 0f, 0f), 3f);
        PathStrip(new Vector3(-PlazaHalf, 0f, 0f), new Vector3(-25f, 0f, 0f), 3f);
        PathStrip(new Vector3(0f, 0f, -PlazaHalf), new Vector3(0f, 0f, -28f), 3f);
    }

    // ───────────────────────────── 정원 공원 (북쪽, 지상) ─────────────────────────────

    // 광장 북쪽 길(z 16)에서 바로 이어지는 땅 위 정원 22 × 20.6 m: 흙길 십자 · 분수 · 과일나무 · 꽃밭 · 라운지 · 벤치 · 화로.
    // 예전 하늘 정원(y 8)을 엘리베이터·경사로 없이 땅으로 내렸다 (높이 변화·탈것은 멀미가 심해서).
    private const float GardenStart = 30f, GardenEnd = 50.6f, GardenHalf = 11f;

    private static void BuildGardenPark(Transform parent)
    {
        var zone = new GameObject("GardenPark").transform;
        zone.SetParent(parent, false);

        var stone = Mat("World_GardenStone", new Color(0.86f, 0.83f, 0.77f));
        var soil = Mat("World_GardenBed", new Color(0.62f, 0.45f, 0.33f));
        const float gardenZ = (GardenStart + GardenEnd) / 2f;
        Vector3 At(float x, float z) => new Vector3(x, 0f, GardenStart + z); // z = 정원 남쪽 끝 기준

        // 광장 북쪽 길 → 정원 입구, 정원 안 십자 흙길, 분수 둘레 돌 섞인 흙
        PathStrip(new Vector3(0f, 0f, 16f), new Vector3(0f, 0f, GardenEnd), 2.4f);
        PathStrip(new Vector3(-GardenHalf, 0f, gardenZ), new Vector3(14f, 0f, gardenZ), 2.4f); // 동쪽 x 14 길까지
        GroundCircle(1, new Vector3(0f, 0f, gardenZ), 3.4f);

        Sign(zone, "Sign_Garden", At(0f, 0.6f - ArchSignOut) + Vector3.up * ArchSignY, Vector3.back, 3.4f, 1.2f, "정원 공원", null, 240);
        Prop(zone, $"{ArmoryProps}/Entrance Arch/EntranceArch", At(0f, 0.6f), 0f);

        BuildFountain(zone, new Vector3(0f, 0f, gardenZ), stone);

        // 과일나무 (줄기만 부딪힌다)
        var gardenTrees = new[] { "PT_Fruit_Tree_01_apples", "PT_Fruit_Tree_01_pears", "PT_Fruit_Tree_01_plums" };
        var treeIndex = 0;
        foreach (var (x, z) in new[] { (-9f, 2.6f), (9f, 2.2f), (-9f, 18.6f), (-4.5f, 18.6f), (4.5f, 2.4f), (-4.5f, 2.6f) })
        {
            Nature(zone, gardenTrees[treeIndex % gardenTrees.Length], At(x, z), treeIndex * 77f, 0.5f, 0.25f);
            treeIndex++;
        }

        // 꽃밭 4곳 (분수 둘레)
        foreach (var (x, z) in new[] { (-4.2f, 6.8f), (4.2f, 8.2f), (-4.2f, 13.8f), (4.2f, 12.4f) })
        {
            var bed = At(x, z);
            Block(zone, "FlowerBed", bed + Vector3.up * 0.2f, new Vector3(2.6f, 0.4f, 1.4f), soil);
            for (var i = 0; i < 3; i++)
            {
                Prop(zone, $"{RpgRoot}/Nature/Vegetation/Flowers/rpgpp_lt_flower_0{i + 1}", bed + new Vector3(-0.8f + i * 0.8f, 0.4f, 0f), i * 120f, 0.9f, false);
            }
        }

        // 라운지 2곳 (동쪽)
        Lounge(zone, At(7.3f, 16.1f), Quaternion.Euler(0f, 180f, 0f));
        Lounge(zone, At(7.3f, 5.1f), Quaternion.identity);

        // 벤치 3개 (서쪽, 바깥 숲을 본다)
        foreach (var z in new[] { 5.6f, gardenZ - GardenStart, 15f })
        {
            Prop(zone, $"{RpgRoot}/Props/Benches/rpgpp_lt_bench_wood_03", At(-10f, z), Quaternion.LookRotation(Vector3.left).eulerAngles.y + BenchYawOffset);
        }

        // 화로 4개 (흙길 옆)
        foreach (var (x, z) in new[] { (-1.9f, 5.6f), (1.9f, 5.6f), (-1.9f, 15.6f), (1.9f, 15.6f) })
        {
            Prop(zone, $"{ArmoryProps}/Torch/Torch", At(x, z), 0f);
        }

        // 동쪽 x 14 길: 광장 북쪽 길 ~ 호수 북쪽 길 (z 64)
        PathStrip(new Vector3(14f, 0f, 16f), new Vector3(14f, 0f, 65.5f), 3f);
    }

    // 라운지 한 곳: 차양 + 탁자 + 의자 3개. rotation의 앞(+z) = 의자에 앉은 사람이 보는 쪽.
    private static void Lounge(Transform parent, Vector3 center, Quaternion rotation)
    {
        var yaw = rotation.eulerAngles.y;
        Prop(parent, $"{RpgRoot}/Exterior/Wood_path/rpgpp_lt_awning_standing_01a", center + rotation * new Vector3(0f, 0f, -0.3f), yaw);
        Prop(parent, $"{ArmoryProps}/Table/Table 1", center + rotation * new Vector3(0f, 0f, 0.2f), yaw);
        foreach (var (x, z, turn) in new[] { (-0.7f, -0.6f, 0f), (0.7f, -0.6f, 0f), (0f, 1.1f, 180f) })
        {
            Prop(parent, $"{ArmoryProps}/Chair/Chair", center + rotation * new Vector3(x, 0f, z), yaw + turn);
        }
    }

    // from(낮거나 높은 쪽 가운데 윗면) → to(반대쪽 윗면)로 이어지는 경사로 + 양옆 난간. z 방향으로만 쓴다.
    private static void Ramp(Transform parent, string name, Vector3 from, Vector3 to, float width, Material material, Material railMaterial)
    {
        var run = to.z - from.z;
        var rise = to.y - from.y;
        var length = Mathf.Sqrt(run * run + rise * rise);
        var rotation = Quaternion.Euler(-Mathf.Atan2(rise, run) * Mathf.Rad2Deg, 0f, 0f);
        var center = (from + to) / 2f + rotation * new Vector3(0f, -0.15f, 0f);
        Block(parent, name, center, new Vector3(width, 0.3f, length + 0.2f), material).transform.rotation = rotation;
        foreach (var side in new[] { -1f, 1f })
        {
            var railPosition = center + rotation * new Vector3(side * (width / 2f + 0.05f), 0.7f, 0f);
            Block(parent, $"{name}_Rail_{(side < 0f ? "W" : "E")}", railPosition, new Vector3(0.1f, 1.1f, length), railMaterial).transform.rotation = rotation;
        }
    }

    // 점프대 / 트램폴린. target이 있으면 그쪽을 보고 화살표(작아지는 띠 세 개)를 그리고, 없으면 제자리에서 튀는 트램폴린(테두리 링).
    private static void BuildJumpPad(Transform parent, string name, Vector3 position, Transform target, float diameter, Material padMaterial,
        float arcHeight, Material arrowMaterial)
    {
        var root = new GameObject(name).transform;
        root.SetParent(parent, false);
        root.position = position;
        if (target != null)
        {
            var toTarget = target.position - position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude > 0.01f)
            {
                root.rotation = Quaternion.LookRotation(toTarget.normalized);
            }
        }

        var visual = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        visual.name = "Pad";
        Object.DestroyImmediate(visual.GetComponent<Collider>());
        visual.transform.SetParent(root, false);
        visual.transform.localPosition = new Vector3(0f, target == null ? 0.06f : 0f, 0f);
        visual.transform.localScale = new Vector3(diameter, target == null ? 0.07f : 0.06f, diameter);
        var renderer = visual.GetComponent<Renderer>();
        renderer.sharedMaterial = padMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        if (target != null)
        {
            // 날아갈 방향 표시 (작아지는 띠 세 개)
            for (var i = 0; i < 3; i++)
            {
                var arrow = Decor(root, "Arrow", root.TransformPoint(new Vector3(0f, 0.01f, diameter / 2f + 0.4f + i * 0.5f)),
                    new Vector3(0.9f - i * 0.25f, 0.02f, 0.25f), arrowMaterial);
                arrow.transform.rotation = root.rotation;
            }
        }
        else
        {
            // 트램폴린 테두리 (탄성 면보다 조금 넓고 낮은 원판)
            Prim(root, "Ring", PrimitiveType.Cylinder, position + Vector3.up * 0.03f, new Vector3(diameter + 0.35f, 0.04f, diameter + 0.35f), arrowMaterial, false);
        }

        var jumpPad = root.gameObject.AddComponent<JumpPad>();
        var so = new SerializedObject(jumpPad);
        so.FindProperty("_size").vector2Value = new Vector2(diameter, diameter);
        so.FindProperty("_target").objectReferenceValue = target;
        so.FindProperty("_arcHeight").floatValue = arcHeight;
        so.FindProperty("_visual").objectReferenceValue = visual.transform;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // 원기둥·구 같은 기본 도형 (정적). 원기둥의 기본 캡슐 콜라이더는 납작하면 커다란 구가 되므로 메시 콜라이더로 바꾼다.
    private static GameObject Prim(Transform parent, string name, PrimitiveType type, Vector3 position, Vector3 scale, Material material, bool collider)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        go.transform.localScale = scale;
        var renderer = go.GetComponent<Renderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var defaultCollider = go.GetComponent<Collider>();
        if (!collider || type == PrimitiveType.Cylinder)
        {
            Object.DestroyImmediate(defaultCollider);
        }

        if (collider && type == PrimitiveType.Cylinder)
        {
            go.AddComponent<MeshCollider>();
        }

        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        return go;
    }

    private static void SetArray(SerializedProperty property, params Object[] values)
    {
        property.arraySize = values.Length;
        for (var i = 0; i < values.Length; i++)
        {
            property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }

    // ───────────────────────────── 물감총 아레나 (서쪽) ─────────────────────────────

    // 30×30, 벽 2.5 m(물감이 잘 보이는 밝은 색), 동쪽 가운데 입구 5 m. 가운데 언덕 + 키 큰 벽 + 낮은 상자 + 기둥으로 숨을 곳을 만든다.
    private static void BuildPaintArena(Transform parent)
    {
        var arena = new GameObject("PaintArena").transform;
        arena.SetParent(parent, false);
        const float cx = -40f, half = 15f, wallHeight = 2.5f, gateHalf = 2.5f;
        arena.position = new Vector3(cx, 0f, 0f);

        // 판타지 마을 톤: 둘레 벽은 나무색, 언덕은 흙색 (칠한 물감이 잘 보이게 너무 어둡지 않게)
        var wall = Mat("World_ArenaWallWood", new Color(0.66f, 0.5f, 0.35f));
        var cover = Mat("World_ArenaHill", new Color(0.74f, 0.63f, 0.46f));
        var crate = Mat("World_ArenaRampWood", new Color(0.7f, 0.53f, 0.36f));
        var rail = Mat("World_Rail", new Color(0.35f, 0.38f, 0.45f));

        // 바닥도 칠할 수 있어야 하므로 충돌이 있는 블록 (윗면 y = 0.02). 비스듬히 볼 때 하늘이 비쳐 파랗게 보이지 않게 무광.
        var floorMaterial = Mat("World_ArenaFloor", new Color(0.88f, 0.84f, 0.74f));
        floorMaterial.SetFloat("_Smoothness", 0.05f);
        EditorUtility.SetDirty(floorMaterial);
        Block(arena, "Floor", new Vector3(cx, 0f, 0f), new Vector3(half * 2f, 0.04f, half * 2f), floorMaterial);
        Block(arena, "Wall_W", new Vector3(cx - half, wallHeight / 2f, 0f), new Vector3(0.3f, wallHeight, half * 2f), wall);
        Block(arena, "Wall_N", new Vector3(cx, wallHeight / 2f, half), new Vector3(half * 2f, wallHeight, 0.3f), wall);
        Block(arena, "Wall_S", new Vector3(cx, wallHeight / 2f, -half), new Vector3(half * 2f, wallHeight, 0.3f), wall);
        Block(arena, "Wall_E_N", new Vector3(cx + half, wallHeight / 2f, (half + gateHalf) / 2f), new Vector3(0.3f, wallHeight, half - gateHalf), wall);
        Block(arena, "Wall_E_S", new Vector3(cx + half, wallHeight / 2f, -(half + gateHalf) / 2f), new Vector3(0.3f, wallHeight, half - gateHalf), wall);

        // 가운데 언덕 (높이 1 m) + 남북 경사로
        Block(arena, "Hill", new Vector3(cx, 0.5f, 0f), new Vector3(5f, 1f, 5f), cover);
        Ramp(arena, "Hill_Ramp_S", new Vector3(cx, 0f, -6.5f), new Vector3(cx, 1f, -2.5f), 2.5f, crate, rail);
        Ramp(arena, "Hill_Ramp_N", new Vector3(cx, 1f, 2.5f), new Vector3(cx, 0f, 6.5f), 2.5f, crate, rail);

        // 안쪽 장애물: 에셋 모델 + 그 모델 메시를 합친 칠하기 면(공 판정·물감이 모델 모양 그대로, 바탕은 그리지 않음 → 아래에서 만든다)
        var obstacles = new System.Collections.Generic.List<(string name, GameObject[] visuals)>();

        // 언덕 경사로 난간 → 기울기를 따라 나무 울타리 (블록은 지우고 울타리 모델이 칠하기 면·충돌이 된다)
        foreach (var rampRail in arena.GetComponentsInChildren<Transform>().Where(t => t.name.Contains("_Rail_")).ToArray())
        {
            var (start, end) = RailBottomLine(rampRail);
            obstacles.Add((rampRail.name, FenceAlong(arena, start, end).ToArray()));
            Object.DestroyImmediate(rampRail.gameObject);
        }

        // 키 큰 벽 (1.6 m: 앉은 눈높이보다 높아 숨을 수 있다) → 나무 방책
        foreach (var (name, x, z, alongX) in new[] { ("Cover_Wall_1", -8f, -6f, true), ("Cover_Wall_2", 8f, 6f, true), ("Cover_Wall_3", -8f, 6f, false), ("Cover_Wall_4", 8f, -6f, false) })
        {
            var half3 = alongX ? new Vector3(1.5f, 0f, 0f) : new Vector3(0f, 0f, 1.5f);
            obstacles.Add((name, FenceAlong(arena, new Vector3(cx + x, 0f, z) - half3, new Vector3(cx + x, 0f, z) + half3, PalisadePiece, 1.6f).ToArray()));
        }

        // 낮은 상자 (1 m: 몸을 숨기고 위로 쏠 수 있다) → Daniel 나무 상자
        foreach (var (x, z) in new[] { (-4f, -10f), (4f, 10f), (-11f, 0f), (11f, 4f), (11f, -4f) })
        {
            obstacles.Add(("Crate", new[] { Prop(arena, $"{ArmoryProps}/Box/Box.001 1", new Vector3(cx + x, 0f, z), x * 7f, 1.4f, false) }));
        }

        // 기둥 → 나무 상자 세 개 쌓기
        foreach (var (x, z) in new[] { (-10f, -11f), (-10f, 11f), (10f, -11f), (10f, 11f) })
        {
            var boxes = new GameObject[3];
            var y = 0f;
            for (var i = 0; i < 3; i++)
            {
                boxes[i] = Prop(arena, $"{ArmoryProps}/Box/Box.001 1", new Vector3(cx + x, y, z), x * 3f + (i - 1) * 4f, 1f, false); // 살짝씩만 어긋나게
                y = TopOf(boxes[i]);
            }

            obstacles.Add(("Pillar", boxes));
        }

        // 칠할 수 있는 면: 아레나 안 모든 블록 (둘레 벽은 바깥쪽 면 제외)
        var arenaCenter = new Vector3(cx, 0f, 0f);
        var surfaceIndex = 0;
        foreach (var child in arena.GetComponentsInChildren<Transform>()
                     .Where(t => t != arena && t.TryGetComponent<BoxCollider>(out _) && !t.name.Contains("_Rail")).ToArray()) // 경사로 난간은 나무 울타리로 바뀐다
        {
            var perimeter = child.name.StartsWith("Wall_");
            PaintSurfaceBuilder.MakePaintable(child.gameObject, surfaceIndex++, perimeter
                ? (center, normal) => Mathf.Abs(normal.y) < 0.5f && Vector3.Dot(normal, center - arenaCenter) > 0f
                : null);
        }

        // 장애물 칠하기 면 (모델이 멀리서 LOD로 사라지면 물감만 떠 보이므로 아레나 안 모델은 끄지 않는다)
        var paintOnly = GetOrCreateShaderMaterial("Paint_Invisible", "Hidden/JobExperience/Invisible");
        foreach (var (name, visuals) in obstacles)
        {
            var holder = new GameObject(name).transform;
            holder.SetParent(arena, false);
            holder.SetPositionAndRotation(visuals[0].transform.position, visuals[0].transform.rotation);
            foreach (var visual in visuals)
            {
                Object.DestroyImmediate(visual.GetComponent<LODGroup>());
            }

            PaintSurfaceBuilder.MakePaintableModel(holder.gameObject, visuals.SelectMany(v => v.GetComponentsInChildren<MeshFilter>()).ToList(), surfaceIndex++, paintOnly);
        }

        // 둘레 벽 바깥쪽: 나무 방책 (칠하기 메시는 안쪽 면만 있어 밖에서 보면 비었다). 동쪽은 로비(z ±5) 밖만.
        const float outside = half + 0.35f;
        FenceAlong(arena, new Vector3(cx - half, 0f, outside), new Vector3(cx + half, 0f, outside), PalisadePiece, wallHeight);
        FenceAlong(arena, new Vector3(cx - half, 0f, -outside), new Vector3(cx + half, 0f, -outside), PalisadePiece, wallHeight);
        FenceAlong(arena, new Vector3(cx - outside, 0f, -half), new Vector3(cx - outside, 0f, half), PalisadePiece, wallHeight);
        FenceAlong(arena, new Vector3(cx + outside, 0f, 5.2f), new Vector3(cx + outside, 0f, half), PalisadePiece, wallHeight);
        FenceAlong(arena, new Vector3(cx + outside, 0f, -half), new Vector3(cx + outside, 0f, -5.2f), PalisadePiece, wallHeight);

        // 영역 칠하기 점수 (서버 권한, 씬에 놓인 NetworkObject)
        var turf = new GameObject("PaintTurf");
        turf.transform.SetParent(arena, false);
        turf.AddComponent<Unity.Netcode.NetworkObject>();
        turf.AddComponent<TurfManager>();
        turf.AddComponent<ArenaMatch>(); // 라운드 시간은 ArenaMatch에서 관리

        // 영역 + 물감 효과
        var paintArena = arena.gameObject.AddComponent<PaintArena>();
        // 물감 위를 걸으면 발 주변 물결, 물감을 밟고 나오면 그 색 발자국
        var footsteps = new SerializedObject(arena.gameObject.AddComponent<PaintFootsteps>());
        footsteps.FindProperty("_footprintMaterial").objectReferenceValue = GetOrCreateShaderMaterial("Paint_Footprint", "JobExperience/PaintFootprint");
        footsteps.ApplyModifiedPropertiesWithoutUndo();
        var so = new SerializedObject(paintArena);
        so.FindProperty("_size").vector3Value = new Vector3(half * 2f, 10f, half * 2f);
        so.FindProperty("_splatMaterial").objectReferenceValue = GetOrCreateShaderMaterial("Paint_SplatLiquid", "JobExperience/PaintSplatLiquid");
        so.FindProperty("_screenSplatMaterial").objectReferenceValue = GetOrCreateShaderMaterial("Paint_ScreenSplat", "JobExperience/ScreenPaintSplat");
        so.FindProperty("_ballMaterial").objectReferenceValue = GetOrCreateUnlitMaterial("Paint_Ball");
        so.FindProperty("_trajectoryDotMaterial").objectReferenceValue = GetOrCreateShaderMaterial("Paint_TrajectoryDot", "JobExperience/TrajectoryDot");
        so.FindProperty("_streamMaterial").objectReferenceValue = GetOrCreateShaderMaterial("Paint_Stream", "JobExperience/PaintStream");
        so.FindProperty("_specialFxMaterial").objectReferenceValue = GetOrCreateShaderMaterial("Paint_SpecialFx", "JobExperience/SpecialFx");
        so.FindProperty("_avatarOverlayMaterial").objectReferenceValue = GetOrCreateShaderMaterial("Paint_AvatarOverlay", "JobExperience/PaintLayerOverlay");
        so.FindProperty("_avatarStampMaterial").objectReferenceValue = GetOrCreateShaderMaterial("Paint_AvatarStamp", "Hidden/JobExperience/PaintStamp");
        // 부활 지점 8곳: 네 모서리 + 남북 가운데 + 동쪽 양옆 (문 앞은 피한다)
        var respawns = so.FindProperty("_respawnPoints");
        var respawnOffsets = new[] { (-12.5f, -12.5f), (-12.5f, 12.5f), (12.5f, -12.5f), (12.5f, 12.5f), (0f, -12.5f), (0f, 12.5f), (12.5f, 7f), (12.5f, -7f) };
        respawns.arraySize = respawnOffsets.Length;
        for (var i = 0; i < respawnOffsets.Length; i++)
        {
            respawns.GetArrayElementAtIndex(i).vector3Value = new Vector3(cx + respawnOffsets[i].Item1, 0.05f, respawnOffsets[i].Item2);
        }

        so.ApplyModifiedPropertiesWithoutUndo();

        // 잉크 충전팩 (서버가 바닥 랜덤 위치에 최대 6개)
        var packs = new GameObject("InkPacks");
        packs.transform.SetParent(arena, false);
        packs.AddComponent<Unity.Netcode.NetworkObject>();
        var packSo = new SerializedObject(packs.AddComponent<InkPackSpawner>());
        packSo.FindProperty("_packMaterial").objectReferenceValue = Mat("Paint_InkPack", new Color(0.3f, 0.75f, 1f));
        packSo.FindProperty("_capMaterial").objectReferenceValue = Mat("Paint_InkPackCap", new Color(1f, 0.85f, 0.2f));
        packSo.ApplyModifiedPropertiesWithoutUndo();

        // 점수판 (북쪽 벽 위, 안쪽을 본다)
        var board = Sign(arena, "Scoreboard", new Vector3(cx, 4.9f, half - 0.3f), Vector3.back, 8f, 4.6f, "칠한 넓이 (색별 %)", "-", 280);
        board.alignment = TextAnchor.UpperLeft;
        board.fontSize = 300; // 캔버스 1단위 = 1 mm → 글자 약 30 cm (아레나 반대편에서도 읽히게)
        board.supportRichText = true;
        board.resizeTextForBestFit = true;
        board.resizeTextMinSize = 120;
        board.resizeTextMaxSize = 300;
        board.gameObject.AddComponent<PaintScoreboard>();
        var boardSo = new SerializedObject(board.GetComponent<PaintScoreboard>());
        boardSo.FindProperty("_text").objectReferenceValue = board;
        boardSo.ApplyModifiedPropertiesWithoutUndo();

        // 관전석은 칠하기 면을 만든 뒤 추가한다 (바닥 윗면 10.5 m, 아레나 영역 밖).
        var spectator = new GameObject("Spectator").transform;
        spectator.SetParent(arena, false);
        var glass = GlassMat("World_SpectatorGlass", new Color(0.7f, 0.9f, 1f, 0.2f));
        var deck = Mat("World_Deck", new Color(0.5f, 0.32f, 0.18f));
        const float floorY = 10.5f;
        Block(spectator, "GlassFloor", new Vector3(cx, floorY - 0.05f, 0f), new Vector3(8f, 0.1f, 4f), glass);
        Block(spectator, "Deck_N", new Vector3(cx, floorY - 0.05f, 3f), new Vector3(12f, 0.1f, 2f), deck);
        Block(spectator, "Deck_S", new Vector3(cx, floorY - 0.05f, -3f), new Vector3(12f, 0.1f, 2f), deck);
        Block(spectator, "Deck_W", new Vector3(cx - 5f, floorY - 0.05f, 0f), new Vector3(2f, 0.1f, 4f), deck);
        Block(spectator, "Deck_E", new Vector3(cx + 5f, floorY - 0.05f, 0f), new Vector3(2f, 0.1f, 4f), deck);
        Block(spectator, "GlassWall_N", new Vector3(cx, floorY + 1.2f, 4f), new Vector3(12f, 2.4f, 0.1f), glass);
        Block(spectator, "GlassWall_S", new Vector3(cx, floorY + 1.2f, -4f), new Vector3(12f, 2.4f, 0.1f), glass);
        Block(spectator, "GlassWall_W", new Vector3(cx - 6f, floorY + 1.2f, 0f), new Vector3(0.1f, 2.4f, 8f), glass);
        Block(spectator, "GlassWall_E", new Vector3(cx + 6f, floorY + 1.2f, 0f), new Vector3(0.1f, 2.4f, 8f), glass);

        var spectatorPoints = so.FindProperty("_spectatorPoints");
        spectatorPoints.arraySize = 4;
        var spectatorOffsets = new[] { (-5f, -1f), (5f, -1f), (-2f, -3f), (2f, -3f) };
        for (var i = 0; i < spectatorOffsets.Length; i++)
        {
            spectatorPoints.GetArrayElementAtIndex(i).vector3Value = new Vector3(cx + spectatorOffsets[i].Item1, floorY + 0.05f, spectatorOffsets[i].Item2);
        }

        so.FindProperty("_exitPoint").vector3Value = WorldLayout.ArenaHallPoint - WorldLayout.ArenaShift; // 방 입구 홀 (방을 옮길 때 ShiftArenaRoom이 이동량을 더한다)
        so.FindProperty("_exitYaw").floatValue = 90f;
        so.ApplyModifiedPropertiesWithoutUndo();

        var spectatorPalette = ChoicePanel(spectator, "PaintColorPanel", new Vector3(cx - 4.3f, floorY + 1.3f, 3.7f), 2.4f, 1.6f, "물감 색 고르기",
            new Vector2(255f, 470f), 8, 52, TextAnchor.MiddleCenter, out var spectatorPaletteGrid, out var spectatorPaletteButton, out var spectatorPaletteStatus);
        var spectatorPaletteSo = new SerializedObject(spectatorPalette.AddComponent<PaintLobbyPanel>());
        spectatorPaletteSo.FindProperty("_grid").objectReferenceValue = spectatorPaletteGrid;
        spectatorPaletteSo.FindProperty("_buttonTemplate").objectReferenceValue = spectatorPaletteButton;
        spectatorPaletteSo.FindProperty("_statusText").objectReferenceValue = spectatorPaletteStatus;
        spectatorPaletteSo.ApplyModifiedPropertiesWithoutUndo();

        var spectatorWeapons = ChoicePanel(spectator, "PaintWeaponPanel", new Vector3(cx - 0.6f, floorY + 1.3f, 3.7f), 2.8f, 1.8f, "무기 고르기",
            new Vector2(860f, 540f), 3, 60, TextAnchor.LowerCenter, out var spectatorWeaponGrid, out var spectatorWeaponButton, out var spectatorWeaponStatus);
        var spectatorWeaponSo = new SerializedObject(spectatorWeapons.AddComponent<PaintWeaponPanel>());
        spectatorWeaponSo.FindProperty("_grid").objectReferenceValue = spectatorWeaponGrid;
        spectatorWeaponSo.FindProperty("_buttonTemplate").objectReferenceValue = spectatorWeaponButton;
        spectatorWeaponSo.FindProperty("_statusText").objectReferenceValue = spectatorWeaponStatus;
        spectatorWeaponSo.ApplyModifiedPropertiesWithoutUndo();

        var panel = ChoicePanel(spectator, "PaintSpectatorPanel", new Vector3(cx + 3.5f, floorY + 1.3f, 3.7f), 3.6f, 1.8f, "관전석 · 부활 준비",
            Vector2.one, 1, 60, TextAnchor.MiddleCenter, out var unusedGrid, out _, out var spectatorStatus);
        Object.DestroyImmediate(unusedGrid.gameObject);
        var panelRect = (RectTransform)panel.transform;
        var areaLabels = new[] { "자동", "북쪽", "남쪽" };
        var areaButtons = new Button[3];
        for (var i = 0; i < areaButtons.Length; i++)
        {
            var left = 0.04f + i * 0.32f;
            areaButtons[i] = SettingsButton(panelRect, $"Area_{i}", areaLabels[i], 72, new Vector2(left, 0.4f), new Vector2(left + 0.28f, 0.62f));
        }

        var respawnButton = SettingsButton(panelRect, "Respawn", "부활하기", 88, new Vector2(0.04f, 0.06f), new Vector2(0.48f, 0.34f));
        var leaveButton = SettingsButton(panelRect, "Leave", "아레나 나가기", 80, new Vector2(0.52f, 0.06f), new Vector2(0.96f, 0.34f));
        var spectatorSo = new SerializedObject(panel.AddComponent<PaintSpectatorPanel>());
        spectatorSo.FindProperty("_statusText").objectReferenceValue = spectatorStatus;
        var areaProperty = spectatorSo.FindProperty("_areaButtons");
        areaProperty.arraySize = areaButtons.Length;
        for (var i = 0; i < areaButtons.Length; i++)
        {
            areaProperty.GetArrayElementAtIndex(i).objectReferenceValue = areaButtons[i];
        }

        spectatorSo.FindProperty("_respawnButton").objectReferenceValue = respawnButton;
        spectatorSo.FindProperty("_leaveButton").objectReferenceValue = leaveButton;
        spectatorSo.ApplyModifiedPropertiesWithoutUndo();

        var spectatorBoard = Sign(spectator, "Scoreboard", new Vector3(cx, floorY + 1.5f, -3.7f), Vector3.forward, 4f, 2.6f, "칠한 넓이 · 다운 기록", "-", 160);
        spectatorBoard.alignment = TextAnchor.UpperLeft;
        spectatorBoard.fontSize = 160;
        spectatorBoard.supportRichText = true;
        spectatorBoard.resizeTextForBestFit = true;
        spectatorBoard.resizeTextMinSize = 60;
        spectatorBoard.resizeTextMaxSize = 160;
        var spectatorBoardSo = new SerializedObject(spectatorBoard.gameObject.AddComponent<PaintScoreboard>());
        spectatorBoardSo.FindProperty("_text").objectReferenceValue = spectatorBoard;
        spectatorBoardSo.ApplyModifiedPropertiesWithoutUndo();

        // 입구 안내 (바깥, 동쪽에서 다가오는 사람이 본다)
        Sign(arena, "Sign_Arena", new Vector3(cx + half + 0.4f, 3.4f, 0f), Vector3.right, 3.6f, 1.3f, "물감총 아레나",
            "안에 들어가면 오른손에 물감총이 생겨요\n오른쪽 트리거로 쏘기! 바닥을 내 색으로 칠하자");
    }

    // ───────────────────────────── 물감총 경기장 방 (지시서 014) ─────────────────────────────
    // 아레나·로비를 원래 자리(아레나 중심 x −40) 좌표로 ArenaRoom 루트 아래 짓고, 다 지은 뒤 루트를 WorldLayout.ArenaShift만큼 옮긴다.
    // 칠하기 칸(PaintableSurface)·Contains는 로컬 기준이라 그대로 맞고, PaintArena에 넣은 월드 좌표만 이동량을 더한다.

    // 방 둘레 (원래 좌표): 아레나(x −55~−25, z ±15) + 로비(x −24.5~−16) + 포털 마당
    private const float RoomMinX = -62f, RoomMaxX = -12f, RoomHalfZ = 24f, RoomWallHeight = 6f;
    private static readonly Vector3 RoomCenter = new Vector3((RoomMinX + RoomMaxX) / 2f, 0f, 0f);

    private static Transform BuildArenaRoom()
    {
        var room = new GameObject("ArenaRoom").transform; // 광장 Environment 밖 (WorldZones가 구역별로 끈다)
        BuildPaintArena(room);
        BuildPaintLobby(room);
        BuildArenaRoomShell(room);
        ShiftArenaRoom(room);
        return room;
    }

    private static void BuildArenaRoomShell(Transform room)
    {
        var shell = new GameObject("RoomShell").transform;
        shell.SetParent(room, false);
        var sizeX = RoomMaxX - RoomMinX;

        // 걸을 수 있는 바닥 (윗면 y 0, 아레나 바닥 윗면 0.02·로비 바닥 0.015보다 낮다) + 벽 너머로 보이는 넓은 잔디 (충돌 없음)
        Block(shell, "Ground", RoomCenter + new Vector3(0f, -0.05f, 0f), new Vector3(sizeX, 0.1f, RoomHalfZ * 2f),
            GroundMat("World_ArenaRoomGround", "Dirt/dirt_lighted/dirt_lighted_up", 3f, Color.white));
        Decor(shell, "OuterGrass", RoomCenter + new Vector3(0f, -0.04f, 0f), new Vector3(500f, 0.02f, 500f),
            GroundMat("World_GroundGrass", "Grass/Grass_lighted/Grass_lighted_up", 4f, Color.white));

        // 높은 바깥 벽 (경기장 느낌, 앉은 눈높이에서는 바깥이 안 보인다)
        var wall = Mat("World_ArenaRoomWall", new Color(0.62f, 0.58f, 0.52f));
        Block(shell, "Wall_N", RoomCenter + new Vector3(0f, RoomWallHeight / 2f, RoomHalfZ), new Vector3(sizeX + 0.6f, RoomWallHeight, 0.6f), wall);
        Block(shell, "Wall_S", RoomCenter + new Vector3(0f, RoomWallHeight / 2f, -RoomHalfZ), new Vector3(sizeX + 0.6f, RoomWallHeight, 0.6f), wall);
        Block(shell, "Wall_W", new Vector3(RoomMinX, RoomWallHeight / 2f, 0f), new Vector3(0.6f, RoomWallHeight, RoomHalfZ * 2f), wall);
        Block(shell, "Wall_E", new Vector3(RoomMaxX, RoomWallHeight / 2f, 0f), new Vector3(0.6f, RoomWallHeight, RoomHalfZ * 2f), wall);

        // 벽 안쪽 깃발 (북·남 벽에 4개씩)
        foreach (var x in new[] { -54f, -44f, -34f, -24f })
        {
            Prop(shell, $"{RpgRoot}/Props/Banners/rpgpp_lt_banner_01a", new Vector3(x, 0f, RoomHalfZ - 0.6f), 180f, 1.2f, false);
            Prop(shell, $"{RpgRoot}/Props/Banners/rpgpp_lt_banner_01a", new Vector3(x, 0f, -RoomHalfZ + 0.6f), 0f, 1.2f, false);
        }

        // 아레나 둘레 벽 바깥 상자 더미 (예전에는 광장 BuildCrates에 있던 자리)
        var random = new System.Random(1020);
        foreach (var (x, z, yaw) in new[]
                 {
                     (-56.4f, -9f, 90f), (-56.4f, 1f, 90f), (-56.4f, 10f, 90f),
                     (-49f, 16.4f, 0f), (-40f, 16.4f, 0f), (-31f, 16.4f, 0f),
                     (-49f, -16.4f, 180f), (-40f, -16.4f, 180f), (-31f, -16.4f, 180f),
                 })
        {
            CrateStack(shell, new Vector3(x, 0f, z), yaw, random);
        }

        // 관전석(10.5 m)에서는 벽 너머가 보이므로 먼 산·구름을 둘러 둔다 (충돌 없음)
        for (var i = 0; i < 6; i++)
        {
            var dir = Quaternion.Euler(0f, i * 60f + Range(random, -10f, 10f), 0f) * Vector3.forward;
            Prop(shell, $"{RpgRoot}/Nature/Terrain/rpgpp_lt_mountain_01", RoomCenter + dir * Range(random, 180f, 220f), Range(random, 0f, 360f), Range(random, 0.7f, 1f), false);
        }

        for (var i = 0; i < 4; i++)
        {
            var dir = Quaternion.Euler(0f, i * 90f + Range(random, -20f, 20f), 0f) * Vector3.forward;
            Prop(shell, $"{RpgRoot}/Nature/Sky/rpgpp_lt_cloud_0{1 + i % 2}", RoomCenter + dir * Range(random, 80f, 130f) + Vector3.up * Range(random, 50f, 70f),
                Range(random, 0f, 360f), Range(random, 0.8f, 1.2f), false);
        }

        // 광장으로 나가는 포털 (로비 동쪽 끝)
        Portal(shell, "Portal_ToPlaza", new Vector3(-15f, 0f, 0f), 270f, 1f, WorldLayout.HubGatePoint, WorldLayout.HubGateYaw, "광장으로 나가기");
    }

    // 방 루트를 옮기고 PaintArena에 넣은 월드 좌표(부활·관전석·나가기)도 같이 옮긴다.
    // 포털 목적지(WorldLayout)는 이미 옮긴 뒤 좌표라 건드리지 않는다.
    private static void ShiftArenaRoom(Transform room)
    {
        room.position = WorldLayout.ArenaShift;
        var arena = room.GetComponentInChildren<PaintArena>();
        var so = new SerializedObject(arena);
        foreach (var name in new[] { "_respawnPoints", "_spectatorPoints" })
        {
            var points = so.FindProperty(name);
            for (var i = 0; i < points.arraySize; i++)
            {
                points.GetArrayElementAtIndex(i).vector3Value += WorldLayout.ArenaShift;
            }
        }

        so.FindProperty("_exitPoint").vector3Value += WorldLayout.ArenaShift;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ───────────────────────────── 장애물 레이스 방 (지시서 024) ─────────────────────────────
    // 원점 근처 좌표로 RaceRoom 루트 아래 짓고 루트를 WorldLayout.RaceShift만큼 옮긴다. 코스는 +x 방향, 폭 10 m (z ±5), 땅에 붙은 낮은 코스.
    // 출발 홀(x −15~0) → 도는 막대 2개 → 망치 3개 → 문 5개 → 꺼지는 발판 12개(아래 슬라임 웅덩이) → 골인(x 74) → 골인 마당(포털 2개).
    private const string PlazaWestSign = "아레나 · 레이스 · 미로"; // 광장 서쪽 출구 (지시서 024·025)
    private const float RaceMinX = -16f, RaceMaxX = 92f, RaceHalfZ = 5f, RaceYardX = 76f, RaceYardHalfZ = 10f;
    private const float RacePitMinX = 58f, RacePitMaxX = 70f, RaceGoalX = 74f;
    private static readonly Vector3 RaceCenter = new Vector3((RaceMinX + RaceMaxX) / 2f, 0f, 0f);
    // 버티기 발판 판 (지시서 052b): 코스 북쪽. 발판 6×6 × 2 m(반 폭 6) → 슬라임 구덩이 2.5 m(점프로 못 건넘) → 구경 둘레 길 2 m → 난간
    private const int SurviveColumns = 6;
    private const float SurviveTile = 2f, SurvivePitEdge = 8.5f, SurviveLedgeEdge = 10.5f;
    private static readonly Vector3 SurviveCenter = new Vector3(20f, 0f, 17f);
    // 진흙 우회길 (지시서 052c): 꺼지는 발판(x 58~70) 북쪽 난간 밖 z 5~8.2. 들어가는 곳 x 56.6~57.9(체크포인트 3 뒤), 나오는 곳 x 70.3~71.6(구덩이 끝 뒤)
    private const float RaceMudInX = 56.6f, RaceMudOutX = 71.6f, RaceMudGap = 1.3f, RaceMudOuterZ = 8.2f;
    // 술통 줄 (골인 아치 앞, 체크포인트 4(x 71~73) 옆) · 닭 길 (문 x 52와 체크포인트 3 사이)
    private const float RaceBarrelX = 73.15f, RaceBarrelRadius = 0.3f;
    // 레이스 구역 범위: 방 둘레 + 버티기 판 + 여유 (떨어지는 중에도 레이스 구역으로 본다)
    private static Bounds RaceZoneBounds => new Bounds(RaceCenter + WorldLayout.RaceShift + new Vector3(0f, 10f, 8f),
        new Vector3(RaceMaxX - RaceMinX + 30f, 60f, RaceYardHalfZ * 2f + 46f));

    private static Transform BuildRaceRoom()
    {
        var room = new GameObject("RaceRoom").transform; // 광장 Environment 밖 (WorldZones가 구역별로 끈다)
        var floor = Mat("Race_Floor", new Color(0.55f, 0.6f, 0.95f));
        var obstacle = Mat("Race_Obstacle", new Color(1f, 0.45f, 0.6f));
        var post = Mat("Race_Post", new Color(0.95f, 0.95f, 1f));
        var rail = Mat("World_Rail", new Color(0.35f, 0.38f, 0.45f));
        var pad = Mat("Race_CheckpointPad", new Color(1f, 0.85f, 0.3f));

        // 바닥: 웅덩이 자리만 비우고 깐다 (윗면 y 0) + 벽 너머 넓은 잔디 (충돌 없음)
        Block(room, "Floor_Start", new Vector3((RaceMinX + RacePitMinX) / 2f, -0.05f, 0f), new Vector3(RacePitMinX - RaceMinX, 0.1f, RaceHalfZ * 2f), floor);
        Block(room, "Floor_Goal", new Vector3((RacePitMaxX + RaceMaxX) / 2f, -0.05f, 0f), new Vector3(RaceMaxX - RacePitMaxX, 0.1f, RaceYardHalfZ * 2f), floor);
        Decor(room, "OuterGrass", RaceCenter + new Vector3(0f, -0.06f, 0f), new Vector3(500f, 0.02f, 500f),
            GroundMat("World_GroundGrass", "Grass/Grass_lighted/Grass_lighted_up", 4f, Color.white));

        // 낮은 난간 (나무 울타리로 바뀜): 코스 양옆, 출발 홀 서쪽 끝, 골인 마당 둘레
        foreach (var z in new[] { -RaceHalfZ, RaceHalfZ })
        {
            if (z < 0f) Block(room, "Rail_S", new Vector3((RaceMinX + RaceYardX) / 2f, 0.5f, z), new Vector3(RaceYardX - RaceMinX, 1f, 0.2f), rail);
            else
            {
                // 북쪽 난간은 진흙 길 들어가는 곳·나오는 곳만 비운다 (지시서 052c)
                var cuts = new[] { RaceMinX, RaceMudInX, RaceMudInX + RaceMudGap, RaceMudOutX - RaceMudGap, RaceMudOutX, RaceYardX };
                for (var i = 0; i < cuts.Length; i += 2)
                    Block(room, $"Rail_N{i / 2}", new Vector3((cuts[i] + cuts[i + 1]) / 2f, 0.5f, z), new Vector3(cuts[i + 1] - cuts[i], 1f, 0.2f), rail);
            }
            Block(room, $"Rail_Yard_{(z > 0 ? "N" : "S")}", new Vector3((RaceYardX + RaceMaxX) / 2f, 0.5f, z * 2f), new Vector3(RaceMaxX - RaceYardX, 1f, 0.2f), rail);
            Block(room, $"Rail_YardIn_{(z > 0 ? "N" : "S")}", new Vector3(RaceYardX, 0.5f, z * 1.5f), new Vector3(0.2f, 1f, RaceHalfZ), rail);
        }

        Block(room, "Rail_W", new Vector3(RaceMinX, 0.5f, 0f), new Vector3(0.2f, 1f, RaceHalfZ * 2f), rail);
        Block(room, "Rail_E", new Vector3(RaceMaxX, 0.5f, 0f), new Vector3(0.2f, 1f, RaceYardHalfZ * 2f), rail);

        // 출발 홀: 광장 포털 + 안내 + 기록판 + 출발 아치
        Portal(room, "Portal_ToPlaza", new Vector3(-13f, 0f, 0f), 90f, -1f, WorldLayout.RaceGatePoint, WorldLayout.RaceGateYaw, "광장으로 나가기");
        Sign(room, "Sign_RaceRules", new Vector3(-5f, 2.2f, -RaceHalfZ + 0.3f), Vector3.forward, 3.4f, 2f, "장애물 레이스",
            "레이스 → 버티기 → 결승, 1등은 왕관!\n막대·닭은 점프! 망치·술통은 지나간 뒤에\n발판이 흔들리면 옆 칸으로\n옆 진흙 길은 안 떨어지지만 느려요", 170, 105);
        var boards = new[]
        {
            Sign(room, "Board_Hall", new Vector3(-5f, 2.4f, RaceHalfZ - 0.3f), Vector3.back, 3.2f, 2.8f, "레이스 기록", "-", 170, 115),
            Sign(room, "Board_Goal", new Vector3(RaceGoalX + 6f, 2.4f, RaceYardHalfZ - 0.3f), Vector3.back, 3.2f, 2.8f, "레이스 기록", "-", 170, 115),
        };
        foreach (var board in boards)
        {
            board.alignment = TextAnchor.UpperLeft;
            board.supportRichText = true;
            board.resizeTextForBestFit = true; // 10줄이 차면 줄인다
            board.resizeTextMinSize = 50;
            board.resizeTextMaxSize = 115;
        }

        Prop(room, $"{ArmoryRoot}/Decorative Props/Entrance Arch/EntranceArch", new Vector3(0f, 0f, 0f), 90f);
        Sign(room, "Sign_Start", new Vector3(-ArchSignOut, ArchSignY, 0f), Vector3.left, 3.6f, 0.8f, "출발", null, 240);
        Decor(room, "StartLine", new Vector3(0.5f, 0.01f, 0f), new Vector3(0.3f, 0.02f, RaceHalfZ * 2f), post);

        // 회전 반경 밖·망치 사이에 통로를 교대로 둬 양쪽 끝과 중앙 어디서도 직진만으로 통과할 수 없다.
        var tile = Mat("Race_Tile", new Color(0.35f, 0.9f, 1f));
        foreach (var x in new[] { 4.5f, 26.5f, 42f }) RaceChicane(room, x, true, obstacle, tile, post);
        foreach (var x in new[] { 15.5f, 36f }) RaceChicane(room, x, false, obstacle, tile, post);

        // 1. 도는 막대 2개 (반지름 4.5 m, 6초에 한 바퀴, 뛰어넘는 높이: 윗면 0.48 m, 점프 0.7 m)
        for (var i = 0; i < 2; i++)
        {
            var x = 10f + i * 11f;
            Block(room, $"Spinner{i}_Post", new Vector3(x, 0.4f, 0f), new Vector3(0.5f, 0.8f, 0.5f), post);
            var spinner = new GameObject($"Spinner{i}").transform;
            spinner.SetParent(room, false);
            spinner.localPosition = new Vector3(x, 0f, 0f);
            Block(spinner, "Bar", new Vector3(x, 0.35f, 0f), new Vector3(9f, 0.25f, 0.25f), obstacle);
            spinner.gameObject.AddComponent<RaceObstacle>().Configure(RaceObstacle.Motion.Spin, i == 0 ? Vector3.up : Vector3.down, 6f, i * 1.5f, 0f, 0f, 0f, true);
        }

        // 2. 흔들리는 망치 3개 (좌우 ±60°, 3초 주기, 위상을 1초씩 어긋나게)
        var hammer = Mat("Race_Hammer", new Color(1f, 0.6f, 0.2f));
        for (var i = 0; i < 3; i++)
        {
            var x = 33f + i * 6f;
            Block(room, $"Hammer{i}_PostN", new Vector3(x, 2.3f, RaceHalfZ + 0.4f), new Vector3(0.4f, 4.6f, 0.4f), post);
            Block(room, $"Hammer{i}_PostS", new Vector3(x, 2.3f, -RaceHalfZ - 0.4f), new Vector3(0.4f, 4.6f, 0.4f), post);
            Block(room, $"Hammer{i}_Beam", new Vector3(x, 4.7f, 0f), new Vector3(0.4f, 0.3f, RaceHalfZ * 2f + 1.2f), post);
            var pivot = new GameObject($"Hammer{i}").transform;
            pivot.SetParent(room, false);
            pivot.localPosition = new Vector3(x, 4.5f, 0f);
            Block(pivot, "Arm", new Vector3(x, 2.85f, 0f), new Vector3(0.15f, 3.3f, 0.15f), post);
            Block(pivot, "Head", new Vector3(x, 1f, 0f), new Vector3(1f, 1f, 1.6f), hammer);
            pivot.gameObject.AddComponent<RaceObstacle>().Configure(RaceObstacle.Motion.Swing, Vector3.right, 3f, i, 60f, 0f, 0f, true);
        }

        // 3. 문 5개: 0·3번은 4초 중 앞 2초, 1·4번은 뒤 2초 열림 (땅으로 내려감), 가운데는 늘 닫힘
        var door = Mat("Race_Door", new Color(1f, 0.85f, 0.25f));
        for (var i = 0; i < 5; i++)
        {
            var z = -4f + i * 2f;
            var go = Block(room, $"Door{i}", new Vector3(52f, 1.2f, z), new Vector3(0.4f, 2.4f, 1.95f), door);
            if (i != 2)
            {
                var first = i == 0 || i == 3;
                go.AddComponent<RaceObstacle>().Configure(RaceObstacle.Motion.Door, Vector3.up, 4f, 0f, 2.5f, first ? 0f : 2f, first ? 2f : 4f, true);
            }
        }

        Block(room, "Door_Lintel", new Vector3(52f, 2.55f, 0f), new Vector3(0.5f, 0.3f, RaceHalfZ * 2f), post);

        // 4. 꺼지는 발판: 4줄 × 3칸, 칸마다 6초 중 2초 사라짐 (한 줄에 늘 2칸은 남음), 사라지기 0.6초 전 떨림
        for (var c = 0; c < 4; c++)
        {
            for (var r = 0; r < 3; r++)
            {
                var go = Block(room, $"Tile{c}_{r}", new Vector3(RacePitMinX + 1.5f + c * 3f, -0.15f, (r - 1) * 3.33f), new Vector3(2.75f, 0.3f, 3.1f), tile);
                go.AddComponent<RaceObstacle>().Configure(RaceObstacle.Motion.Tile, Vector3.up, 6f, (r + c) % 3 * 2f, 0f, 0f, 2f, false);
            }
        }

        var pitCenter = new Vector3((RacePitMinX + RacePitMaxX) / 2f, 0f, 0f);
        var pitSize = new Vector3(RacePitMaxX - RacePitMinX, 0f, RaceHalfZ * 2f);
        Block(room, "Pit_Floor", pitCenter + new Vector3(0f, -1.05f, 0f), new Vector3(pitSize.x, 0.1f, pitSize.z), floor);
        // 슬라임 판은 바깥 잔디(OuterGrass, 윗면 y −0.05) 바로 위에 둔다: 깊이 두면 잔디에 가려 구멍이 땅처럼 보인다 (지시서 052b)
        Decor(room, "Pit_Slime", pitCenter + new Vector3(0f, -0.04f, 0f), new Vector3(pitSize.x, 0.01f, pitSize.z), Mat("Race_Slime", new Color(0.4f, 0.85f, 0.3f)));
        foreach (var z in new[] { -1f, 1f })
        {
            Block(room, $"Pit_Side{(z > 0 ? "N" : "S")}", pitCenter + new Vector3(0f, -0.05f, z * (RaceHalfZ + 2.5f)), new Vector3(pitSize.x, 0.1f, 5f), floor);
        }

        var fall = new GameObject("Pit_FallZone");
        fall.transform.SetParent(room, false);
        fall.transform.localPosition = pitCenter + new Vector3(0f, -0.8f, 0f);
        fall.AddComponent<FallZone>().Size = new Vector3(pitSize.x, 1.1f, pitSize.z); // 윗면 y −0.25 (발판 위에 선 발 높이 0보다 아래)

        BuildRaceExtras(room, rail);

        // 구간마다 체크포인트 (코스 방향을 보게)
        var forward = Quaternion.Euler(0f, 90f, 0f);
        var checkpoints = new[] { 28f, 48f, 56f, 72f }.Select((x, i) =>
        {
            Checkpoint(room, $"Checkpoint{i + 1}", new Vector3(x, 0f, 0f), forward, new Vector3(RaceHalfZ * 2f, 3f, 2f), pad, $"체크포인트 {i + 1}");
            return room.Find($"Checkpoint{i + 1}").GetComponent<TutorialCheckpoint>();
        }).ToArray();

        // 5. 골인 아치 + 골인 마당 포털 (광장으로 / 처음부터)
        Prop(room, $"{ArmoryRoot}/Decorative Props/Entrance Arch/EntranceArch", new Vector3(RaceGoalX, 0f, 0f), 90f);
        Sign(room, "Sign_Goal", new Vector3(RaceGoalX - ArchSignOut, ArchSignY, 0f), Vector3.left, 3.6f, 0.8f, "골인!", null, 240);
        Decor(room, "GoalLine", new Vector3(RaceGoalX + 0.5f, 0.01f, 0f), new Vector3(0.3f, 0.02f, RaceHalfZ * 2f), post);
        Portal(room, "Portal_GoalToPlaza", new Vector3(RaceMaxX - 2f, 0f, -5f), 270f, 1f, WorldLayout.RaceGatePoint, WorldLayout.RaceGateYaw, "광장으로");
        Portal(room, "Portal_Retry", new Vector3(RaceMaxX - 2f, 0f, 5f), 270f, 1f, WorldLayout.RaceHallPoint, WorldLayout.RaceHallYaw, "처음부터");

        // 시간 재기 (이 기기) + 기록 (서버, 씬에 놓인 NetworkObject)
        var course = new GameObject("RaceCourse").transform;
        course.SetParent(room, false);
        var start = new GameObject("StartGate").transform;
        start.SetParent(course, false);
        start.SetPositionAndRotation(new Vector3(0.5f, 0f, 0f), forward);
        var finish = new GameObject("FinishGate").transform;
        finish.SetParent(course, false);
        finish.SetPositionAndRotation(new Vector3(RaceGoalX + 0.5f, 0f, 0f), forward);
        var timer = new SerializedObject(course.gameObject.AddComponent<RaceTimer>());
        timer.FindProperty("_start").objectReferenceValue = start;
        timer.FindProperty("_finish").objectReferenceValue = finish;
        timer.FindProperty("_gateSize").vector3Value = new Vector3(RaceHalfZ * 2f, 3f, 1f);
        var list = timer.FindProperty("_checkpoints");
        list.arraySize = checkpoints.Length;
        for (var i = 0; i < checkpoints.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = checkpoints[i];
        timer.ApplyModifiedPropertiesWithoutUndo();

        var recordsGo = new GameObject("RaceRecords");
        recordsGo.transform.SetParent(room, false);
        recordsGo.AddComponent<Unity.Netcode.NetworkObject>();
        var records = new SerializedObject(recordsGo.AddComponent<RaceRecords>());
        var boardList = records.FindProperty("_boards");
        boardList.arraySize = boards.Length;
        for (var i = 0; i < boards.Length; i++) boardList.GetArrayElementAtIndex(i).objectReferenceValue = boards[i];
        records.ApplyModifiedPropertiesWithoutUndo();

        // 파티 라운드 (지시서 052a): 출발 문(카운트다운 동안만 켜짐, 점프로 못 넘는 1.2 m) + 서버 라운드 진행 (씬 NetworkObject, 방 원점)
        var gate = Block(room, "PartyGate", new Vector3(1.3f, 0.6f, 0f), new Vector3(0.3f, 1.2f, RaceHalfZ * 2f), Mat("Race_Door", new Color(1f, 0.85f, 0.25f)));
        GameObjectUtility.SetStaticEditorFlags(gate, 0);
        gate.SetActive(false);
        var partyGo = new GameObject("RaceParty");
        partyGo.transform.SetParent(room, false);
        partyGo.AddComponent<Unity.Netcode.NetworkObject>();
        var party = new SerializedObject(partyGo.AddComponent<RaceParty>());
        party.FindProperty("_gate").objectReferenceValue = gate;
        var checks = party.FindProperty("_checkXs");
        var checkXs = new[] { 10f, 28f, 48f, 56f }; // 도는 막대 1 · 체크포인트 1·2·3 (순서대로 지나야 완주)
        checks.arraySize = checkXs.Length;
        for (var i = 0; i < checkXs.Length; i++) checks.GetArrayElementAtIndex(i).floatValue = checkXs[i];
        party.FindProperty("_goalX").floatValue = RaceGoalX + 0.5f;
        party.FindProperty("_roomMin").vector2Value = new Vector2(RaceMinX, -RaceYardHalfZ);
        party.FindProperty("_roomMax").vector2Value = new Vector2(RaceMaxX, SurviveCenter.z + SurviveLedgeEdge + 0.5f);
        party.FindProperty("_pad").objectReferenceValue = BuildSurvivePad(room, floor, rail);
        party.ApplyModifiedPropertiesWithoutUndo();

        // 먼 산·구름 (충돌 없음)
        var random = new System.Random(1024);
        for (var i = 0; i < 6; i++)
        {
            var dir = Quaternion.Euler(0f, i * 60f + Range(random, -10f, 10f), 0f) * Vector3.forward;
            Prop(room, $"{RpgRoot}/Nature/Terrain/rpgpp_lt_mountain_01", RaceCenter + dir * Range(random, 180f, 220f), Range(random, 0f, 360f), Range(random, 0.7f, 1f), false);
        }

        for (var i = 0; i < 4; i++)
        {
            var dir = Quaternion.Euler(0f, i * 90f + Range(random, -20f, 20f), 0f) * Vector3.forward;
            Prop(room, $"{RpgRoot}/Nature/Sky/rpgpp_lt_cloud_0{1 + i % 2}", RaceCenter + dir * Range(random, 80f, 130f) + Vector3.up * Range(random, 50f, 70f),
                Range(random, 0f, 360f), Range(random, 0.8f, 1.2f), false);
        }

        // 움직이는 장애물은 정적 배칭하면 안 움직인다
        foreach (var moving in room.GetComponentsInChildren<RaceObstacle>())
        {
            foreach (var t in moving.GetComponentsInChildren<Transform>())
            {
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
            }
        }

        ReplaceRailsWithFences(room);
        room.position = WorldLayout.RaceShift;
        return room;
    }

    // 지시서 052c 새 장애물: 진흙 우회길(빠르지만 위험한 발판 vs 안전하지만 느린 길), 골인 앞 가로로 굴러오는 술통, 문 뒤를 오가는 닭.
    // 모두 땅 높이 0~0.6 m (앉은 VR에서 숙일 필요 없음). 술통·닭은 RaceObstacle(서버 시간 + 위상)이라 모든 기기가 같다.
    private static void BuildRaceExtras(Transform room, Material rail)
    {
        // 진흙 길: 바닥(윗면 y 0.01) + 진흙 웅덩이 무늬 + 바깥 난간 + 양 끝 막이 + 속도 ½ 구역
        var mud = Mat("Race_Mud", new Color(0.42f, 0.28f, 0.16f));
        var mudDark = Mat("Race_MudDark", new Color(0.3f, 0.19f, 0.1f));
        var midX = (RaceMudInX + RaceMudOutX) / 2f;
        var midZ = (RaceHalfZ + RaceMudOuterZ) / 2f;
        var lengthX = RaceMudOutX - RaceMudInX;
        var widthZ = RaceMudOuterZ - RaceHalfZ;
        Block(room, "Mud_Floor", new Vector3(midX, -0.04f, midZ), new Vector3(lengthX, 0.1f, widthZ), mud);
        var random = new System.Random(52);
        for (var i = 0; i < 9; i++)
        {
            var size = Range(random, 0.5f, 1.1f);
            var puddle = Decor(room, "Mud_Puddle", new Vector3(RaceMudInX + 1f + i * (lengthX - 2f) / 8f, 0.015f, midZ + Range(random, -0.8f, 0.8f)),
                new Vector3(size, 0.01f, size * Range(random, 0.6f, 1f)), mudDark);
            puddle.transform.rotation = Quaternion.Euler(0f, Range(random, 0f, 90f), 0f);
        }

        Block(room, "Rail_Mud_N", new Vector3(midX, 0.5f, RaceMudOuterZ), new Vector3(lengthX + 0.2f, 1f, 0.2f), rail);
        Block(room, "Rail_Mud_W", new Vector3(RaceMudInX, 0.5f, midZ), new Vector3(0.2f, 1f, widthZ), rail);
        Block(room, "Rail_Mud_E", new Vector3(RaceMudOutX, 0.5f, midZ), new Vector3(0.2f, 1f, widthZ), rail);
        var zone = new GameObject("Mud_Zone");
        zone.transform.SetParent(room, false);
        zone.transform.localPosition = new Vector3(midX, 0.5f, midZ);
        zone.AddComponent<RaceMud>().Configure(new Vector3(lengthX, 2f, widthZ), 0.5f);
        Sign(room, "Sign_Mud", new Vector3(RaceMudInX + RaceMudGap / 2f, 2.1f, RaceHalfZ + 0.1f), Vector3.left, 2.4f, 1f, "진흙 길", "안 떨어지지만 느려요", 150, 90);

        // 술통: 북쪽 더미에서 나와 남쪽으로 3.5초에 굴러감, 2.2초마다 하나 (점프 0.7 m로 넘는 지름 0.6 m)
        var barrelPath = $"{RpgRoot}/Props/Containers/rpgpp_lt_barrel_01";
        for (var i = 0; i < 2; i++)
        {
            var pivot = new GameObject($"Barrel{i}").transform;
            pivot.SetParent(room, false);
            pivot.localPosition = new Vector3(RaceBarrelX, RaceBarrelRadius, 0f);
            var visual = Prop(pivot, barrelPath, Vector3.zero, 0f, 0.7f, false);
            if (visual != null)
            {
                // 세운 통(축 y, 바닥 피벗, 가운데 y 0.57 × 0.7)을 눕혀 축을 x로, 가운데를 피벗에
                visual.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                visual.transform.localPosition = new Vector3(0.4f, 0f, 0f);
            }
            var body = pivot.gameObject.AddComponent<CapsuleCollider>();
            body.direction = 0;
            body.radius = RaceBarrelRadius;
            body.height = 0.82f;
            pivot.gameObject.AddComponent<RaceObstacle>().Configure(RaceObstacle.Motion.Roll, Vector3.back, 4.4f, i * 2.2f, RaceHalfZ + 0.6f, RaceBarrelRadius, 3.5f, true);
        }

        foreach (var z in new[] { RaceHalfZ + 1.3f, -RaceHalfZ - 1.3f })
        {
            Prop(room, barrelPath, new Vector3(RaceBarrelX - 0.5f, 0f, z), 20f, 0.8f, false);
            Prop(room, barrelPath, new Vector3(RaceBarrelX + 0.5f, 0f, z + 0.3f), 70f, 0.8f, false);
        }

        // 닭 3마리: 문(x 52) 뒤에서 코스를 가로질러 오간다 (몸 높이 0.5 m, 점프로 넘거나 피함)
        var white = Mat("Race_ChickenWhite", new Color(0.97f, 0.95f, 0.9f));
        var red = Mat("Race_ChickenRed", new Color(0.9f, 0.15f, 0.12f));
        var orange = Mat("Race_ChickenBeak", new Color(1f, 0.6f, 0.1f));
        var black = Mat("Race_ChickenEye", new Color(0.08f, 0.08f, 0.08f));
        var chickens = new[] { (x: 53.3f, period: 10f, phase: 0f, amount: 4.2f), (x: 54.5f, period: 12f, phase: 4f, amount: 4.2f), (x: 53.9f, period: 8f, phase: 2f, amount: 3.2f) };
        for (var i = 0; i < chickens.Length; i++)
        {
            var c = chickens[i];
            var pivot = new GameObject($"Chicken{i}").transform;
            pivot.SetParent(room, false);
            pivot.localPosition = new Vector3(c.x, 0f, 0f);
            Shape(pivot, PrimitiveType.Sphere, new Vector3(0f, 0.26f, 0f), new Vector3(0.32f, 0.3f, 0.42f), white);
            Shape(pivot, PrimitiveType.Sphere, new Vector3(0f, 0.34f, -0.2f), new Vector3(0.14f, 0.2f, 0.12f), white);
            Shape(pivot, PrimitiveType.Sphere, new Vector3(0f, 0.45f, 0.15f), new Vector3(0.18f, 0.18f, 0.18f), white);
            Shape(pivot, PrimitiveType.Cube, new Vector3(0f, 0.56f, 0.15f), new Vector3(0.04f, 0.07f, 0.11f), red);
            Shape(pivot, PrimitiveType.Cube, new Vector3(0f, 0.43f, 0.26f), new Vector3(0.05f, 0.04f, 0.08f), orange);
            Shape(pivot, PrimitiveType.Cube, new Vector3(0f, 0.38f, 0.22f), new Vector3(0.03f, 0.05f, 0.03f), red);
            foreach (var side in new[] { -1f, 1f })
            {
                Shape(pivot, PrimitiveType.Sphere, new Vector3(side * 0.075f, 0.47f, 0.21f), Vector3.one * 0.03f, black);
                Shape(pivot, PrimitiveType.Cube, new Vector3(side * 0.07f, 0.06f, 0f), new Vector3(0.03f, 0.12f, 0.03f), orange);
            }
            var body = pivot.gameObject.AddComponent<BoxCollider>();
            body.center = new Vector3(0f, 0.3f, 0f);
            body.size = new Vector3(0.34f, 0.5f, 0.5f);
            pivot.gameObject.AddComponent<RaceObstacle>().Configure(RaceObstacle.Motion.Patrol, Vector3.forward, c.period, c.phase, c.amount, 0f, 0f, true);
        }
    }

    // 충돌 없는 기본 도형 (부모 기준 위치·크기)
    private static void Shape(Transform parent, PrimitiveType type, Vector3 localPosition, Vector3 scale, Material material)
    {
        var go = GameObject.CreatePrimitive(type);
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localScale = scale;
        var renderer = go.GetComponent<Renderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // 버티기 발판 판 (지시서 052b): 발판(바둑판 두 색, 움직이므로 Static 끔) + 슬라임 구덩이 + 구경 둘레 길 + 난간 + 안내판
    private static RaceSurvivalPad BuildSurvivePad(Transform room, Material floor, Material rail)
    {
        var root = new GameObject("SurvivePad").transform;
        root.SetParent(room, false);
        root.localPosition = SurviveCenter;
        var colors = new[] { Mat("Race_SurviveTileA", new Color(1f, 0.75f, 0.3f)), Mat("Race_SurviveTileB", new Color(1f, 0.92f, 0.55f)) };
        var tiles = new Transform[SurviveColumns * SurviveColumns];
        for (var row = 0; row < SurviveColumns; row++)
        {
            for (var column = 0; column < SurviveColumns; column++)
            {
                var local = new Vector3((column - (SurviveColumns - 1) / 2f) * SurviveTile, -0.15f, (row - (SurviveColumns - 1) / 2f) * SurviveTile);
                var go = Block(root, $"Tile{row}_{column}", SurviveCenter + local, new Vector3(SurviveTile - 0.08f, 0.3f, SurviveTile - 0.08f), colors[(row + column) % 2]);
                GameObjectUtility.SetStaticEditorFlags(go, 0);
                tiles[row * SurviveColumns + column] = go.transform;
            }
        }

        var pitSize = SurvivePitEdge * 2f;
        Block(root, "Pit_Floor", SurviveCenter + new Vector3(0f, -1.05f, 0f), new Vector3(pitSize, 0.1f, pitSize), floor);
        Decor(root, "Pit_Slime", SurviveCenter + new Vector3(0f, -0.04f, 0f), new Vector3(pitSize, 0.01f, pitSize), Mat("Race_Slime", new Color(0.4f, 0.85f, 0.3f))); // 잔디 위 (코스 구덩이와 같은 이유)
        var fall = new GameObject("Pit_FallZone");
        fall.transform.SetParent(root, false);
        fall.transform.localPosition = new Vector3(0f, -0.8f, 0f);
        fall.AddComponent<FallZone>().Size = new Vector3(pitSize, 1.1f, pitSize); // 윗면 y −0.25: 떨어지면 둘레 길(부활 지점)로

        // 구경 둘레 길 (윗면 y 0) + 바깥 난간
        var ledge = SurviveLedgeEdge - SurvivePitEdge;
        var mid = (SurvivePitEdge + SurviveLedgeEdge) / 2f;
        foreach (var sign in new[] { -1f, 1f })
        {
            Block(root, $"Ledge_{(sign > 0 ? "N" : "S")}", SurviveCenter + new Vector3(0f, -0.05f, sign * mid), new Vector3(SurviveLedgeEdge * 2f, 0.1f, ledge), floor);
            Block(root, $"Ledge_{(sign > 0 ? "E" : "W")}", SurviveCenter + new Vector3(sign * mid, -0.05f, 0f), new Vector3(ledge, 0.1f, pitSize), floor);
            Block(root, $"Rail_{(sign > 0 ? "N" : "S")}", SurviveCenter + new Vector3(0f, 0.5f, sign * SurviveLedgeEdge), new Vector3(SurviveLedgeEdge * 2f, 1f, 0.2f), rail);
            Block(root, $"Rail_{(sign > 0 ? "E" : "W")}", SurviveCenter + new Vector3(sign * SurviveLedgeEdge, 0.5f, 0f), new Vector3(0.2f, 1f, SurviveLedgeEdge * 2f), rail);
        }

        Sign(root, "Sign_Survive", SurviveCenter + new Vector3(0f, 2.6f, SurviveLedgeEdge - 0.3f), Vector3.back, 4.4f, 1.6f, "버티기",
            "흔들리는 발판은 곧 떨어져요! 옆 칸으로\n떨어지면 둘레에서 구경해요", 170, 95);

        var pad = root.gameObject.AddComponent<RaceSurvivalPad>();
        pad.Configure(tiles, SurviveColumns, SurviveTile, mid);
        return pad;
    }

    private static void RaceChicane(Transform room, float x, bool split, Material pink, Material cyan, Material white)
    {
        var root = new GameObject(split ? $"Split_{x}" : $"Merge_{x}").transform;
        root.SetParent(room, false);
        // 1.15 m는 점프로 넘을 수 없지만 눈높이 아래라 다음 장애물이 보인다.
        void Divider(float z, float width)
        {
            var center = new Vector3(x, 0.575f, z);
            Block(root, "Divider", center, new Vector3(0.48f, 1.15f, width), split ? pink : cyan);
            Decor(root, "Cap", center + Vector3.up * 0.55f, new Vector3(0.5f, 0.08f, width), white);
        }
        if (split) Divider(0f, 4.2f);
        foreach (var side in new[] { -1f, 1f })
        {
            if (!split) Divider(side * 3.3f, 3.4f);
            // 근거리에서는 바닥이 시야 아래로 사라지므로 가림판 정면에도 진행 방향을 표시한다.
            var face = new Vector3(x - 0.26f, 0.61f, side * (split ? 1.61f : 2.14f));
            var toward = Vector3.forward * (split ? side : -side);
            foreach (var angle in new[] { -36f, 36f })
            {
                var axis = Quaternion.AngleAxis(angle, Vector3.right) * toward;
                var bar = Decor(root, "Turn", face - axis * 0.28f, new Vector3(0.035f, 0.145f, 0.65f), white);
                bar.transform.rotation = Quaternion.LookRotation(axis);
            }
            var turn = new Vector3(1f, 0f, side * (split ? 1f : -1f)).normalized;
            var tip = new Vector3(x - 0.76f, 0.036f, side * (split ? 3.3f : 0.85f));
            Chevron(root, tip, turn, white);
            Chevron(root, tip - turn * 0.82f, turn, white);
        }
    }

    private static void Chevron(Transform parent, Vector3 tip, Vector3 direction, Material material)
    {
        foreach (var angle in new[] { -37f, 37f })
        {
            var axis = Quaternion.AngleAxis(angle, Vector3.up) * direction;
            var bar = Decor(parent, "Arrow", tip - axis * 0.34f, new Vector3(0.17f, 0.016f, 0.78f), material);
            bar.transform.rotation = Quaternion.LookRotation(axis);
        }
    }

    // 광장 쪽 레이스 입구 (아레나 입구 남쪽): 아치 + 물감 막 포털 + 뒤 벽
    private static void BuildRaceGate(Transform parent)
    {
        var gate = new GameObject("RaceGate").transform;
        gate.SetParent(parent, false);
        var z = WorldLayout.RaceGatePoint.z;
        Portal(gate, "Portal_ToRace", new Vector3(-22f, 0f, z), 90f, -1f, WorldLayout.RaceHallPoint, WorldLayout.RaceHallYaw, "장애물 레이스");
        Block(gate, "Gate_Back", new Vector3(-24.4f, 2.1f, z), new Vector3(0.4f, 4.2f, 7.6f), Mat("World_LobbyWall", new Color(0.55f, 0.65f, 0.8f)));
    }

    // ───────────────────────────── 공포 미로 방 (지시서 025) ─────────────────────────────
    // 방 좌표 원점 = 미로 남서 모서리. 다 지은 뒤 루트를 WorldLayout.MazeShift만큼 옮긴다.
    // 입구 홀(x −6~9, z −10~0, 밝음) → 칸 (0,0) 남쪽 틈 → 미로(어둠·안개·손전등·귀신) → 칸 (12,12) 북쪽 틈 → 출구 방(x 27~43.5, z 39~49, 밝음).
    private const float MazeHallMinX = -6f, MazeHallMaxX = 9f, MazeHallMinZ = -10f;
    private const float MazeExitMinX = MazeGrid.Extent - 12f, MazeExitMaxX = MazeGrid.Extent + 4.5f, MazeExitMaxZ = MazeGrid.Extent + 10f;
    private const float MazeRoomWallHeight = 3f;
    private static readonly Bounds MazeZoneBounds = new Bounds(
        new Vector3(MazeGrid.Extent / 2f, 10f, MazeGrid.Extent / 2f + 1.5f) + WorldLayout.MazeShift, new Vector3(MazeGrid.Extent + 20f, 60f, MazeGrid.Extent + 28f));

    private static Transform BuildMazeRoom()
    {
        var room = new GameObject("MazeRoom").transform; // 광장 Environment 밖 (WorldZones가 구역별로 끈다)
        var ext = MazeGrid.Extent;
        var wall = Mat("Maze_Wall", new Color(0.33f, 0.31f, 0.36f));
        var roomWall = Mat("Maze_RoomWall", new Color(0.55f, 0.5f, 0.62f));

        // 바닥: 미로(어두운 돌) · 입구 홀 · 출구 방(밝은 금색) · 바깥 넓은 땅
        Block(room, "Floor_Maze", new Vector3(ext / 2f, -0.05f, ext / 2f), new Vector3(ext + 0.6f, 0.1f, ext + 0.6f), Mat("Maze_Floor", new Color(0.22f, 0.2f, 0.22f)));
        Block(room, "Floor_Hall", new Vector3((MazeHallMinX + MazeHallMaxX) / 2f, -0.05f, MazeHallMinZ / 2f), new Vector3(MazeHallMaxX - MazeHallMinX, 0.1f, -MazeHallMinZ), Mat("Maze_HallFloor", new Color(0.5f, 0.46f, 0.56f)));
        Block(room, "Floor_Exit", new Vector3((MazeExitMinX + MazeExitMaxX) / 2f, -0.05f, (ext + MazeExitMaxZ) / 2f), new Vector3(MazeExitMaxX - MazeExitMinX, 0.1f, MazeExitMaxZ - ext), Mat("Maze_ExitFloor", new Color(0.95f, 0.82f, 0.45f)));
        Decor(room, "OuterGround", new Vector3(ext / 2f, -0.08f, ext / 2f), new Vector3(300f, 0.02f, 300f), Mat("Maze_Outer", new Color(0.16f, 0.2f, 0.14f)));

        // 미로 안쪽(벽·천장·사무실·휴게실·길 안내)은 MazeMap이 판마다 시드로 짓는다 (지시서 054a)
        var map = new SerializedObject(room.gameObject.AddComponent<MazeMap>());
        map.FindProperty("_wall").objectReferenceValue = Mat("Maze_OfficeWall", Color.white);
        map.FindProperty("_furniture").objectReferenceValue = Mat("Maze_Furniture", new Color(0.4f, 0.4f, 0.41f));
        map.FindProperty("_ceiling").objectReferenceValue = Mat("Maze_Ceiling", Color.white);
        var lamp = GetOrCreateUnlitMaterial("Maze_Lamp");
        lamp.SetColor("_BaseColor", new Color(0.75f, 0.78f, 0.74f));
        EditorUtility.SetDirty(lamp);
        map.FindProperty("_lamp").objectReferenceValue = lamp;
        var amber = GetOrCreateUnlitMaterial("Maze_Amber");
        amber.SetColor("_BaseColor", new Color(1f, 0.59f, 0.22f));
        EditorUtility.SetDirty(amber);
        map.FindProperty("_refuge").objectReferenceValue = amber;
        map.FindProperty("_poster").objectReferenceValue = Mat("Maze_Poster", new Color(0.55f, 0.42f, 0.4f));
        map.ApplyModifiedPropertiesWithoutUndo();

        // 입구 홀·출구 방 벽 (미로 바깥벽이 이어지는 쪽은 그대로 쓴다)
        RoomWall(room, "HallWall_W", new Vector3(MazeHallMinX, 0f, MazeHallMinZ), new Vector3(MazeHallMinX, 0f, 0f), roomWall);
        RoomWall(room, "HallWall_S", new Vector3(MazeHallMinX, 0f, MazeHallMinZ), new Vector3(MazeHallMaxX, 0f, MazeHallMinZ), roomWall);
        RoomWall(room, "HallWall_E", new Vector3(MazeHallMaxX, 0f, MazeHallMinZ), new Vector3(MazeHallMaxX, 0f, 0f), roomWall);
        RoomWall(room, "HallWall_N", new Vector3(MazeHallMinX, 0f, 0f), new Vector3(0f, 0f, 0f), roomWall);
        RoomWall(room, "ExitWall_W", new Vector3(MazeExitMinX, 0f, ext), new Vector3(MazeExitMinX, 0f, MazeExitMaxZ), roomWall);
        RoomWall(room, "ExitWall_N", new Vector3(MazeExitMinX, 0f, MazeExitMaxZ), new Vector3(MazeExitMaxX, 0f, MazeExitMaxZ), roomWall);
        RoomWall(room, "ExitWall_E", new Vector3(MazeExitMaxX, 0f, ext), new Vector3(MazeExitMaxX, 0f, MazeExitMaxZ), roomWall);
        RoomWall(room, "ExitWall_S", new Vector3(ext, 0f, ext), new Vector3(MazeExitMaxX, 0f, ext), roomWall);

        // 입구 홀: 광장 포털 + 안내 + 기록판
        Portal(room, "Portal_HallToPlaza", new Vector3(MazeHallMinX + 2f, 0f, MazeHallMinZ / 2f), 90f, -1f, WorldLayout.MazeGatePoint, WorldLayout.MazeGateYaw, "광장으로");
        Sign(room, "Sign_MazeRules", new Vector3(6.6f, 1.75f, -0.25f), Vector3.back, 4.6f, 2.3f, "색을 잃은 사무소",
            "빛나는 물감 병을 찾아 북동쪽 출구 문에 부어요\n병 위를 지나가면 주워요 (한 사람 하나씩)\n트리거(PC는 F)로 손도장을 찍어 친구에게 알려요\n휴게실은 안전! 가운데를 밟으면 잡혀도 여기서 계속\n무서우면 설정(☰) → 광장으로", 170, 92);
        Sign(room, "Sign_MazeEntrance", new Vector3(MazeGrid.Cell / 2f, 2.85f, -0.25f), Vector3.back, 2.4f, 0.5f, "입구", null, 220);
        var boards = new[]
        {
            Sign(room, "Board_Hall", new Vector3(MazeHallMaxX - 0.25f, 1.9f, MazeHallMinZ / 2f), Vector3.left, 3.2f, 2.8f, "팀 탈출 기록", "-", 170, 115),
            Sign(room, "Board_Exit", new Vector3((MazeExitMinX + ext) / 2f, 1.9f, MazeExitMaxZ - 0.25f), Vector3.back, 3.2f, 2.8f, "팀 탈출 기록", "-", 170, 115),
        };
        foreach (var board in boards)
        {
            board.alignment = TextAnchor.UpperLeft;
            board.supportRichText = true;
        }

        // 출구 방: 축하 안내 + 광장 포털
        Sign(room, "Sign_Escaped", new Vector3(MazeExitMinX + 0.25f, 1.9f, (ext + MazeExitMaxZ) / 2f), Vector3.right, 3.4f, 1.2f, "탈출 성공!", "포털로 광장에 돌아가요", 220, 110);
        Portal(room, "Portal_ExitToPlaza", new Vector3(MazeExitMaxX - 2f, 0f, (ext + MazeExitMaxZ) / 2f), 270f, 1f, WorldLayout.MazeGatePoint, WorldLayout.MazeGateYaw, "광장으로");

        // 기록판 (서버, 씬 NetworkObject, 지시서 039: 종목 = 미로)
        var recordsGo = new GameObject("MazeRecords");
        recordsGo.transform.SetParent(room, false);
        recordsGo.AddComponent<Unity.Netcode.NetworkObject>();
        var records = new SerializedObject(recordsGo.AddComponent<RaceRecords>());
        records.FindProperty("_kind").enumValueIndex = (int)ZoneKind.Maze;
        var boardList = records.FindProperty("_boards");
        boardList.arraySize = boards.Length;
        for (var i = 0; i < boards.Length; i++) boardList.GetArrayElementAtIndex(i).objectReferenceValue = boards[i];
        records.ApplyModifiedPropertiesWithoutUndo();

        recordsGo.AddComponent<MazeGuide>();

        // 한 판 (지시서 054a, 씬 NetworkObject): 지도 시드·물감 병·출구 문·손도장
        var glow = MazeGlowMat("Maze_Glow", Color.white, false, false);
        var glowAdd = MazeGlowMat("Maze_GlowAdd", Color.white, true, false);
        var runGo = new GameObject("MazeRun");
        runGo.transform.SetParent(room, false);
        runGo.AddComponent<Unity.Netcode.NetworkObject>();
        var run = new SerializedObject(runGo.AddComponent<MazeRun>());
        run.FindProperty("_map").objectReferenceValue = room.GetComponent<MazeMap>();
        run.FindProperty("_glow").objectReferenceValue = glow;
        run.FindProperty("_glowAdditive").objectReferenceValue = glowAdd;
        run.FindProperty("_jarMesh").objectReferenceValue = MazeJarMesh();
        var (door, stripes) = BuildMazeDoor(room, glow);
        run.FindProperty("_door").objectReferenceValue = door;
        var stripeList = run.FindProperty("_doorStripes");
        stripeList.arraySize = stripes.Length;
        for (var i = 0; i < stripes.Length; i++) stripeList.GetArrayElementAtIndex(i).objectReferenceValue = stripes[i];
        run.ApplyModifiedPropertiesWithoutUndo();
        var beams = new SerializedObject(room.gameObject.AddComponent<MazeBeams>());
        beams.FindProperty("_material").objectReferenceValue = MazeGlowMat("Maze_Beam", new Color(1f, 0.93f, 0.78f, 0.1f), true, true);
        beams.ApplyModifiedPropertiesWithoutUndo();

        // 귀신 3종 (서버 AI, 지시서 054) + 지휘·소리·탈출·어둠
        BuildMazeGhost(room, MazeGhost.Kind.Shadow);
        BuildMazeGhost(room, MazeGhost.Kind.Guard);
        BuildMazeGhost(room, MazeGhost.Kind.Mannequin);

        room.gameObject.AddComponent<MazeDirector>();
        room.gameObject.AddComponent<MazeAudio>();
        var exit = new SerializedObject(room.gameObject.AddComponent<MazeExit>());
        exit.FindProperty("_vignette").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/Comfort_Vignette.mat");
        exit.ApplyModifiedPropertiesWithoutUndo();
        var atmosphere = new SerializedObject(room.gameObject.AddComponent<ZoneAtmosphere>());
        var bright = atmosphere.FindProperty("_brightAreas");
        bright.arraySize = 2;
        bright.GetArrayElementAtIndex(0).boundsValue = new Bounds(
            new Vector3((MazeHallMinX + MazeHallMaxX) / 2f, 2f, MazeHallMinZ / 2f - 0.15f) + WorldLayout.MazeShift, new Vector3(MazeHallMaxX - MazeHallMinX, 10f, -MazeHallMinZ - 0.3f));
        atmosphere.FindProperty("_darkSky").objectReferenceValue = MazeDarkSky();
        bright.GetArrayElementAtIndex(1).boundsValue = new Bounds(
            new Vector3((MazeExitMinX + MazeExitMaxX) / 2f, 2f, (ext + MazeExitMaxZ) / 2f + 0.15f) + WorldLayout.MazeShift, new Vector3(MazeExitMaxX - MazeExitMinX, 10f, MazeExitMaxZ - ext - 0.3f));
        atmosphere.ApplyModifiedPropertiesWithoutUndo();

        room.position = WorldLayout.MazeShift;
        return room;
    }

    // 출구 칸 북쪽 틈을 막는 문 + 미로 쪽 면의 색 띠 6개 (MazeRun이 필요한 수만큼 보이고 부은 만큼 칠함)
    private static (GameObject door, Renderer[] stripes) BuildMazeDoor(Transform room, Material glow)
    {
        var x = MazeGrid.LocalCenter(MazeGrid.Exit).x;
        var width = MazeGrid.Cell - MazeGrid.WallThickness;
        var door = Block(room, "ExitDoor", new Vector3(x, MazeGrid.WallHeight / 2f, MazeGrid.Extent), new Vector3(width, MazeGrid.WallHeight, 0.25f),
            Mat("Maze_Door", new Color(0.36f, 0.35f, 0.37f)));
        GameObjectUtility.SetStaticEditorFlags(door, 0);
        var stripes = new Renderer[6];
        for (var i = 0; i < stripes.Length; i++)
        {
            var stripe = Decor(door.transform, $"Stripe_{i}", Vector3.zero, Vector3.one, glow);
            GameObjectUtility.SetStaticEditorFlags(stripe, 0);
            stripe.transform.localScale = new Vector3(0.42f / width, 2.3f / MazeGrid.WallHeight, 0.2f);
            stripe.transform.position = new Vector3(x + (i - 2.5f) * 0.6f, 1.45f, MazeGrid.Extent - 0.14f);
            stripes[i] = stripe.GetComponent<Renderer>();
        }

        Sign(room, "Sign_ExitDoor", new Vector3(x, 3.0f, MazeGrid.Extent - 0.15f), Vector3.back, 3.4f, 0.55f, "물감 병을 부어요", null, 200);
        return (door, stripes);
    }

    // 물감 병 (몸통 + 목 + 마개) 메시 하나
    private static Mesh MazeJarMesh()
    {
        var cylinder = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
        var sphere = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
        var mesh = new Mesh();
        mesh.CombineMeshes(new[]
        {
            new CombineInstance { mesh = cylinder, transform = Matrix4x4.TRS(new Vector3(0f, 0.11f, 0f), Quaternion.identity, new Vector3(0.18f, 0.11f, 0.18f)) },
            new CombineInstance { mesh = sphere, transform = Matrix4x4.TRS(new Vector3(0f, 0.22f, 0f), Quaternion.identity, new Vector3(0.18f, 0.1f, 0.18f)) },
            new CombineInstance { mesh = cylinder, transform = Matrix4x4.TRS(new Vector3(0f, 0.3f, 0f), Quaternion.identity, new Vector3(0.07f, 0.05f, 0.07f)) },
            new CombineInstance { mesh = cylinder, transform = Matrix4x4.TRS(new Vector3(0f, 0.36f, 0f), Quaternion.identity, new Vector3(0.09f, 0.015f, 0.09f)) },
        }, true, true);
        mesh.RecalculateBounds();
        return SaveMeshAsset("Maze_Jar", mesh);
    }

    // JobExperience/MazeGlow 재질 (조명·안개 없음). additive = 더하기, cullOff = 양면.
    private static Material MazeGlowMat(string name, Color color, bool additive, bool cullOff)
    {
        var path = $"{MaterialFolder}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("JobExperience/MazeGlow"));
            AssetDatabase.CreateAsset(material, path);
        }

        material.SetColor("_BaseColor", color);
        material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
        material.SetFloat("_Cull", (float)(cullOff ? UnityEngine.Rendering.CullMode.Off : UnityEngine.Rendering.CullMode.Back));
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssetIfDirty(material);
        return material;
    }

    // 미로 어둠 속 하늘: 노출 0 Procedural = 검정 (null 스카이박스는 URP에서 하얗게 보임)
    private static Material MazeDarkSky()
    {
        var path = $"{MaterialFolder}/Maze_DarkSky.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Skybox/Procedural"));
            material.SetFloat("_Exposure", 0f);
            material.SetFloat("_SunSize", 0f);
            AssetDatabase.CreateAsset(material, path);
        }

        return material;
    }

    private static void RoomWall(Transform parent, string name, Vector3 a, Vector3 b, Material material)
    {
        var size = Mathf.Approximately(a.z, b.z)
            ? new Vector3(Mathf.Abs(b.x - a.x) + MazeGrid.WallThickness, MazeRoomWallHeight, MazeGrid.WallThickness)
            : new Vector3(MazeGrid.WallThickness, MazeRoomWallHeight, Mathf.Abs(b.z - a.z) + MazeGrid.WallThickness);
        Block(parent, name, (a + b) / 2f + Vector3.up * (MazeRoomWallHeight / 2f), size, material);
    }

    // 귀신 (지시서 054): 캐릭터 모델 + 셰이더 JobExperience/MazeGhost(불투명·윤곽이 흩어짐). AvatarBody·AvatarAnimator로 걷는다.
    // 그림자 = 어두운 몸 + 흐린 눈(얼굴 없음), 키 1.1배 / 경비 = 회색 제복 + 모자 + 회색 손전등 원뿔, 키 1.35배 / 마네킹 = 매끈한 밝은 회색, 얼굴 없음, 키 1.1배.
    private static void BuildMazeGhost(Transform room, MazeGhost.Kind kind)
    {
        var root = new GameObject($"Ghost_{kind}").transform;
        root.SetParent(room, false);
        root.position = MazeGrid.LocalCenter(MazeGrid.Exit);
        root.gameObject.AddComponent<Unity.Netcode.NetworkObject>();
        var sync = root.gameObject.AddComponent<Unity.Netcode.Components.NetworkTransform>();
        sync.SyncRotAngleX = false;
        sync.SyncRotAngleZ = false;
        sync.SyncScaleX = sync.SyncScaleY = sync.SyncScaleZ = false;

        var headHeight = kind == MazeGhost.Kind.Guard ? 1.75f : 1.43f; // 플레이어 눈높이 1.3 m × 1.35 / 1.1
        var head = new GameObject("Head").transform;
        head.SetParent(root, false);
        head.localPosition = Vector3.up * headHeight;
        var feet = new GameObject("Feet").transform;
        feet.SetParent(root, false);
        var left = new GameObject("LeftHand").transform;
        left.SetParent(root, false);
        left.localPosition = head.localPosition; // 머리와 같으면 내린 팔
        var right = new GameObject("RightHand").transform;
        right.SetParent(root, false);
        right.localPosition = head.localPosition;
        var avatar = CharacterSetupBuilder.CreateAvatar(root, head);
        var body = new SerializedObject(avatar.GetComponent<AvatarBody>());
        body.FindProperty("_feetTarget").objectReferenceValue = feet;
        body.ApplyModifiedPropertiesWithoutUndo();
        avatar.gameObject.AddComponent<AvatarAnimator>().SetTargets(head, left, right, feet);

        var material = kind switch
        {
            MazeGhost.Kind.Guard => MazeGhostMat("Maze_GhostGuard", new Color(0.11f, 0.12f, 0.14f), new Color(0.42f, 0.45f, 0.5f), 3f, 0.25f, 0.4f),
            MazeGhost.Kind.Mannequin => MazeGhostMat("Maze_GhostMannequin", new Color(0.5f, 0.49f, 0.47f), new Color(0.85f, 0.85f, 0.82f), 4f, 0f, 0.8f),
            _ => MazeGhostMat("Maze_GhostShadow", new Color(0.025f, 0.025f, 0.04f), new Color(0.5f, 0.56f, 0.7f), 2.2f, 0.6f, 0.15f),
        };
        foreach (var r in avatar.GetComponentsInChildren<Renderer>(true))
        {
            r.sharedMaterials = Enumerable.Repeat(material, r.sharedMaterials.Length).ToArray();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        var headBone = Wonju.CharacterShared.CharacterContract.FindBone(avatar, "Head");
        var headParent = headBone != null ? headBone : avatar;
        var face = (headBone != null ? headBone.position : avatar.position + Vector3.up * 0.7f) + root.forward * 0.17f + Vector3.up * 0.06f;
        var scale = Mathf.Max(0.01f, headParent.lossyScale.x);
        if (kind == MazeGhost.Kind.Shadow)
        {
            // 흐린 빈 눈 두 개 (표정 없음)
            var eyeMaterial = GetOrCreateUnlitMaterial("Maze_GhostEye");
            eyeMaterial.SetColor("_BaseColor", new Color(0.62f, 0.68f, 0.75f));
            EditorUtility.SetDirty(eyeMaterial);
            foreach (var side in new[] { -1f, 1f })
            {
                var eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                eye.name = side < 0 ? "Eye_L" : "Eye_R";
                Object.DestroyImmediate(eye.GetComponent<Collider>());
                eye.transform.SetParent(headParent, true);
                eye.transform.position = face + root.right * (0.055f * side);
                eye.transform.localScale = Vector3.one * 0.03f / scale;
                var eyeRenderer = eye.GetComponent<Renderer>();
                eyeRenderer.sharedMaterial = eyeMaterial;
                eyeRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
        else if (kind == MazeGhost.Kind.Guard)
        {
            // 경비 모자 (챙 + 윗부분): 머리가 큰 모델이라 몸 렌더러 경계 맨 위에 얹는다
            var bounds = new Bounds(avatar.position, Vector3.zero);
            foreach (var r in avatar.GetComponentsInChildren<Renderer>(true)) bounds.Encapsulate(r.bounds);
            // 스킨 메시 경계가 실제 머리보다 조금 크다 (Play 캡처로 맞춘 값)
            var top = new Vector3(avatar.position.x, bounds.max.y - 0.08f, avatar.position.z);
            var width = bounds.size.x * 0.4f;
            foreach (var (name, offset, size) in new[] { ("Cap", Vector3.zero, new Vector3(width, 0.12f, width)), ("Brim", root.forward * (width * 0.55f) - Vector3.up * 0.05f, new Vector3(width, 0.025f, width * 0.5f)) })
            {
                var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
                part.name = name;
                Object.DestroyImmediate(part.GetComponent<Collider>());
                part.transform.SetParent(headParent, true);
                part.transform.position = top + offset;
                part.transform.rotation = root.rotation;
                part.transform.localScale = size / scale;
                var partRenderer = part.GetComponent<Renderer>();
                partRenderer.sharedMaterial = material;
                partRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        var ghost = new SerializedObject(root.gameObject.AddComponent<MazeGhost>());
        ghost.FindProperty("_kind").enumValueIndex = (int)kind;
        ghost.FindProperty("_leftHand").objectReferenceValue = left;
        ghost.FindProperty("_rightHand").objectReferenceValue = right;
        if (kind == MazeGhost.Kind.Guard)
            ghost.FindProperty("_beamMaterial").objectReferenceValue = MazeGlowMat("Maze_GuardBeam", new Color(0.62f, 0.68f, 0.8f, 0.09f), true, true);
        ghost.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Material MazeGhostMat(string name, Color body, Color rim, float power, float dissolve, float lit)
    {
        var path = $"{MaterialFolder}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("JobExperience/MazeGhost"));
            AssetDatabase.CreateAsset(material, path);
        }

        material.SetColor("_BaseColor", body);
        material.SetColor("_RimColor", rim);
        material.SetFloat("_RimPower", power);
        material.SetFloat("_Dissolve", dissolve);
        material.SetFloat("_Lit", lit);
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssetIfDirty(material);
        return material;
    }

    // 광장 쪽 미로 입구 (아레나 입구 북쪽): 아치 + 물감 막 포털 + 뒤 벽 + 무서움 주의 안내
    private static void BuildMazeGate(Transform parent)
    {
        var gate = new GameObject("MazeGate").transform;
        gate.SetParent(parent, false);
        var z = WorldLayout.MazeGatePoint.z;
        Portal(gate, "Portal_ToMaze", new Vector3(-22f, 0f, z), 90f, -1f, WorldLayout.MazeHallPoint, WorldLayout.MazeHallYaw, "공포 미로");
        Block(gate, "Gate_Back", new Vector3(-24.4f, 2.1f, z), new Vector3(0.4f, 4.2f, 7.6f), Mat("World_LobbyWall", new Color(0.55f, 0.65f, 0.8f)));
        Sign(gate, "Sign_MazeWarning", new Vector3(-19.6f, 1.7f, z + 3.6f), new Vector3(1f, 0f, -0.6f).normalized, 2.6f, 1.5f, "무서움 주의!",
            "어두워요\n무서우면 설정(☰)에서\n광장으로", 170, 100);
    }

    // 설정 창 "광장으로" 버튼 (지시서 025, 모든 구역)
    private static Button PlazaButton(RectTransform panel) =>
        SettingsButton(panel, "PlazaButton", "광장으로", 28, new Vector2(0.05f, 0.04f), new Vector2(0.31f, 0.2f));

    // 미로 안개(Exp²) 셰이더 변형이 빌드에서 빠지지 않게 한다 (씬에 안개가 없으면 자동 제거가 지운다)
    private static void KeepExp2FogVariants()
    {
        var settings = new SerializedObject(UnityEngine.Rendering.GraphicsSettings.GetGraphicsSettings());
        settings.FindProperty("m_FogStripping").intValue = 1; // 직접 고르기
        settings.FindProperty("m_FogKeepLinear").boolValue = false;
        settings.FindProperty("m_FogKeepExp").boolValue = false;
        settings.FindProperty("m_FogKeepExp2").boolValue = true;
        settings.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();
    }

    /// <summary>
    /// 지금 World 씬에 공포 미로만 더한다 (지시서 025, 월드 전체를 다시 짓지 않음): 미로 방·광장 입구를 다시 만들고,
    /// 설정 창에 "광장으로" 버튼을 넣고, 구역 4개를 다시 정하고, 안개 셰이더 변형을 남긴 뒤 저장한다. 여러 번 불러도 같다.
    /// </summary>
    public static void ApplyMazeRoom()
    {
        var scene = EditorSceneManager.GetActiveScene();
        _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        _uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        var environment = FindRoot("Environment")?.transform;
        var arenaRoom = FindRoot("ArenaRoom")?.transform;
        var raceRoom = FindRoot("RaceRoom")?.transform;
        var zones = Object.FindAnyObjectByType<WorldZones>();
        var menu = Object.FindAnyObjectByType<SettingsMenu>(FindObjectsInactive.Include);
        if (environment == null || arenaRoom == null || raceRoom == null || zones == null || menu == null)
        {
            Debug.LogError("[WorldBuilder] World 씬(Environment·ArenaRoom·RaceRoom·WorldZones·SettingsMenu)이 열려 있지 않습니다.");
            return;
        }

        var oldRoom = FindRoot("MazeRoom");
        if (oldRoom != null) Object.DestroyImmediate(oldRoom);
        var oldGate = environment.Find("MazeGate");
        if (oldGate != null) Object.DestroyImmediate(oldGate.gameObject);

        var mazeRoom = BuildMazeRoom();
        BuildMazeGate(environment);
        var westSign = environment.Find("CentralPlaza/Sign_ToArena/Title");
        if (westSign != null) westSign.GetComponent<Text>().text = PlazaWestSign;

        var menuSo = new SerializedObject(menu);
        if (menuSo.FindProperty("_plazaButton").objectReferenceValue == null)
        {
            var panel = (GameObject)menuSo.FindProperty("_panel").objectReferenceValue;
            menuSo.FindProperty("_plazaButton").objectReferenceValue = PlazaButton((RectTransform)panel.transform);
            menuSo.ApplyModifiedPropertiesWithoutUndo();
        }

        var so = new SerializedObject(zones);
        SetRoomZones(so, environment, arenaRoom, raceRoom, mazeRoom);
        so.ApplyModifiedPropertiesWithoutUndo();
        KeepExp2FogVariants();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[WorldBuilder] 공포 미로 적용 (미로 방, 광장 입구, 설정 창 광장 버튼, 구역 4개, 안개 변형)");
    }

    // 광장 쪽 아레나 입구 (예전 로비 자리): 아치 + 물감 막 포털 + 점수판 사본. 로비 바깥 무기 거치대·허수아비는 BuildArenaLobbyDecor가 그대로 둔다.
    private static void BuildArenaGate(Transform parent)
    {
        var gate = new GameObject("ArenaGate").transform;
        gate.SetParent(parent, false);
        Portal(gate, "Portal_ToArena", new Vector3(-22f, 0f, 0f), 90f, -1f, WorldLayout.ArenaHallPoint, WorldLayout.ArenaHallYaw, "물감총 경기장");

        // 문 뒤 벽 (포털을 지나쳐 걸어가지 않게)
        Block(gate, "Gate_Back", new Vector3(-24.4f, 2.1f, 0f), new Vector3(0.4f, 4.2f, 7.6f), Mat("World_LobbyWall", new Color(0.55f, 0.65f, 0.8f)));

        // 점수판 사본 (광장에서 다가오는 사람이 경기 상황을 본다)
        var board = Sign(gate, "Scoreboard", new Vector3(-19.6f, 1.9f, 3.4f), new Vector3(1f, 0f, -0.6f).normalized, 3f, 2f, "물감총 경기 현황", "-", 120);
        board.alignment = TextAnchor.UpperLeft;
        board.fontSize = 120;
        board.supportRichText = true;
        board.resizeTextForBestFit = true;
        board.resizeTextMinSize = 50;
        board.resizeTextMaxSize = 120;
        var boardSo = new SerializedObject(board.gameObject.AddComponent<PaintScoreboard>());
        boardSo.FindProperty("_text").objectReferenceValue = board;
        boardSo.ApplyModifiedPropertiesWithoutUndo();
    }

    // 포털: 아치(Daniel) + 물감 막 + 위 안내판 + ZonePortal. inward = 들어가는 방향 x 부호 (−1 = 서쪽으로 들어감).
    private static void Portal(Transform parent, string name, Vector3 archPosition, float archYaw, float inward, Vector3 destination, float destinationYaw, string title)
    {
        Prop(parent, $"{ArmoryRoot}/Decorative Props/Entrance Arch/EntranceArch", archPosition, archYaw);
        Decor(parent, $"{name}_Curtain", archPosition + new Vector3(inward * 0.3f, 1.9f, 0f), new Vector3(0.04f, 3.8f, 5.2f), // 아치 안쪽 (기둥 사이 약 5.4 m, 들보 아래 약 4 m)
            GlassMat("World_PortalCurtain", new Color(0.95f, 0.4f, 0.85f, 0.55f)));
        Sign(parent, $"{name}_Sign", archPosition + new Vector3(-inward * ArchSignOut, ArchSignY, 0f), new Vector3(-inward, 0f, 0f), 3.6f, 0.8f, title, null, 240); // 아치 들보 앞

        var portal = new GameObject(name);
        portal.transform.SetParent(parent, false);
        portal.transform.position = archPosition + new Vector3(inward * 1.0f, 0f, 0f);
        var so = new SerializedObject(portal.AddComponent<ZonePortal>());
        so.FindProperty("_size").vector3Value = new Vector3(1.6f, 3f, 5.4f);
        so.FindProperty("_destination").vector3Value = destination;
        so.FindProperty("_destinationYaw").floatValue = destinationYaw;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // 구역별 렌더: 0 = 광장(기본), 1 = 경기장 방, 2 = 장애물 레이스 방, 3 = 공포 미로. 포털 이동용 눈앞 검은 판도 여기서 만든다.
    private static void SetupZones(Transform environment, Transform arenaRoom, Transform raceRoom, Transform mazeRoom)
    {
        var go = new GameObject("WorldZones");
        var zones = go.AddComponent<WorldZones>();
        var so = new SerializedObject(zones);
        SetRoomZones(so, environment, arenaRoom, raceRoom, mazeRoom);

        var rig = Object.FindAnyObjectByType<OVRCameraRig>(FindObjectsInactive.Include);
        if (rig != null)
        {
            so.FindProperty("_fadeQuad").objectReferenceValue = TitleSceneBuilder.BuildFade(rig, "ZoneFade");
        }
        else
        {
            Debug.LogWarning("[WorldBuilder] OVRCameraRig가 없어 포털 페이드 판을 만들지 못했습니다.");
        }

        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // mazeRoom이 없으면 씬에 있는 MazeRoom을 쓴다 (ApplyRaceRoom이 미로 구역을 지우지 않게)
    private static void SetRoomZones(SerializedObject so, Transform environment, Transform arenaRoom, Transform raceRoom, Transform mazeRoom = null)
    {
        if (mazeRoom == null) mazeRoom = FindRoot("MazeRoom")?.transform;
        var list = so.FindProperty("_zones");
        list.arraySize = mazeRoom != null ? 4 : 3;
        SetZone(list.GetArrayElementAtIndex(0), "광장", new Bounds(), HubRoots(environment), false);
        // 방 둘레 + 관전석 높이 + 여유 (떨어지는 중에도 방으로 본다)
        var roomBounds = new Bounds(RoomCenter + WorldLayout.ArenaShift + new Vector3(0f, 10f, 0f), new Vector3(RoomMaxX - RoomMinX + 20f, 60f, RoomHalfZ * 2f + 20f));
        SetZone(list.GetArrayElementAtIndex(1), "물감총 경기장", roomBounds, new[] { arenaRoom }, true, ZoneKind.Arena);
        SetZone(list.GetArrayElementAtIndex(2), "장애물 레이스", RaceZoneBounds, new[] { raceRoom }, false, ZoneKind.Race);
        if (mazeRoom != null)
        {
            SetZone(list.GetArrayElementAtIndex(3), "공포 미로", MazeZoneBounds, new[] { mazeRoom }, false, ZoneKind.Maze);
        }
    }

    private static void SetZone(SerializedProperty zone, string name, Bounds area, Transform[] roots, bool dynamic, ZoneKind kind = ZoneKind.Plaza)
    {
        zone.FindPropertyRelative("Name").stringValue = name;
        zone.FindPropertyRelative("Kind").enumValueIndex = (int)kind;
        zone.FindPropertyRelative("Area").boundsValue = area;
        var rootList = zone.FindPropertyRelative("Roots");
        rootList.arraySize = roots.Length;
        for (var i = 0; i < roots.Length; i++)
        {
            rootList.GetArrayElementAtIndex(i).objectReferenceValue = roots[i];
        }

        zone.FindPropertyRelative("Dynamic").boolValue = dynamic;
    }

    // 아레나 앞 로비 (x -24.5~-16, 남북 벽, 서쪽은 아레나 문): 물감 색 고르기 판 + 규칙 안내
    private static void BuildPaintLobby(Transform parent)
    {
        var lobby = new GameObject("PaintLobby").transform;
        lobby.SetParent(parent, false);
        const float x0 = -24.5f, x1 = -16f, halfZ = 5f, wallHeight = 2.5f;
        var wall = Mat("World_LobbyWall", new Color(0.55f, 0.65f, 0.8f));
        var floor = Mat("World_LobbyFloor", new Color(0.82f, 0.8f, 0.75f));
        var midX = (x0 + x1) / 2f;
        Decor(lobby, "Floor", new Vector3(midX, 0.005f, 0f), new Vector3(x1 - x0, 0.02f, halfZ * 2f), floor);
        Block(lobby, "Wall_N", new Vector3(midX, wallHeight / 2f, halfZ), new Vector3(x1 - x0, wallHeight, 0.3f), wall);
        Block(lobby, "Wall_S", new Vector3(midX, wallHeight / 2f, -halfZ), new Vector3(x1 - x0, wallHeight, 0.3f), wall);

        Sign(lobby, "Sign_Rules", new Vector3(midX, 1.5f, -halfZ + 0.2f), Vector3.forward, 2.6f, 1.6f, "물감총 규칙",
            "· 바닥과 벽을 내 색으로 칠하면 점수(%)가 올라요\n· 맞으면 HP가 줄고 0이 되면 다운 → 위 관전석에서 준비하고 부활\n· 잉크가 떨어지면 잠깐 쉬거나 잉크 통을 주워요\n· 내 색 바닥 위에서는 잉크가 2배 빨리 차요\n· 칠해서 필살기를 채우고 A/X (PC: G)로 쓰세요\n· 무기는 맞은편 판에서 6가지 중 골라요\n· 사람 얼굴은 겨누지 않기로 약속!", 44);

        // 색 고르기 판 (북쪽 벽 안쪽 왼쪽, 2.4 × 1.6 m, 8 × 2 버튼)
        var palette = ChoicePanel(lobby, "PaintColorPanel", new Vector3(-22.4f, 1.5f, halfZ - 0.3f), 2.4f, 1.6f, "물감 색 고르기",
            new Vector2(255f, 470f), 8, 52, TextAnchor.MiddleCenter, out var paletteGrid, out var paletteButton, out var paletteStatus);
        var paletteSo = new SerializedObject(palette.AddComponent<PaintLobbyPanel>());
        paletteSo.FindProperty("_grid").objectReferenceValue = paletteGrid;
        paletteSo.FindProperty("_buttonTemplate").objectReferenceValue = paletteButton;
        paletteSo.FindProperty("_statusText").objectReferenceValue = paletteStatus;
        paletteSo.ApplyModifiedPropertiesWithoutUndo();

        // 무기 거치대 판 (북쪽 벽 안쪽 오른쪽, 2.8 × 1.8 m, 3 × 2 버튼, 버튼 앞에 무기 모양이 돈다)
        var weapons = ChoicePanel(lobby, "PaintWeaponPanel", new Vector3(-18.3f, 1.5f, halfZ - 0.3f), 2.8f, 1.8f, "무기 고르기",
            new Vector2(860f, 540f), 3, 60, TextAnchor.LowerCenter, out var weaponGrid, out var weaponButton, out var weaponStatus);
        var weaponSo = new SerializedObject(weapons.AddComponent<PaintWeaponPanel>());
        weaponSo.FindProperty("_grid").objectReferenceValue = weaponGrid;
        weaponSo.FindProperty("_buttonTemplate").objectReferenceValue = weaponButton;
        weaponSo.FindProperty("_statusText").objectReferenceValue = weaponStatus;
        weaponSo.ApplyModifiedPropertiesWithoutUndo();
    }

    // 로비 선택 판: 제목 + 상태 글 + 버튼 격자(템플릿 하나, 실행할 때 복제). VR 레이로 누른다.
    // 설정 창 (왼손 메뉴 버튼으로 눈앞에 연다): 왼손잡이 버튼 + 설명 + 닫기. 판은 처음엔 꺼져 있다.
    private static void BuildSettingsMenu()
    {
        var root = new GameObject("SettingsMenu");
        var description = Sign(root.transform, "SettingsPanel", Vector3.zero, Vector3.back, 0.8f, 0.6f, "설정", "-", 56);
        var canvasGo = description.canvas.gameObject;
        canvasGo.GetComponent<Canvas>().sortingOrder = 50;
        canvasGo.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;
        canvasGo.AddComponent<GraphicRaycaster>();
        var rect = (RectTransform)canvasGo.transform;
        rect.Find("Title").GetComponent<Text>().rectTransform.anchorMin = new Vector2(0f, 0.8f);
        description.rectTransform.anchorMin = new Vector2(0f, 0.22f);
        description.rectTransform.anchorMax = new Vector2(1f, 0.5f);
        description.fontSize = 28;
        description.alignment = TextAnchor.MiddleCenter;

        var toggle = SettingsButton(rect, "LeftHandedButton", "왼손잡이: 꺼짐", 34, new Vector2(0.05f, 0.52f), new Vector2(0.49f, 0.78f));
        var vignette = SettingsButton(rect, "VignetteButton", "멀미 방지: 중", 34, new Vector2(0.51f, 0.52f), new Vector2(0.95f, 0.78f));
        var close = SettingsButton(rect, "CloseButton", "닫기", 32, new Vector2(0.35f, 0.04f), new Vector2(0.65f, 0.2f));
        var debug = SettingsButton(rect, "DebugButton", "디버그", 28, new Vector2(0.70f, 0.04f), new Vector2(0.95f, 0.2f));
        var plaza = PlazaButton(rect);

        var info = Sign(root.transform, "DebugPanelVr", new Vector3(0.85f, 0f, 0f), Vector3.back, 0.9f, 0.7f, "디버그", "-", 36);
        var debugGo = info.canvas.gameObject;
        debugGo.GetComponent<Canvas>().sortingOrder = 51;
        debugGo.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;
        debugGo.AddComponent<GraphicRaycaster>();
        var debugRect = (RectTransform)debugGo.transform;
        debugRect.Find("Title").GetComponent<Text>().rectTransform.anchorMin = new Vector2(0f, 0.92f);
        Pad(debugRect.Find("Title").GetComponent<Text>().rectTransform, 6f);
        info.rectTransform.anchorMin = new Vector2(0.03f, 0.02f);
        info.rectTransform.anchorMax = new Vector2(0.97f, 0.46f);
        Pad(info.rectTransform, 6f);
        info.fontSize = 18;
        info.supportRichText = true;
        info.alignment = TextAnchor.UpperLeft;
        info.horizontalOverflow = HorizontalWrapMode.Wrap;
        var debugSo = new SerializedObject(root.AddComponent<JobExperienceWorld.DebugTools.DebugVrPanel>());
        debugSo.FindProperty("_panel").objectReferenceValue = debugGo;
        debugSo.FindProperty("_info").objectReferenceValue = info;
        var teleports = JobExperienceWorld.DebugTools.DebugTeleports.All;
        debugSo.FindProperty("_teleportButtons").arraySize = teleports.Length;
        var fields = new[] { "_flyButton", "_speedButton", "_godButton", "_inkButton", "_downButton", "_respawnButton", "_wristButton" };
        var labels = new[] { "날기", "속도 ×1", "무적", "무한 잉크", "스스로 다운", "즉시 부활", "손목 성능" };
        for (var i = 0; i < teleports.Length + fields.Length; i++)
        {
            var column = i % 4;
            var row = i / 4;
            var min = new Vector2(0.02f + column * 0.245f, 0.84f - row * 0.075f);
            var button = SettingsButton(debugRect, $"Debug_{i}", i < teleports.Length ? teleports[i].Name : labels[i - teleports.Length], 22, min, min + new Vector2(0.23f, 0.065f));
            if (i < teleports.Length) debugSo.FindProperty("_teleportButtons").GetArrayElementAtIndex(i).objectReferenceValue = button;
            else debugSo.FindProperty(fields[i - teleports.Length]).objectReferenceValue = button;
        }
        debugSo.ApplyModifiedPropertiesWithoutUndo();

        var so = new SerializedObject(root.AddComponent<SettingsMenu>());
        so.FindProperty("_panel").objectReferenceValue = canvasGo;
        so.FindProperty("_leftHandedButton").objectReferenceValue = toggle;
        so.FindProperty("_leftHandedLabel").objectReferenceValue = toggle.GetComponentInChildren<Text>();
        so.FindProperty("_vignetteButton").objectReferenceValue = vignette;
        so.FindProperty("_vignetteLabel").objectReferenceValue = vignette.GetComponentInChildren<Text>();
        so.FindProperty("_description").objectReferenceValue = description;
        so.FindProperty("_closeButton").objectReferenceValue = close;
        so.FindProperty("_debugButton").objectReferenceValue = debug;
        so.FindProperty("_plazaButton").objectReferenceValue = plaza;
        so.FindProperty("_debugPanel").objectReferenceValue = debugGo;
        so.ApplyModifiedPropertiesWithoutUndo();

        try
        {
            QuickActionsAPI.AddRayCanvasInteraction(canvasGo);
            QuickActionsAPI.AddRayCanvasInteraction(debugGo);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[WorldBuilder] 설정 창 Ray Canvas 추가 실패: {e.Message}");
        }
        debugGo.SetActive(false);
    }

    private static Button SettingsButton(RectTransform parent, string name, string label, int size, Vector2 min, Vector2 max)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = _uiSprite;
        image.type = Image.Type.Sliced;
        image.color = new Color(0.25f, 0.45f, 0.8f);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        var text = CreateText(rect, "Label", label, size, FontStyle.Bold);
        Stretch(text.rectTransform);
        text.alignment = TextAnchor.MiddleCenter;
        return button;
    }

    private static GameObject ChoicePanel(Transform parent, string name, Vector3 position, float width, float height, string title,
        Vector2 cellSize, int columns, int labelSize, TextAnchor labelAlignment, out RectTransform grid, out Button button, out Text status)
    {
        status = Sign(parent, name, position, Vector3.back, width, height, title, "-", 64);
        var canvasGo = status.canvas.gameObject;
        canvasGo.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;
        canvasGo.AddComponent<GraphicRaycaster>();
        var rect = (RectTransform)canvasGo.transform;
        var titleRect = rect.Find("Title").GetComponent<Text>().rectTransform;
        titleRect.anchorMin = new Vector2(0f, 0.86f);
        status.rectTransform.anchorMin = new Vector2(0f, 0.68f);
        status.rectTransform.anchorMax = new Vector2(1f, 0.86f);
        status.supportRichText = true;
        status.fontSize = 56;
        status.alignment = TextAnchor.MiddleCenter;

        grid = new GameObject("Grid", typeof(RectTransform)).GetComponent<RectTransform>();
        grid.SetParent(rect, false);
        grid.anchorMin = new Vector2(0f, 0f);
        grid.anchorMax = new Vector2(1f, 0.68f);
        Pad(grid, 40f);
        var layout = grid.gameObject.AddComponent<GridLayoutGroup>();
        layout.cellSize = cellSize;
        layout.spacing = new Vector2(30f, 30f);
        layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        layout.constraintCount = columns;
        layout.childAlignment = TextAnchor.MiddleCenter;

        var template = new GameObject("ButtonTemplate", typeof(RectTransform)).GetComponent<RectTransform>();
        template.SetParent(grid, false);
        var image = template.gameObject.AddComponent<Image>();
        image.sprite = _uiSprite;
        image.type = Image.Type.Sliced;
        button = template.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        var label = CreateText(template, "Label", "-", labelSize, FontStyle.Normal);
        Stretch(label.rectTransform);
        Pad(label.rectTransform, 20f);
        label.alignment = labelAlignment;
        label.supportRichText = true;
        template.gameObject.SetActive(false);

        try
        {
            QuickActionsAPI.AddRayCanvasInteraction(canvasGo);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[WorldBuilder] {name} Ray Canvas 추가 실패: {e.Message}");
        }

        return canvasGo;
    }

    // 에셋으로 만들어 두어야 그 셰이더가 빌드에 포함된다 (런타임 Shader.Find는 빌드에서 못 찾을 수 있음)
    private static Material GetOrCreateShaderMaterial(string name, string shaderName)
    {
        var path = $"{MaterialFolder}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find(shaderName));
            AssetDatabase.CreateAsset(material, path);
        }

        return material;
    }

    // URP Unlit 불투명 (흰색, 런타임에 색만 바꿔 쓴다)
    private static Material GetOrCreateUnlitMaterial(string name)
    {
        var path = $"{MaterialFolder}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            material.SetColor("_BaseColor", Color.white);
            AssetDatabase.CreateAsset(material, path);
        }

        return material;
    }

    private static void BuildFountain(Transform parent, Vector3 center, Material stone)
    {
        var root = new GameObject("Fountain").transform;
        root.SetParent(parent, false);
        root.position = center;
        var cap = Mat("World_FountainCap", new Color(0.94f, 0.91f, 0.84f));
        for (var i = 0; i < 12; i++)
        {
            var angle = i * 30f * Mathf.Deg2Rad;
            var outward = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            var rim = Block(root, $"Fountain_Rim_{i}", center + outward * 1.6f + Vector3.up * 0.275f,
                new Vector3(0.9f, 0.55f, 0.28f), stone);
            rim.transform.rotation = Quaternion.Euler(0f, i * 30f, 0f);
            var coping = Decor(root, $"Fountain_Cap_{i}", center + outward * 1.6f + Vector3.up * 0.575f,
                new Vector3(0.9f, 0.05f, 0.28f), cap);
            coping.transform.rotation = rim.transform.rotation;
        }
        Prim(root, "Fountain_Floor", PrimitiveType.Cylinder, center + Vector3.up * 0.05f, new Vector3(3.05f, 0.025f, 3.05f), stone, false);
        Prim(root, "Fountain_Column", PrimitiveType.Cylinder, center + Vector3.up * 0.55f, new Vector3(0.45f, 0.55f, 0.45f), stone, true);
        Prim(root, "Fountain_MiddleBowl", PrimitiveType.Cylinder, center + Vector3.up * 1.075f, new Vector3(1.5f, 0.075f, 1.5f), cap, false);
        Prim(root, "Fountain_UpperStem", PrimitiveType.Cylinder, center + Vector3.up * 1.42f, new Vector3(0.28f, 0.27f, 0.28f), stone, false);
        Prim(root, "Fountain_UpperBowl", PrimitiveType.Cylinder, center + Vector3.up * 1.69f, new Vector3(0.8f, 0.06f, 0.8f), cap, false);
        Prim(root, "Fountain_Bud", PrimitiveType.Sphere, center + Vector3.up * 1.88f, Vector3.one * 0.22f, cap, false);

        var surface = GetOrCreateShaderMaterial("World_FountainSurface", "JobExperience/FountainWater");
        var flowing = GetOrCreateShaderMaterial("World_FountainFall", "JobExperience/FountainWater");
        surface.SetFloat("_Mode", 0f);
        surface.SetFloat("_Alpha", 0.72f);
        flowing.SetFloat("_Mode", 1f);
        flowing.SetFloat("_Alpha", 0.65f);
        flowing.SetFloat("_FlowSpeed", 1.2f);
        EditorUtility.SetDirty(surface);
        EditorUtility.SetDirty(flowing);
        FountainMesh(root, "Fountain_SurfaceLower", FountainDisc(1.5f), 0.42f, surface);
        FountainMesh(root, "Fountain_SurfaceMiddle", FountainDisc(0.68f), 1.17f, surface);
        FountainMesh(root, "Fountain_SurfaceUpper", FountainDisc(0.34f), 1.77f, surface);
        FountainMesh(root, "Fountain_CurtainLower", FountainFlowMesh(0.77f, 0.89f, 1.15f, 0.42f, 32, 6), 0f, flowing);
        FountainMesh(root, "Fountain_CurtainUpper", FountainFlowMesh(0.42f, 0.54f, 1.75f, 1.17f, 32, 6), 0f, flowing);
        FountainMesh(root, "Fountain_Jet", FountainFlowMesh(0.05f, 0f, 1.99f, 2.49f, 12, 1), 0f, flowing);

        var spray = GetOrCreateShaderMaterial("World_FountainSpray", "Universal Render Pipeline/Particles/Unlit");
        spray.SetFloat("_Surface", 1f);
        spray.SetFloat("_Blend", 0f);
        spray.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        spray.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        spray.SetFloat("_ZWrite", 0f);
        spray.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
        spray.SetColor("_BaseColor", Color.white);
        spray.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        spray.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        spray.SetOverrideTag("RenderType", "Transparent");
        spray.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        EditorUtility.SetDirty(spray);
        FountainParticles(root, "Fountain_Spray", 2.49f, 60, 40f, 0.9f, 2f, 0.02f, true, spray);
        FountainParticles(root, "Fountain_Splash", 0.44f, 40, 40f, 0.5f, 0.6f, 0.89f, false, spray);
        for (var i = 0; i < 4; i++)
        {
            var angle = i * Mathf.PI * 0.5f;
            var rock = Prop(root, $"{RpgRoot}/Nature/Rocks/rpgpp_lt_{(i % 2 == 0 ? "rocks_tiny_01" : "rock_small_01")}",
                center + new Vector3(Mathf.Cos(angle), 0.075f, Mathf.Sin(angle)) * 0.9f, i * 75f, 0.22f, false);
            if (rock != null)
            {
                rock.name = $"Fountain_Rock_{i}";
            }
        }
        for (var i = 0; i < 6; i++)
        {
            var angle = i * Mathf.PI / 3f;
            var flower = Prop(root, $"{RpgRoot}/Nature/Vegetation/Flowers/rpgpp_lt_flower_0{1 + i % 3}",
                center + new Vector3(Mathf.Cos(angle) * 2f, 0f, Mathf.Sin(angle) * 2f), i * 60f, 0.55f, false);
            if (flower != null)
            {
                flower.name = $"Fountain_Flower_{i}";
            }
        }
    }

    private static Mesh FountainDisc(float radius)
    {
        const int segments = 32;
        var vertices = new Vector3[segments + 1];
        var uv = new Vector2[vertices.Length];
        var triangles = new int[segments * 3];
        uv[0] = Vector2.one * 0.5f;
        for (var i = 0; i < segments; i++)
        {
            var angle = i * Mathf.PI * 2f / segments;
            vertices[i + 1] = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            uv[i + 1] = new Vector2(vertices[i + 1].x, vertices[i + 1].z) / (radius * 2f) + Vector2.one * 0.5f;
            triangles[i * 3] = 0;
            triangles[i * 3 + 1] = (i + 1) % segments + 1;
            triangles[i * 3 + 2] = i + 1;
        }
        var mesh = new Mesh { vertices = vertices, uv = uv, triangles = triangles };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    // 열린 원뿔대 띠. UV.y는 시작 높이에서 0, 끝 높이에서 1 (커튼은 아래로, 물줄기는 위로).
    private static Mesh FountainFlowMesh(float startRadius, float endRadius, float startY, float endY, int around, int down)
    {
        var vertices = new Vector3[(around + 1) * (down + 1)];
        var uv = new Vector2[vertices.Length];
        var triangles = new int[around * down * 6];
        for (var row = 0; row <= down; row++)
        {
            var t = (float)row / down;
            var radius = Mathf.Lerp(startRadius, endRadius, t * t);
            for (var column = 0; column <= around; column++)
            {
                var angle = column * Mathf.PI * 2f / around;
                var index = row * (around + 1) + column;
                vertices[index] = new Vector3(Mathf.Cos(angle) * radius, Mathf.Lerp(startY, endY, t), Mathf.Sin(angle) * radius);
                uv[index] = new Vector2((float)column / around, t);
                if (row == down || column == around)
                {
                    continue;
                }
                var tri = (row * around + column) * 6;
                triangles[tri] = index;
                triangles[tri + 1] = index + 1;
                triangles[tri + 2] = index + around + 1;
                triangles[tri + 3] = index + 1;
                triangles[tri + 4] = index + around + 2;
                triangles[tri + 5] = index + around + 1;
            }
        }
        var mesh = new Mesh { vertices = vertices, uv = uv, triangles = triangles };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static void FountainMesh(Transform parent, string name, Mesh mesh, float height, Material material)
    {
        var saved = SaveMeshAsset(name, mesh);
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.up * height;
        go.GetComponent<MeshFilter>().sharedMesh = saved;
        var renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        GameObjectUtility.SetStaticEditorFlags(go, 0);
    }

    // Art/Meshes/{name}.asset에 저장 (이미 있으면 내용만 덮어써 GUID 유지). 저장된 메쉬를 돌려준다.
    private static Mesh SaveMeshAsset(string name, Mesh mesh)
    {
        const string folder = "Assets/_Project/Art/Meshes";
        if (!AssetDatabase.IsValidFolder(folder))
        {
            AssetDatabase.CreateFolder("Assets/_Project/Art", "Meshes");
        }
        var path = $"{folder}/{name}.asset";
        var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        mesh.name = name;
        if (saved == null)
        {
            AssetDatabase.CreateAsset(mesh, path);
            saved = mesh;
        }
        else
        {
            EditorUtility.CopySerialized(mesh, saved);
            EditorUtility.SetDirty(saved);
            Object.DestroyImmediate(mesh);
        }

        return saved;
    }

    private static void FountainParticles(Transform parent, string name, float height, int maximum, float rate,
        float lifetime, float speed, float radius, bool cone, Material material)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.up * height;
        go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        var particles = go.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = particles.main;
        main.loop = true;
        main.playOnAwake = true;
        main.maxParticles = maximum;
        main.startLifetime = lifetime;
        main.startSpeed = speed;
        main.gravityModifier = cone ? 1f : 0.3f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.07f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.72f, 0.9f, 1f, 0.7f), Color.white);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = particles.emission;
        emission.rateOverTime = rate;
        var shape = particles.shape;
        // Circle은 원 평면의 바깥 방향으로 방출한다. 각도 0인 원뿔의 가장자리에서 위로 튀기게 한다.
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = cone ? 15f : 0f;
        shape.radius = radius;
        shape.radiusThickness = cone ? 1f : 0f;
        var fade = particles.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.8f, 0.15f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;
        var collision = particles.collision;
        collision.enabled = false;
        var renderer = particles.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        GameObjectUtility.SetStaticEditorFlags(go, 0);
    }

    // ───────────────────────────── 남쪽 구역 ─────────────────────────────

    private static void BuildGallery(Transform parent)
    {
        var zone = new GameObject("Gallery").transform;
        zone.SetParent(parent, false);
        zone.position = new Vector3(0f, 0f, -40f);
        GroundRect(1, -9f, -49f, 9f, -31f);
        PathStrip(new Vector3(0f, 0f, -28f), new Vector3(0f, 0f, -31f), 3f);
        var stone = Mat("World_GalleryStone", new Color(0.75f, 0.72f, 0.68f));
        var trim = Mat("World_GalleryTrim", new Color(0.3f, 0.25f, 0.35f));
        var so = new SerializedObject(zone.gameObject.AddComponent<CharacterGallery>());
        var slots = so.FindProperty("_slots");
        slots.arraySize = 20;
        for (var side = 0; side < 2; side++)
        {
            var direction = side == 0 ? 1f : -1f;
            for (var row = 0; row < 5; row++)
            {
                for (var column = 0; column < 2; column++)
                {
                    var id = side * 10 + row * 2 + column + 1;
                    var top = column == 0 ? 0.5f : 0.8f;
                    var pos = new Vector3(-direction * (column == 0 ? 2.6f : 5.6f), top, -33.4f - row * 3.2f);
                    Prim(zone, $"Pedestal_{id}", PrimitiveType.Cylinder, pos - Vector3.up * (top / 2f), new Vector3(1.4f, top / 2f, 1.4f), stone, true);
                    Prim(zone, $"PedestalTrim_{id}", PrimitiveType.Cylinder, pos + Vector3.up * 0.015f, new Vector3(1.45f, 0.015f, 1.45f), trim, false);
                    var root = new GameObject($"Slot_{id}").transform;
                    root.SetParent(zone, false);
                    root.SetPositionAndRotation(pos + Vector3.up * 0.03f, Quaternion.LookRotation(Vector3.right * direction));
                    var head = new GameObject("Head").transform;
                    head.SetParent(root, false);
                    head.localPosition = Vector3.up * 1.3f;
                    var feet = new GameObject("Feet").transform;
                    feet.SetParent(root, false);
                    var left = new GameObject("LeftHand").transform;
                    left.SetParent(root, false);
                    left.localPosition = head.localPosition; // 머리와 같으면 HandTracked=false → 내린 팔.
                    var right = new GameObject("RightHand").transform;
                    right.SetParent(root, false);
                    right.localPosition = head.localPosition;
                    var avatar = CharacterSetupBuilder.CreateAvatar(root, head);
                    var appearance = root.gameObject.AddComponent<CharacterAppearance>();
                    CharacterSetupBuilder.ConfigureAppearance(appearance, avatar);
                    var body = new SerializedObject(avatar.GetComponent<AvatarBody>());
                    body.FindProperty("_feetTarget").objectReferenceValue = feet;
                    body.ApplyModifiedPropertiesWithoutUndo();
                    var animator = avatar.gameObject.AddComponent<AvatarAnimator>();
                    animator.SetTargets(head, left, right, feet);
                    animator.enabled = false;
                    appearance.SetVisualsHidden(true);
                    // 이름표는 캐릭터 숨김 처리에 포함되지 않도록 슬롯 바깥에 둔다.
                    var labelRoot = new GameObject($"Nameplate_{id}").transform;
                    labelRoot.SetParent(zone, false);
                    labelRoot.SetPositionAndRotation(pos + new Vector3(direction * 0.74f, -0.18f, 0f), Quaternion.LookRotation(Vector3.left * direction));
                    var label = SignText(labelRoot, Vector3.zero, 0.9f, 0.25f, $"{id}번", 36);
                    var slot = slots.GetArrayElementAtIndex(id - 1);
                    slot.FindPropertyRelative("id").intValue = id;
                    slot.FindPropertyRelative("appearance").objectReferenceValue = appearance;
                    slot.FindPropertyRelative("animator").objectReferenceValue = animator;
                    slot.FindPropertyRelative("label").objectReferenceValue = label;
                }
            }
            FenceAlong(zone, new Vector3(-direction * 7.8f, 0f, -48f), new Vector3(-direction * 7.8f, 0f, -32f), height: 0.8f);
            for (var i = 0; i < 4; i++)
            {
                Prop(zone, $"{RpgRoot}/Nature/Vegetation/Flowers/rpgpp_lt_flower_0{1 + i % 3}", new Vector3(-direction * 4.1f, 0f, -35f - i * 3.2f), i * 60f, 0.8f, false);
            }
            foreach (var z in new[] { -35f, -44.6f }) // 받침대 줄(3.2 m 간격) 사이 — 줄과 같은 z면 안쪽 받침대와 겹친다
            {
                Prop(zone, $"{ArmoryProps}/Torch/Torch", new Vector3(-direction * 1.7f, 0f, z), 0f, 0.65f);
            }
            Prop(zone, $"{RpgRoot}/Props/Banners/rpgpp_lt_banner_01a", new Vector3(-direction * 1.2f, 0f, -48f), 0f);
            Prop(zone, $"{ArmoryProps}/Vases/Vase.003", new Vector3(-direction * 4.1f, 0f, -32f), 0f, 0.7f);
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        Prop(zone, $"{ArmoryProps}/Entrance Arch/EntranceArch", new Vector3(0f, 0f, -31f), 0f);
        Sign(zone, "Sign_Gallery", new Vector3(0f, ArchSignY, -31f + ArchSignOut), Vector3.forward, 3.5f, 1f, "캐릭터 전시관", null, 240);
    }

    // 포토존 (옛 남쪽 포토존을 마을 안으로 옮김): 나무 액자 + 꽃벽 + "여기 서요" 발자국, 왼쪽 꽃 아치·벤치, 오른쪽 왕좌·깃발.
    // 원점에서 +z(보는 사람 쪽)를 보게 지은 뒤 position·yaw로 옮긴다. 사진은 손 카메라(PhotoCamera)로 어디서든 찍는다.
    private static Transform BuildPhotoSpot(Transform parent, Vector3 position, float yaw)
    {
        var zone = new GameObject("PhotoSpot").transform;
        zone.SetParent(parent, false);
        var wood = Mat("World_PhotoFrame", new Color(0.48f, 0.28f, 0.14f));
        var green = Mat("World_PhotoFlowerWall", new Color(0.15f, 0.3f, 0.18f));
        var yellow = Mat("World_PhotoFootprints", new Color(1f, 0.83f, 0.18f));
        foreach (var x in new[] { -1.975f, 1.975f })
        {
            Block(zone, "Frame_Post", new Vector3(x, 1.5f, 0f), new Vector3(0.25f, 3f, 0.25f), wood);
        }
        foreach (var y in new[] { 0.125f, 2.875f })
        {
            Block(zone, "Frame_Beam", new Vector3(0f, y, 0f), new Vector3(3.7f, 0.25f, 0.25f), wood);
        }
        Decor(zone, "FlowerWall", new Vector3(0f, 1.7f, -1f), new Vector3(6f, 3.4f, 0.2f), green);
        for (var row = 0; row < 4; row++)
        {
            for (var column = 0; column < 5; column++)
            {
                var flower = Prop(zone, $"{RpgRoot}/Nature/Vegetation/Flowers/rpgpp_lt_flower_0{1 + (row + column) % 3}",
                    new Vector3(-2.4f + column * 1.2f, 0.35f + row * 0.75f, -0.85f), 0f, 1.1f, false);
                if (flower != null)
                {
                    flower.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                }
            }
        }
        var title = SignText(zone, Vector3.zero, 4.2f, 0.5f, "직업체험 VR 월드 ♥", 76);
        title.transform.parent.SetPositionAndRotation(new Vector3(0f, 3.2f, 0f), Quaternion.LookRotation(Vector3.back));
        foreach (var x in new[] { -0.2f, 0.2f })
        {
            Prim(zone, "StandHere_Footprint", PrimitiveType.Cylinder, new Vector3(x, 0.02f, 1.8f), new Vector3(0.25f, 0.01f, 0.4f), yellow, false);
        }
        var stand = SignText(zone, Vector3.zero, 1.4f, 0.3f, "여기 서요", 44);
        stand.transform.parent.SetPositionAndRotation(new Vector3(0f, 0.04f, 2.3f), Quaternion.Euler(90f, 180f, 0f)); // 앞에서 걸어오며 읽힌다
        // 아치는 액자 기둥·꽃벽·횃불과 겹치지 않게 앞(+z)으로 뺀다
        Prop(zone, $"{ArmoryProps}/Entrance Arch/EntranceArch", new Vector3(-5f, 0f, 2.6f), 20f);
        Prop(zone, $"{RpgRoot}/Props/Benches/rpgpp_lt_bench_wood_03", new Vector3(-5f, 0f, 2.6f), 20f + BenchYawOffset, 0.8f);
        for (var i = 0; i < 3; i++) // 오른쪽 끝은 횃불(x −3.4) 자리라 비운다
        {
            Prop(zone, $"{RpgRoot}/Nature/Vegetation/Flowers/rpgpp_lt_flower_0{1 + i % 3}", new Vector3(-7f + i, 0f, 0f), i * 70f, 0.9f, false);
        }
        Prop(zone, $"{RpgRoot}/Nature/Vegetation/Bushes/rpgpp_lt_bush_01", new Vector3(-8.3f, 0f, 1.2f), 0f, 0.7f, false);
        Prop(zone, $"{ArmoryProps}/Chair/Chair", new Vector3(5f, 0f, 1f), -20f, 1.6f);
        foreach (var x in new[] { 3.5f, 6.5f })
        {
            Prop(zone, $"{RpgRoot}/Props/Banners/rpgpp_lt_banner_01a", new Vector3(x, 0f, 0.5f), -20f, 0.8f);
        }
        Prop(zone, $"{ArmoryProps}/Chest/ChestS.001", new Vector3(4f, 0f, 2.7f), 10f, 0.75f);
        Prop(zone, $"{ArmoryProps}/Vases/Vase.003", new Vector3(6f, 0f, 2.7f), 0f);
        foreach (var x in new[] { -3.4f, 3.4f })
        {
            Prop(zone, $"{ArmoryProps}/Torch/Torch", new Vector3(x, 0f, -0.6f), 0f, 0.8f);
        }
        var archFront = Quaternion.Euler(0f, 20f, 0f) * Vector3.forward; // 위 아치(−5, 2.6, 20°) 앞
        Sign(zone, "Sign_PhotoZone", new Vector3(-5f, ArchSignY, 2.6f) + archFront * ArchSignOut, archFront, 2.6f, 1f, "포토존", "A 버튼으로 카메라를 꺼내\n친구랑 같이 찍어요 (그립: 셀카)", 200, 100);
        zone.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        return zone;
    }

    // ───────────────────────────── 바닥 텍스처 ─────────────────────────────

    private const string GroundShader = "JobExperience/WorldGround";
    private const string GroundTextureFolder = "Assets/Handpainted_Grass_and_Ground_Textures/Textures";

    // 손그림 바닥 머티리얼 (월드 좌표 투영이라 블록 크기와 상관없이 tileSize m마다 반복). 다시 Build하면 값을 갱신한다.
    private static Material GroundMat(string name, string texture, float tileSize, Color tint)
    {
        var path = $"{MaterialFolder}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find(GroundShader));
            AssetDatabase.CreateAsset(material, path);
        }

        material.shader = Shader.Find(GroundShader);
        material.SetTexture("_BaseMap", GroundTexture(texture));
        material.SetFloat("_TileSize", tileSize);
        material.SetFloat("_FarStart", 8f); // 이보다 멀면 붓 자국 반복이 줄무늬로 보여 평균색으로 바꿔 간다
        material.SetFloat("_FarEnd", 35f);
        material.SetColor("_BaseColor", tint);
        EditorUtility.SetDirty(material);
        return material;
    }

    private const string TerrainFolder = "Assets/_Project/Art/Terrain";
    private const float TerrainBaseY = -3f;     // 지면 y 0 = 정규화 높이 0.5, 호수 바닥을 아래로 판다
    private const float TerrainHeight = 6f;
    private const int TerrainHeightRes = 257;   // 140×165 m → 칸 약 0.6 m
    private const int TerrainSplatRes = 512;    // 칸 약 0.3 m
    private const int TerrainDetailRes = 512;
    private const float TerrainGrassDistance = 35f; // Quest 풀 성능 튜닝 지점
    private const float TerrainGrassDensity = 1f;
    private const float TerrainGrassChance = 0.06f; // 무더기 안 0.3 m 칸마다 풀 포기 확률 (포기당 62 삼각형)
    private const float GroundBlendWidth = 1.2f;

    private static Terrain _terrain;

    private static TerrainLayer GroundLayer(string name, string texture, float tileSize)
    {
        var path = $"{TerrainFolder}/TL_{name}.terrainlayer";
        var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
        if (layer == null)
        {
            layer = new TerrainLayer();
            AssetDatabase.CreateAsset(layer, path);
        }

        layer.diffuseTexture = GroundTexture(texture);
        layer.tileSize = Vector2.one * tileSize;
        layer.tileOffset = Vector2.zero;
        layer.diffuseRemapMax = Vector4.one;
        layer.smoothnessSource = TerrainLayerSmoothnessSource.Constant; // 기본(텍스처 알파 = 1)이면 매끈하게 하늘이 비쳐 먼 땅이 하얗게 뜬다
        layer.smoothness = 0f;
        layer.metallic = 0f;
        EditorUtility.SetDirty(layer);
        return layer;
    }

    private static readonly System.Collections.Generic.List<(int channel, bool circle, Vector4 shape)> _groundShapes =
        new System.Collections.Generic.List<(int, bool, Vector4)>();

    private static void GroundRect(int channel, float minX, float minZ, float maxX, float maxZ) =>
        _groundShapes.Add((channel, false, new Vector4(minX, minZ, maxX, maxZ)));

    private static void GroundCircle(int channel, Vector3 center, float radius) =>
        _groundShapes.Add((channel, true, new Vector4(center.x, center.z, radius, 0f)));

    private static void PaintTerrain()
    {
        var data = _terrain.terrainData;
        var sizeX = GroundMaxX - GroundMinX;
        var sizeZ = GroundMaxZ - GroundMinZ;
        var map = new float[TerrainSplatRes, TerrainSplatRes, 4];
        var value = new float[3];
        for (var z = 0; z < TerrainSplatRes; z++)
        {
            for (var x = 0; x < TerrainSplatRes; x++)
            {
                var p = new Vector2(GroundMinX + (x + 0.5f) / TerrainSplatRes * sizeX, GroundMinZ + (z + 0.5f) / TerrainSplatRes * sizeZ);
                value[0] = value[1] = value[2] = 0f;
                foreach (var (channel, circle, s) in _groundShapes)
                {
                    float distance;
                    if (circle)
                    {
                        distance = Vector2.Distance(p, new Vector2(s.x, s.y)) - s.z;
                    }
                    else
                    {
                        // 사각형 부호 거리 (안쪽 음수)
                        var dx = Mathf.Max(s.x - p.x, p.x - s.z);
                        var dz = Mathf.Max(s.y - p.y, p.y - s.w);
                        distance = new Vector2(Mathf.Max(dx, 0f), Mathf.Max(dz, 0f)).magnitude + Mathf.Min(Mathf.Max(dx, dz), 0f);
                    }

                    distance += (Mathf.PerlinNoise(p.x * 0.3f + 11.3f, p.y * 0.3f + 7.1f) - 0.5f) * 1.4f;
                    value[channel] = Mathf.Max(value[channel], Mathf.Clamp01(0.5f - distance / GroundBlendWidth));
                }

                // 레이어 4장 제한(Quest)이라 마을 흙·호숫가도 길 흙(1)으로 칠한다
                var dirt = Mathf.Max(value[0], Mathf.Max(value[2], LakeShoreMask(p)));
                var m = Mathf.Max(dirt, value[1]);
                var sum = dirt + value[1];
                var large = Mathf.SmoothStep(0.15f, 0.85f, Mathf.PerlinNoise(p.x * 0.045f + 5.3f, p.y * 0.045f + 1.9f));
                map[z, x, 0] = (1f - m) * (1f - large);
                map[z, x, 3] = (1f - m) * large;
                map[z, x, 1] = sum > 0f ? dirt * m / sum : 0f;
                map[z, x, 2] = sum > 0f ? value[1] * m / sum : 0f;
            }
        }

        data.SetAlphamaps(0, 0, map);
        data.SetDetailScatterMode(DetailScatterMode.InstanceCountMode); // 새 TerrainData 기본값은 Coverage라 값 1이 거의 안 심긴다
        data.detailPrototypes = new[]
        {
            new DetailPrototype
            {
                usePrototypeMesh = true,
                prototype = GrassDetailPrefab(),
                renderMode = DetailRenderMode.VertexLit,
                useInstancing = true,
                minWidth = 0.8f, maxWidth = 1.3f,
                minHeight = 0.8f, maxHeight = 1.3f,
                noiseSpread = 0.3f,
                healthyColor = Color.white,
                dryColor = Color.white,
            },
        };
        var random = new System.Random(4242);
        var details = new int[TerrainDetailRes, TerrainDetailRes];
        for (var z = 0; z < TerrainDetailRes; z++)
        {
            for (var x = 0; x < TerrainDetailRes; x++)
            {
                var p = new Vector2(GroundMinX + (x + 0.5f) / TerrainDetailRes * sizeX, GroundMinZ + (z + 0.5f) / TerrainDetailRes * sizeZ);
                var sx = x * TerrainSplatRes / TerrainDetailRes;
                var sz = z * TerrainSplatRes / TerrainDetailRes;
                if (random.NextDouble() < TerrainGrassChance && map[sz, sx, 0] + map[sz, sx, 3] >= 0.95f &&
                    !InKeepOut(new Vector3(p.x, 0f, p.y), 0.5f) && LakeRatio(p) > 1.15f &&
                    Mathf.PerlinNoise(p.x * 0.12f + 3.7f, p.y * 0.12f + 9.2f) > 0.42f)
                {
                    details[z, x] = 1;
                }
            }
        }

        data.SetDetailLayer(0, 0, 0, details);
        data.wavingGrassStrength = 0.25f;
        data.wavingGrassAmount = 0.3f;
        data.wavingGrassSpeed = 0.4f;
        data.wavingGrassTint = Color.white;
        EditorUtility.SetDirty(data);
    }

    // Terrain detail 메시는 루트에 MeshFilter가 있어야 해서, LODGroup으로 나뉜 Polytope 풀의 LOD0만 담은 프리팹을 만든다.
    private static GameObject GrassDetailPrefab()
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>($"{NaturePrefabFolder}/Plants/PT_Grass_02.prefab");
        var lod0 = source.GetComponentsInChildren<MeshFilter>().First(f => f.name.EndsWith("LOD0"));
        var go = new GameObject("Detail_PT_Grass_02");
        go.AddComponent<MeshFilter>().sharedMesh = lod0.sharedMesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = lod0.GetComponent<MeshRenderer>().sharedMaterial;
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{TerrainFolder}/Detail_PT_Grass_02.prefab");
        Object.DestroyImmediate(go);
        return prefab;
    }

    private static Texture2D GroundTexture(string texture) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{GroundTextureFolder}/{texture}.png");

    // ───────────────────────────── 난간·울타리 블록 → 나무 울타리 에셋 ─────────────────────────────

    private const string FencePiece = RpgRoot + "/Exterior/Wood_path/rpgpp_lt_fence_wood_01a";
    private const string PalisadePiece = RpgRoot + "/Exterior/Wood_path/rpgpp_lt_fence_wood_02a"; // 2.2 m 높은 판자 방책

    // 난간(World_Rail)·땅 둘레 울타리(World_Fence) 블록의 모양만 나무 울타리로 바꾼다. 충돌은 원래 블록 그대로 (안 보이게만).
    // 경사로 난간은 기울기를 따라 눕힌다. 칠하기 면(PaintableSurface)과 유리 난간·그 손잡이는 그대로 둔다.
    private static void ReplaceRailsWithFences(Transform environment)
    {
        var renderers = environment.GetComponentsInChildren<MeshRenderer>()
            .Where(r => !r.TryGetComponent<PaintableSurface>(out _) && r.sharedMaterial != null &&
                        (r.sharedMaterial.name == "World_Rail" || r.sharedMaterial.name == "World_Fence") &&
                        r.GetComponent<MeshFilter>().sharedMesh != null && r.GetComponent<MeshFilter>().sharedMesh.name == "Cube")
            .ToArray();
        var replaced = new System.Collections.Generic.HashSet<string>();
        foreach (var r in renderers)
        {
            var t = r.transform;
            var scale = t.localScale;
            var length = Mathf.Max(scale.x, scale.z);
            if (scale.y < 0.5f || length < 0.8f || length < scale.y)
            {
                continue; // 손잡이·기둥·보는 아래에서 따로
            }

            var (start, end) = RailBottomLine(t);
            FenceAlong(t.parent, start, end);
            HideRenderer(r);
            replaced.Add($"{t.parent.GetInstanceID()}/{t.name}");
        }

        // 바꾼 난간의 손잡이(이름_Top)도 숨긴다 (유리 난간 손잡이는 짝이 유리라 남는다)
        foreach (var r in renderers.Where(r => r != null && r.transform.name.EndsWith("_Top") &&
                                               replaced.Contains($"{r.transform.parent.GetInstanceID()}/{r.transform.name.Substring(0, r.transform.name.Length - 4)}")))
        {
            HideRenderer(r);
        }
    }

    // 난간 블록(길쭉한 상자, 경사로면 기운)의 아랫면 가운데 선
    private static (Vector3 start, Vector3 end) RailBottomLine(Transform t)
    {
        var scale = t.localScale;
        var length = Mathf.Max(scale.x, scale.z);
        var axis = scale.x > scale.z ? t.right : t.forward;
        var bottom = t.position - t.up * (scale.y / 2f);
        return (bottom - axis * (length / 2f), bottom + axis * (length / 2f));
    }

    private static void HideRenderer(MeshRenderer renderer)
    {
        Object.DestroyImmediate(renderer.GetComponent<MeshFilter>());
        Object.DestroyImmediate(renderer);
    }

    // start → end (울타리 아랫면 선)에 울타리 조각을 길이에 맞게 늘여 이어 놓는다. 위 방향은 선에 수직 (경사로면 기운다).
    // height > 0이면 높이도 그 값에 맞춘다.
    private static System.Collections.Generic.List<GameObject> FenceAlong(Transform parent, Vector3 start, Vector3 end, string piece = FencePiece, float height = 0f)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(piece + ".prefab");
        var bounds = new Bounds();
        var first = true;
        foreach (var renderer in prefab.GetComponentsInChildren<Renderer>())
        {
            if (first)
            {
                bounds = renderer.bounds;
                first = false;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        var line = end - start;
        var dir = line.normalized;
        var side = Vector3.Cross(dir, Vector3.up).normalized;
        var rotation = Quaternion.LookRotation(side, Vector3.Cross(side, dir)); // 로컬 x = 울타리 길이 방향
        var count = Mathf.Max(1, Mathf.RoundToInt(line.magnitude / bounds.size.x));
        var segment = line.magnitude / count;
        var stretch = new Vector3(segment / bounds.size.x, height > 0f ? height / bounds.size.y : 1f, 1f);
        var pivotToBottom = Vector3.Scale(new Vector3(bounds.center.x, bounds.min.y, bounds.center.z) - prefab.transform.position, stretch);
        var pieces = new System.Collections.Generic.List<GameObject>();
        for (var i = 0; i < count; i++)
        {
            var go = Spawn(prefab, parent, Vector3.zero, 0f, 1f, true);
            pieces.Add(go);
            foreach (var c in go.GetComponentsInChildren<Collider>())
            {
                Object.DestroyImmediate(c);
            }

            go.transform.rotation = rotation;
            go.transform.localScale = stretch;
            go.transform.position = start + dir * (segment * (i + 0.5f)) - rotation * pivotToBottom;
            go.GetComponent<LODGroup>().RecalculateBounds();
        }

        return pieces;
    }

    // ───────────────────────────── 꾸미기 (RPGPP_LT · Daniel Mistage · Polytope) ─────────────────────────────

    private const string RpgRoot = "Assets/RPGPP_LT/Prefabs";
    private const string ArmoryRoot = "Assets/Daniel Mistage/Stylized Fantasy Armory/Prefabs";
    private const string ArmoryProps = ArmoryRoot + "/Decorative Props";
    private const string VillageFenceRoot = "Assets/Polytope Studio/Lowpoly_Village/Prefabs/Modular";
    // 마을 = 옛 숲속 마을 + 포토존. 광장 동쪽 출구 길 끝 (예전 트램폴린 자리), 입구는 서쪽(광장 쪽).
    private static readonly Vector3 VillageCenter = new Vector3(33f, 0f, 0f);
    private const float LakeX = 40f, LakeZ = 46f, LakeRadiusX = 16f, LakeRadiusZ = 11f, LakeDepth = 2f, LakeWaterY = -0.3f;
    private const int BridgePieces = 7;
    private const float BridgePieceLength = 4.47f, BridgeWidth = 2.8f, BridgeDeckY = 0.16f;

    private static void BuildDecor(Transform parent)
    {
        var decor = new GameObject("Decor").transform;
        decor.SetParent(parent, false);
        var random = new System.Random(1019);

        BuildHorizon(decor, random);
        BuildPlazaDecor(decor);
        BuildVillage(decor, random);
        BuildLake(decor, random);
        BuildArenaLobbyDecor(decor);
        BuildCrates(decor, random);
    }

    // 나무 상자·통 무더기 (벽 밑·구역 모서리). 길과 트램폴린 매트는 비운다.
    private static void BuildCrates(Transform parent, System.Random random)
    {
        var crates = new GameObject("Crates").transform;
        crates.SetParent(parent, false);
        var spots = new (float x, float z, float yaw)[]
        {
            (-11.8f, 11.6f, 45f), (11.8f, 11.6f, -45f),                      // 광장 북쪽 모서리
            (-12.6f, 30.5f, 90f), (-12.6f, 50f, 90f),                        // 정원 공원 서쪽 모서리
        };

        foreach (var (x, z, yaw) in spots)
        {
            CrateStack(crates, new Vector3(x, 0f, z), yaw, random);
        }
    }

    // 나무 상자(Daniel Box) 위에 가끔 작은 상자 하나 더 + 옆에 통 + 작은 소품 (양동이·항아리·작은 궤짝·자루)
    private static void CrateStack(Transform parent, Vector3 position, float yaw, System.Random random)
    {
        var rotation = Quaternion.Euler(0f, yaw, 0f);
        var box = Prop(parent, $"{ArmoryProps}/Box/Box.001 1", position, yaw + Range(random, -10f, 10f));
        if (box != null && random.NextDouble() < 0.6)
        {
            Prop(parent, $"{ArmoryProps}/Box/Box.001 1", new Vector3(position.x, TopOf(box), position.z), yaw + Range(random, -25f, 25f), 0.75f);
        }

        Prop(parent, $"{ArmoryProps}/Barrel/Barrel.001{(random.NextDouble() < 0.5 ? "" : " 1")}", position + rotation * new Vector3(0.95f, 0f, Range(random, -0.2f, 0.2f)), Range(random, 0f, 360f));
        var extras = new[] { $"{ArmoryProps}/Bucket/Bucket.001 1", $"{ArmoryProps}/Vases/Vase.003", $"{ArmoryProps}/Vases/Vase.009", $"{ArmoryProps}/Chest/ChestS.001", $"{RpgRoot}/Props/Containers/rpgpp_lt_sack_02" };
        Prop(parent, extras[random.Next(extras.Length)], position + rotation * new Vector3(-0.9f, 0f, Range(random, -0.2f, 0.2f)), yaw + Range(random, -30f, 30f));
    }

    private static float TopOf(GameObject go) => go == null ? 0f : go.GetComponentsInChildren<Renderer>().Max(r => r.bounds.max.y);

    // 울타리 밖: 바깥 잔디 판 + 먼 산·언덕 + 구름 (충돌 없음). 땅 끝 너머 빈 하늘이 보이지 않게 한다.
    private static void BuildHorizon(Transform parent, System.Random random)
    {
        var horizon = new GameObject("Horizon").transform;
        horizon.SetParent(parent, false);
        var center = new Vector3((GroundMinX + GroundMaxX) / 2f, 0f, (GroundMinZ + GroundMaxZ) / 2f);

        // 땅(Terrain) 둘레만 덮는 고리 4장: 가운데까지 덮으면 Terrain을 판 호수 위를 가린다
        var outerGrass = GroundMat("World_GroundGrass", "Grass/Grass_lighted/Grass_lighted_up", 4f, Color.white);
        const float outer = 350f;
        var halfX = (GroundMaxX - GroundMinX) / 2f;
        var halfZ = (GroundMaxZ - GroundMinZ) / 2f;
        foreach (var side in new[] { -1f, 1f })
        {
            Decor(horizon, "OuterGrass", center + new Vector3(0f, -0.02f, side * (halfZ + outer) / 2f), new Vector3(outer * 2f, 0.02f, outer - halfZ), outerGrass);
            Decor(horizon, "OuterGrass", center + new Vector3(side * (halfX + outer) / 2f, -0.02f, 0f), new Vector3(outer - halfX, 0.02f, halfZ * 2f), outerGrass);
        }

        for (var i = 0; i < 8; i++)
        {
            var angle = i * 45f + Range(random, -8f, 8f);
            var dir = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
            Prop(horizon, $"{RpgRoot}/Nature/Terrain/rpgpp_lt_mountain_01", center + dir * Range(random, 230f, 260f), Range(random, 0f, 360f), Range(random, 0.8f, 1.2f), false);
            Prop(horizon, $"{RpgRoot}/Nature/Terrain/rpgpp_lt_hill_small_0{1 + i % 2}", center + Quaternion.Euler(0f, 22.5f, 0f) * dir * Range(random, 165f, 180f),
                Range(random, 0f, 360f), Range(random, 0.8f, 1.1f), false);
        }

        for (var i = 0; i < 8; i++)
        {
            var dir = Quaternion.Euler(0f, i * 45f + Range(random, -15f, 15f), 0f) * Vector3.forward;
            Prop(horizon, $"{RpgRoot}/Nature/Sky/rpgpp_lt_cloud_0{1 + i % 2}", center + dir * Range(random, 120f, 240f) + Vector3.up * Range(random, 70f, 100f),
                Range(random, 0f, 360f), Range(random, 0.8f, 1.3f), false);
        }
    }

    // 광장 동·서·남 출구에 아치 + 횃불, 출구 사이 테두리에 벤치·꽃·화분 (북쪽은 패널벽·길이라 비운다)
    private static void BuildPlazaDecor(Transform parent)
    {
        var plaza = new GameObject("PlazaDecor").transform;
        plaza.SetParent(parent, false);
        const float edge = PlazaHalf + 1.6f;

        foreach (var inward in new[] { Vector3.left, Vector3.right, Vector3.forward })
        {
            var gate = -inward * edge;
            var along = Vector3.Cross(Vector3.up, inward);
            var yaw = Quaternion.LookRotation(inward).eulerAngles.y;
            Prop(plaza, $"{ArmoryRoot}/Decorative Props/Entrance Arch/EntranceArch", gate, yaw);
            Prop(plaza, $"{ArmoryRoot}/Decorative Props/Torch/Torch", gate + along * 4.8f, yaw);
            Prop(plaza, $"{ArmoryRoot}/Decorative Props/Torch/Torch", gate - along * 4.8f, yaw);

            foreach (var side in new[] { -1f, 1f })
            {
                Prop(plaza, $"{RpgRoot}/Props/Benches/rpgpp_lt_bench_wood_03", gate + along * side * 8f, yaw + BenchYawOffset);
                Prop(plaza, $"{RpgRoot}/Nature/Vegetation/Flowers/rpgpp_lt_flower_01", gate + along * side * 6.2f, yaw, 1f, false);
                Prop(plaza, $"{RpgRoot}/Nature/Vegetation/Flowers/rpgpp_lt_flower_02", gate + along * side * 9.8f, yaw + 90f, 1f, false);
                Prop(plaza, $"{ArmoryProps}/Vases/Vase.00{(side < 0f ? 1 : 6)}", gate + along * side * 11.5f, yaw);
                Prop(plaza, $"{ArmoryProps}/Barrel/Barrel.001 1", gate + along * side * 13f, yaw + side * 30f);
            }
        }

        // 남쪽 갈림길 화분
        foreach (var x in new[] { -2.6f, 2.6f })
        {
            Prop(plaza, $"{ArmoryProps}/Vases/Vase.007", new Vector3(x, 0f, -25.5f), 0f);
            Prop(plaza, $"{RpgRoot}/Nature/Vegetation/Plants/rpgpp_lt_plant_01", new Vector3(x, 0f, -24.3f), 0f, 1f, false);
        }
    }

    // 벤치 모델의 앉는 쪽이 로컬 -Z라 광장 쪽을 보게 돌린다
    private const float BenchYawOffset = 180f;

    // 마을: 흙 광장 가운데 우물, 둘레에 집 5채(들어갈 수 없음), 시장 차양·수레·장작, 대장간, 호박 텃밭, 포토존.
    // 옛 숲속 마을 배치(입구 동쪽)를 원점에 그대로 지은 뒤 루트를 180° 돌려 VillageCenter로 옮긴다 → 입구가 광장 쪽(서쪽), 텃밭은 북쪽.
    private static void BuildVillage(Transform parent, System.Random random)
    {
        var village = new GameObject("Village").transform;
        village.SetParent(parent, false);
        var center = Vector3.zero;

        Prop(village, $"{RpgRoot}/Props/Misc/rpgpp_lt_well_01", center, 20f);
        for (var i = 0; i < 4; i++)
        {
            var dir = Quaternion.Euler(0f, 45f + i * 90f, 0f) * Vector3.forward;
            Prop(village, $"{RpgRoot}/Props/Benches/rpgpp_lt_bench_wood_0{1 + i % 2}", center + dir * 4.5f, Quaternion.LookRotation(-dir).eulerAngles.y + BenchYawOffset);
        }

        // 집 5채: 동쪽(입구)·남쪽을 비우고 둘레에 마을 가운데를 보게. 집마다 깊이가 달라 (각도, 반지름)을 따로 정함:
        // 깊은 1번 집이 입구 쪽(30°)에 있으면 광장 동쪽 출구 소품까지 뚫고 나가서 50°로 밀고, 서로·소품과 겹치지 않게 맞춘 값.
        var houses = new[] { (50f, 17f), (90f, 18f), (135f, 18f), (175f, 16f), (225f, 17f) };
        for (var i = 0; i < houses.Length; i++)
        {
            var (angle, radius) = houses[i];
            var dir = new Vector3(Mathf.Cos(angle * Mathf.Deg2Rad), 0f, Mathf.Sin(angle * Mathf.Deg2Rad));
            Prop(village, $"{RpgRoot}/Buildings/Bld_closed/rpgpp_lt_building_0{i + 1}", center + dir * radius, Quaternion.LookRotation(-dir).eulerAngles.y + BuildingYawOffset);
        }

        // 시장 (남동쪽): 차양 2개 + 탁자·바구니·자루
        foreach (var (angle, awning) in new[] { (290f, "a"), (330f, "b") })
        {
            var dir = new Vector3(Mathf.Cos(angle * Mathf.Deg2Rad), 0f, Mathf.Sin(angle * Mathf.Deg2Rad));
            var spot = center + dir * 9.5f;
            var yaw = Quaternion.LookRotation(-dir).eulerAngles.y;
            Prop(village, $"{RpgRoot}/Exterior/Wood_path/rpgpp_lt_awning_standing_01{awning}", spot, yaw);
            var table = Prop(village, $"{RpgRoot}/Props/Tables/rpgpp_lt_table_01", spot, yaw);
            var top = new Vector3(spot.x, TopOf(table), spot.z);
            var across = Vector3.Cross(Vector3.up, dir);
            var goods = awning == "a"
                ? new[] { "Vases/Vase.002", "Vases/Vase.005", "Bottles/Bottle.002", "Bottles/Bottle.004" }
                : new[] { "Books/Book.001", "Scroll/Scroll.003", "Coin and Bag/MoneyBag", "Bottles/Bottle.006" };
            for (var i = 0; i < goods.Length; i++)
            {
                Prop(village, $"{ArmoryProps}/{goods[i]}", top + across * (-0.9f + i * 0.6f), yaw + i * 40f, 1f, false);
            }
            Prop(village, $"{RpgRoot}/Props/Containers/rpgpp_lt_basket_01", spot + dir * 1.6f + Vector3.Cross(Vector3.up, dir) * 1.2f, yaw, 1f, false);
            Prop(village, $"{RpgRoot}/Props/Containers/rpgpp_lt_sack_02_set", spot + dir * 1.6f - Vector3.Cross(Vector3.up, dir) * 1.2f, yaw);
        }

        Prop(village, $"{RpgRoot}/Props/Misc/rpgpp_lt_wagon_01", center + new Vector3(14f, 0.68f, -5.5f), 70f); // 바퀴가 땅에 묻혀 사용자가 올림 // 입구 북쪽 (1번 집 앞을 비움)
        Prop(village, $"{RpgRoot}/Exterior/Wood_path/rpgpp_lt_shed_wood_01", center + new Vector3(-6f, 0f, 21f), 180f);
        Prop(village, $"{RpgRoot}/Exterior/Wood_path/rpgpp_lt_shed_wood_02", center + new Vector3(-22f, 0f, -6f), 90f);
        Prop(village, $"{RpgRoot}/Props/Wood/rpgpp_lt_log_wood_01", center + new Vector3(-19f, 0f, 8f), 30f);
        Prop(village, $"{RpgRoot}/Props/Wood/rpgpp_lt_log_wood_02a", center + new Vector3(6f, 0f, 16f), 100f);
        Prop(village, $"{RpgRoot}/Props/Hangers/rpgpp_lt_hanger_clothes_01", center + new Vector3(-2.5f, 0f, -9f), 40f);
        Prop(village, $"{RpgRoot}/Props/Containers/rpgpp_lt_trough_01", center + new Vector3(12.5f, 0f, 3f), 70f);
        Prop(village, $"{RpgRoot}/Props/Misc/rpgpp_lt_bird_house_01", center + new Vector3(4f, 0f, -12f), 0f);
        Prop(village, $"{ArmoryProps}/Barrel/Barrel.001", center + new Vector3(-3f, 0f, 9.5f), 0f);
        Prop(village, $"{ArmoryProps}/Barrel/Barrel.001 1", center + new Vector3(-2f, 0f, 10.4f), 50f);
        Prop(village, $"{ArmoryProps}/Box/Box.001 2", center + new Vector3(11f, 0f, -2f), 15f);
        Prop(village, $"{ArmoryProps}/Chest/ChestL.001 1", center + new Vector3(-6.5f, 0f, 6.5f), 110f);

        // 대장간 (서쪽): 화덕 + 상자 위 모루 + 무기 거치대
        Prop(village, $"{ArmoryProps}/Oven/Oven", center + new Vector3(-9.5f, 0f, 1.5f), 90f);
        var anvilBox = Prop(village, $"{ArmoryProps}/Box/Box.001 1", center + new Vector3(-7.2f, 0f, -0.5f), 90f);
        Prop(village, $"{ArmoryProps}/Anvil and Airblower/Anvil", center + new Vector3(-7.2f, TopOf(anvilBox) + 0.14f, -0.5f), 90f);
        Prop(village, $"{ArmoryProps}/Weapon Racks/WeaponRack.003", center + new Vector3(-9.5f, 0f, -1.6f), 90f);

        // 모닥불 + 가마솥 (북동쪽)
        Prop(village, $"{ArmoryProps}/Cauldron and Campfire/CauldronandCampfire", center + new Vector3(4f, 0f, 8.5f), 20f);

        // 호박 텃밭 (남쪽, 6 × 6 울타리, 남쪽 가운데 입구) + 벌통
        var farm = center + new Vector3(-4f, 0f, -19f);
        for (var i = 0; i < 2; i++)
        {
            var offset = -1.5f + i * 3f;
            Prop(village, $"{RpgRoot}/Exterior/Wood_path/rpgpp_lt_fence_wood_01a", farm + new Vector3(offset, 0f, 3f), 0f);
            Prop(village, $"{RpgRoot}/Exterior/Wood_path/rpgpp_lt_fence_wood_01a", farm + new Vector3(-3f, 0f, offset), 90f);
            Prop(village, $"{RpgRoot}/Exterior/Wood_path/rpgpp_lt_fence_wood_01a", farm + new Vector3(3f, 0f, offset), 90f);
        }

        // 입구 양쪽 울타리: 3 m짜리를 길이만 줄여 모서리 밖으로 삐져나가지 않게 (가운데 1.4 m 입구)
        foreach (var x in new[] { -1.85f, 1.85f })
        {
            var gate = Prop(village, $"{RpgRoot}/Exterior/Wood_path/rpgpp_lt_fence_wood_01b", farm + new Vector3(x, 0f, -3f), 0f);
            if (gate != null)
            {
                gate.transform.localScale = Vector3.Scale(gate.transform.localScale, new Vector3(0.77f, 1f, 1f));
            }
        }
        var pumpkins = new[] { "Pumpkin_001", "Pumpkin_002", "Pumpkin_003", "Pumpkin_004" };
        for (var i = 0; i < 8; i++)
        {
            var spot = farm + new Vector3(-1.8f + (i % 4) * 1.2f, 0f, i < 4 ? 1.2f : -0.4f) + new Vector3(Range(random, -0.2f, 0.2f), 0f, Range(random, -0.2f, 0.2f));
            Prop(village, $"{ArmoryRoot}/Extra Content/Halloween 2026/{pumpkins[i % pumpkins.Length]}", spot, Range(random, 0f, 360f), Range(random, 1.2f, 1.8f), false);
        }

        Prop(village, $"{ArmoryRoot}/Extra Content/Fantasy Farm - Props/SFF_Beehive_001 Variant", farm + new Vector3(-4.5f, 0f, 1f), 200f); // 서쪽: 동쪽은 포토존 아치 자리
        Prop(village, $"{ArmoryRoot}/Extra Content/Fantasy Farm - Props/SFF_Beehive_002 Variant", farm + new Vector3(-4.5f, 0f, -0.5f), 160f);
        Prop(village, $"{RpgRoot}/Props/Items/rpgpp_lt_rake_01", farm + new Vector3(-3.6f, 0f, -2f), 30f, 1f, false);

        // 포토존: 시장과 텃밭 사이 흙 광장 바깥, 마을 가운데를 본다 (돌린 뒤 월드 약 (23.3, 16.9), 광장 북동 모서리 길에서 보임)
        var photoSpot = BuildPhotoSpot(village, new Vector3(9.75f, 0f, -16.9f), -30f);

        village.SetPositionAndRotation(VillageCenter, Quaternion.Euler(0f, 180f, 0f));
        PlaceMirror("CharacterMirror_Village", photoSpot.TransformPoint(new Vector3(2.5f, 0f, 3.8f)), photoSpot.forward);
        GroundCircle(1, photoSpot.TransformPoint(new Vector3(0f, 0f, 1.5f)), 5f); // 포토존 바닥: 돌 섞인 흙
        GroundCircle(2, VillageCenter, 15f); // 마을 흙 광장: 땅 마스크 B 채널
        GroundCircle(2, village.TransformPoint(farm), 3.5f);
    }

    // 집 모델의 문이 로컬 +Z 쪽이라 마을 가운데를 보게 돌린다
    private const float BuildingYawOffset = 0f;

    // 높이·칠하기·장식은 같은 물결 모양 타원 호숫가를 따른다 (각도는 x축 기준).
    private static float LakeRadius(float angle)
    {
        var c = Mathf.Cos(angle) / LakeRadiusX;
        var s = Mathf.Sin(angle) / LakeRadiusZ;
        return 1f / Mathf.Sqrt(c * c + s * s) * (1f + 0.06f * Mathf.Sin(3f * angle + 0.8f) + 0.04f * Mathf.Sin(5f * angle + 2.1f));
    }

    private static float LakeRatio(Vector2 p)
    {
        var d = p - new Vector2(LakeX, LakeZ);
        return d.magnitude / LakeRadius(Mathf.Atan2(d.y, d.x));
    }

    private static Vector3 LakeShorePoint(float angleDeg, float offset)
    {
        var angle = angleDeg * Mathf.Deg2Rad;
        var radius = LakeRadius(angle) + offset;
        return new Vector3(LakeX + Mathf.Cos(angle) * radius, 0f, LakeZ + Mathf.Sin(angle) * radius);
    }

    private static float LakeHeight(Vector2 p) => 0.5f - LakeDepth / TerrainHeight * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, 0.6f, LakeRatio(p)));
    private static float LakeShoreMask(Vector2 p) => Mathf.InverseLerp(1.12f, 0.97f, LakeRatio(p));

    private static void BuildLake(Transform parent, System.Random random)
    {
        var lake = new GameObject("Lake").transform;
        lake.SetParent(parent, false);
        var center = new Vector3(LakeX, 0f, LakeZ);

        var water = Mat("World_GardenWater", new Color(0.4f, 0.72f, 0.95f)); // 하늘 정원 분수와 같은 물 (Polytope 물은 깊이 텍스처 없이 너무 진함)
        Prim(lake, "Lake_Water", PrimitiveType.Cylinder, new Vector3(LakeX, LakeWaterY, LakeZ), new Vector3(LakeRadiusX * 2f * 1.2f, 0.01f, LakeRadiusZ * 2f * 1.2f), water, false);
        for (var i = 0; i < 72; i++)
        {
            var a = LakeShorePoint(i * 5f, 0f);
            var b = LakeShorePoint((i + 1) * 5f, 0f);
            if (Mathf.Abs(a.x - LakeX) < BridgeWidth / 2f + 0.3f || Mathf.Abs(b.x - LakeX) < BridgeWidth / 2f + 0.3f)
            {
                continue;
            }

            var wall = new GameObject($"Lake_Shore_{i}");
            wall.transform.SetParent(lake, false);
            wall.transform.SetPositionAndRotation((a + b) / 2f + Vector3.up * 0.6f, Quaternion.LookRotation(b - a));
            wall.AddComponent<BoxCollider>().size = new Vector3(0.3f, 1.2f, Vector3.Distance(a, b));
        }

        var fallZone = new GameObject("Lake_FallZone");
        fallZone.transform.SetParent(lake, false);
        fallZone.transform.position = new Vector3(LakeX, -1.85f, LakeZ);
        fallZone.AddComponent<FallZone>().Size = new Vector3(LakeRadiusX * 2.5f, 3f, LakeRadiusZ * 2.5f);

        for (var i = 0; i < 24; i++)
        {
            var spot = LakeShorePoint(i * 15f + Range(random, -4f, 4f), Range(random, 0.2f, 0.7f));
            if (Mathf.Abs(spot.x - LakeX) < 3.5f)
            {
                continue;
            }
            if (i % 3 == 0)
            {
                Prop(lake, $"{RpgRoot}/Nature/Rocks/rpgpp_lt_rock_0{1 + i % 3}", spot, Range(random, 0f, 360f), Range(random, 0.4f, 0.6f));
            }
            else
            {
                Nature(lake, "PT_River_Rock_Pile_02", spot, Range(random, 0f, 360f), Range(random, 2f, 3f), 0f);
            }
        }

        foreach (var angle in new[] { 30f, 120f, 160f, 210f, 330f })
        {
            Nature(lake, "PT_Grass_02", LakeShorePoint(angle, 1.2f), angle, 1.2f, 0f);
        }

        Prop(lake, $"{ArmoryRoot}/Extra Content/Fantasy Fisherman's Shack/SFFS_Crab_Trap", LakeShorePoint(15f, 1.4f), 40f);

        // 피크닉 (서쪽): 탁자 + 의자 4개, 호수를 보는 벤치 2개, 통나무 의자
        var picnic = LakeShorePoint(180f, 6f);
        Prop(lake, $"{RpgRoot}/Props/Tables/rpgpp_lt_table_01", picnic, 0f);
        foreach (var (x, z, yaw) in new[] { (-0.7f, -1.1f, 0f), (0.7f, -1.1f, 0f), (-0.7f, 1.1f, 180f), (0.7f, 1.1f, 180f) })
        {
            Prop(lake, $"{RpgRoot}/Props/Chairs/rpgpp_lt_chair_01a", picnic + new Vector3(x, 0f, z), yaw);
        }

        foreach (var angle in new[] { 250f, 290f })
        {
            var spot = LakeShorePoint(angle, 2f);
            Prop(lake, $"{RpgRoot}/Props/Benches/rpgpp_lt_bench_wood_03", spot, Quaternion.LookRotation(center - spot).eulerAngles.y + BenchYawOffset);
        }

        Prop(lake, $"{RpgRoot}/Props/Wood/rpgpp_lt_log_wood_02b", LakeShorePoint(185f, 2.5f), 80f);
        Prop(lake, $"{RpgRoot}/Props/Containers/rpgpp_lt_basket_02", picnic + new Vector3(2.2f, 0f, 0.3f), 0f, 1f, false);
        Prop(lake, $"{RpgRoot}/Nature/Vegetation/Flowers/rpgpp_lt_flower_03", picnic + new Vector3(-2.5f, 0f, 1f), 0f, 1f, false);
        Prop(lake, $"{RpgRoot}/Nature/Vegetation/Flowers/rpgpp_lt_flower_01", LakeShorePoint(330f, 1.5f), 0f, 1f, false);
        BuildLakeBridge(lake);
        PathStrip(new Vector3(15.5f, 0f, 28f), new Vector3(41.5f, 0f, 28f), 3f);
        PathStrip(new Vector3(LakeX, 0f, 28f), new Vector3(LakeX, 0f, 32f), 3f);
        PathStrip(new Vector3(LakeX, 0f, 60f), new Vector3(LakeX, 0f, 64f), 3f);
        PathStrip(new Vector3(15.5f, 0f, 64f), new Vector3(41.5f, 0f, 64f), 3f);
    }

    private static void BuildLakeBridge(Transform parent)
    {
        var bridge = new GameObject("Lake_Bridge").transform;
        bridge.SetParent(parent, false);
        var length = BridgePieces * BridgePieceLength;
        var z0 = LakeZ - length / 2f;
        for (var i = 0; i < BridgePieces; i++)
        {
            var target = new Vector3(LakeX, BridgeDeckY - 0.08f, z0 + (i + 0.5f) * BridgePieceLength);
            var plank = Prop(bridge, $"{RpgRoot}/Exterior/Wood_path/rpgpp_lt_wood_path_01{(i % 2 == 0 ? "a" : "b")}", target, 90f, 1f, false);
            if (plank == null)
            {
                continue;
            }

            var renderers = plank.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                var bounds = renderers[0].bounds;
                foreach (var renderer in renderers.Skip(1))
                {
                    bounds.Encapsulate(renderer.bounds);
                }

                plank.transform.position += target - bounds.center;
                plank.GetComponent<LODGroup>()?.RecalculateBounds();
            }
        }

        var rail = Mat("World_Rail", new Color(0.35f, 0.38f, 0.45f));
        var deck = Block(bridge, "Bridge_Deck", new Vector3(LakeX, BridgeDeckY - 0.15f, LakeZ), new Vector3(BridgeWidth, 0.3f, length), rail);
        HideRenderer(deck.GetComponent<MeshRenderer>());
        var post = Mat("World_BridgePost", new Color(0.36f, 0.25f, 0.16f));
        foreach (var side in new[] { -1f, 1f })
        {
            var suffix = side < 0f ? "W" : "E";
            Block(bridge, $"Bridge_Rail_{suffix}", new Vector3(LakeX + side * (BridgeWidth / 2f + 0.05f), BridgeDeckY + 0.55f, LakeZ), new Vector3(0.1f, 1.1f, length), rail);
            for (var i = 0; i <= BridgePieces; i++)
            {
                Decor(bridge, $"Bridge_Post_{i}_{suffix}", new Vector3(LakeX + side * (BridgeWidth / 2f + 0.05f), BridgeDeckY - 0.95f, z0 + i * BridgePieceLength), new Vector3(0.22f, 1.9f, 0.22f), post);
            }
        }

        Prop(bridge, $"{ArmoryProps}/Torch/Torch", new Vector3(LakeX + BridgeWidth / 2f + 0.6f, 0f, z0 + 1f), 0f);
        Prop(bridge, $"{ArmoryProps}/Torch/Torch", new Vector3(LakeX - BridgeWidth / 2f - 0.6f, 0f, z0 + length - 1f), 0f);
    }

    // 물감 아레나 로비 바깥: 북쪽 외벽에 무기 거치대, 입구 양옆에 허수아비·과녁·통 (로비 안·아레나 안은 비운다)
    private static void BuildArenaLobbyDecor(Transform parent)
    {
        var armory = new GameObject("ArenaLobbyDecor").transform;
        armory.SetParent(parent, false);

        for (var i = 0; i < 3; i++)
        {
            Prop(armory, $"{ArmoryRoot}/Decorative Props/Weapon Racks/WeaponRack.00{i + 1}", new Vector3(-23f + i * 2.5f, 0f, 5.9f), 0f);
        }

        Prop(armory, $"{ArmoryRoot}/Decorative Props/Weapon Racks/WeaponRack.004", new Vector3(-23f, 0f, -5.9f), 180f);
        Prop(armory, $"{ArmoryRoot}/Decorative Props/Weapon Racks/WeaponRack.005", new Vector3(-20.5f, 0f, -5.9f), 180f);
        var chest = Prop(armory, $"{ArmoryProps}/Chest/ChestL.001 1", new Vector3(-18f, 0f, -5.9f), 180f);
        Prop(armory, $"{ArmoryProps}/Helmet/Helmet.001", new Vector3(-18.3f, TopOf(chest), -5.9f), 160f);
        Prop(armory, $"{ArmoryProps}/Helmet/Helmet.002", new Vector3(-17.7f, TopOf(chest), -5.9f), 200f);
        foreach (var (x, shield) in new[] { (-24f, "Wooden Shields/WoodenShield.001"), (-21.7f, "Iron Shields/IronShield.004"), (-19.2f, "Wooden Shields/WoodenShield.006") })
        {
            Prop(armory, $"{ArmoryRoot}/Weapons and Shields/Shields/{shield}", new Vector3(x, 0f, 5.35f), 0f);
        }

        foreach (var side in new[] { -1f, 1f })
        {
            Prop(armory, $"{ArmoryRoot}/Decorative Props/Combat Dummy/CombatDummy.00{(side < 0 ? 1 : 2)}", new Vector3(-14.5f, 0f, side * 3.2f), 90f);
            Prop(armory, $"{ArmoryRoot}/Decorative Props/Target/Target", new Vector3(-13.6f, 0f, side * 5.2f), 90f);
            Prop(armory, $"{ArmoryRoot}/Decorative Props/Barrel/Barrel.001", new Vector3(-15.3f, 0f, side * 6.3f), side * 40f);
        }
    }

    // 프리팹 하나를 놓는다 (정적 배칭). solid면 충돌이 없는 프리팹(RPGPP)에 bounds 크기 BoxCollider를 붙이고, 아니면 충돌을 모두 뗀다.
    private static GameObject Prop(Transform parent, string assetPath, Vector3 position, float yaw, float scale = 1f, bool solid = true)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath + ".prefab");
        if (prefab == null)
        {
            Debug.LogWarning($"[WorldBuilder] 프리팹 없음: {assetPath}");
            return null;
        }

        var go = Spawn(prefab, parent, position, yaw, scale, true);
        var colliders = go.GetComponentsInChildren<Collider>();
        if (!solid)
        {
            foreach (var c in colliders)
            {
                Object.DestroyImmediate(c);
            }
        }
        else if (colliders.Length == 0)
        {
            var bounds = new Bounds();
            var first = true;
            foreach (var renderer in go.GetComponentsInChildren<Renderer>())
            {
                // 로컬 공간 bounds (회전·스케일 전 크기)
                var local = renderer.localBounds;
                var matrix = go.transform.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
                for (var corner = 0; corner < 8; corner++)
                {
                    var p = matrix.MultiplyPoint3x4(local.center + Vector3.Scale(local.extents, new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1)));
                    if (first)
                    {
                        bounds = new Bounds(p, Vector3.zero);
                        first = false;
                    }
                    else
                    {
                        bounds.Encapsulate(p);
                    }
                }
            }

            var box = go.AddComponent<BoxCollider>();
            box.center = bounds.center;
            box.size = bounds.size;
        }

        return go;
    }

    private static GameObject Spawn(GameObject prefab, Transform parent, Vector3 position, float yaw, float scale, bool batchStatic)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        go.transform.localScale = Vector3.one * scale;
        foreach (var renderer in go.GetComponentsInChildren<Renderer>())
        {
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        if (batchStatic)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>())
            {
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            }

            // LOD가 없는 소품은 화면에서 아주 작아지면(높이 0.8 %, 0.7 m 상자 기준 약 45 m) 그리지 않는다 (Daniel 소품은 삼각형이 많다)
            if (go.GetComponentInChildren<LODGroup>() == null)
            {
                var lod = go.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(0.008f, go.GetComponentsInChildren<Renderer>()) });
                lod.RecalculateBounds();
            }
        }

        return go;
    }

    // ───────────────────────────── 공원 자연 (Polytope Low Poly Environment) ─────────────────────────────

    private const string NaturePrefabFolder = "Assets/Polytope Studio/Lowpoly_Environments/Prefabs";

    // 구역·길 바닥 (minX, minZ, maxX, maxZ). 자연물은 여기에 margin만큼 떨어져 놓인다.
    private static readonly (float, float, float, float)[] NatureKeepOut =
    {
        (-16f, -16f, 16f, 16f),   // 광장 + 테두리 소품
        (-10f, 13f, 16f, 18f),    // 광장 북쪽 길
        (13f, -2f, 18f, 2f),      // 동쪽 길 (마을 입구까지)
        (-25f, -2f, -13f, 2f),    // 서쪽 길
        (-2f, -28f, 2f, -13f),    // 남쪽 길
        (-3f, -31f, 3f, -27f),    // 남쪽 길 끝 화분
        (-2f, 16f, 2f, 30f),      // 정원 공원 가는 길
        (-12f, 28f, 12f, 52f),    // 정원 공원
        (11f, 39f, 16f, 42f),     // 정원 공원 동쪽 길
        (13f, 16f, 16f, 66f),     // x=14 길 (광장 북쪽 길 ~ 호수 북쪽 길)
        (-9f, -49f, 9f, -31f),    // 전시관 부지
        (-26f, -8f, -12f, 8f),    // 아레나 입구 문 + 바깥 소품 (아레나·로비는 경기장 방으로 옮겨 빈 땅은 자연물로 채운다)
        (-26f, -14f, -16f, -6f),  // 장애물 레이스 입구 (지시서 024)
        (-26f, 6f, -16f, 14f),    // 공포 미로 입구 (지시서 025)
        (13f, -25f, 58f, 24f),    // 마을 + 텃밭 + 포토존 (VillageCenter 33, 0을 180° 돌린 범위)
        (LakeX - LakeRadiusX - 9f, LakeZ - LakeRadiusZ - 6f, LakeX + LakeRadiusX + 4f, LakeZ + LakeRadiusZ + 6f), // 호수 + 피크닉
        (13f, 26f, 43f, 30f), (13f, 62f, 43f, 66f), // 다리 남·북쪽 연결 길
    };

    private static System.Collections.Generic.Dictionary<string, GameObject> _naturePrefabs;

    // 가장자리 숲 + 빈 땅에 나무·덤불·바위·풀꽃을 흩어 심는다. 시드가 고정이라 다시 만들어도 같은 배치.
    private static void BuildNature(Transform parent)
    {
        var nature = new GameObject("Nature").transform;
        nature.SetParent(parent, false);
        var random = new System.Random(20261019);
        var trees = new System.Collections.Generic.List<Vector3>();

        // 울타리 안쪽 4~9 m 띠에 소나무 숲 (월드 끝이 울타리만 보이지 않게)
        const float edgeStep = 6f;
        for (var x = GroundMinX + 5f; x <= GroundMaxX - 5f; x += edgeStep)
        {
            EdgeTree(nature, random, trees, x, GroundMinZ + 4f, false);
            EdgeTree(nature, random, trees, x, GroundMaxZ - 4f, false);
        }

        for (var z = GroundMinZ + 11f; z <= GroundMaxZ - 11f; z += edgeStep)
        {
            EdgeTree(nature, random, trees, GroundMinX + 4f, z, true);
            EdgeTree(nature, random, trees, GroundMaxX - 4f, z, true);
        }

        // 공원 나무: 과일나무 위주, 서로 8 m 이상 (사이로 걸어 다닐 수 있게)
        var parkTrees = new[] { "PT_Fruit_Tree_01_green", "PT_Fruit_Tree_01_apples", "PT_Fruit_Tree_01_pears", "PT_Fruit_Tree_01_plums", "PT_Pine_Tree_03_green" };
        Scatter(random, 45, 5f, 8f, trees, p =>
            Nature(nature, parkTrees[random.Next(parkTrees.Length)], p, Range(random, 0f, 360f), Range(random, 0.55f, 0.8f), 0.25f));

        var shrubs = new System.Collections.Generic.List<Vector3>();
        Scatter(random, 70, 2f, 4f, shrubs, p =>
            Nature(nature, "PT_Generic_Shrub_01_green", p, Range(random, 0f, 360f), Range(random, 0.7f, 1.1f), 0f));

        var rocks = new System.Collections.Generic.List<Vector3>();
        Scatter(random, 30, 2f, 6f, rocks, p =>
        {
            var menhir = random.NextDouble() < 0.25;
            Nature(nature, menhir ? "PT_Menhir_Rock_02" : "PT_River_Rock_Pile_02", p, Range(random, 0f, 360f),
                menhir ? Range(random, 0.5f, 0.8f) : Range(random, 1.5f, 2.5f), menhir ? 0.5f : 0f);
        });

        // 풀·꽃 무더기 (충돌 없음, 광장·길 가장자리까지 가깝게)
        var small = new System.Collections.Generic.List<Vector3>();
        var smallPrefabs = new[] { "PT_Grass_02", "PT_Grass_02", "PT_Poppy_02", "PT_Caesars_Mushroom_01" };
        Scatter(random, 160, 0.8f, 2.5f, small, p =>
            Nature(nature, smallPrefabs[random.Next(smallPrefabs.Length)], p, Range(random, 0f, 360f), Range(random, 0.8f, 1.3f), 0f));
    }

    private static void EdgeTree(Transform parent, System.Random random, System.Collections.Generic.List<Vector3> trees, float x, float z, bool alongZ)
    {
        var position = alongZ
            ? new Vector3(x + Range(random, -1f, 4f) * Mathf.Sign(-x), 0f, z + Range(random, -2f, 2f))
            : new Vector3(x + Range(random, -2f, 2f), 0f, z + Range(random, -1f, 4f) * Mathf.Sign(-z));
        var prefab = random.NextDouble() < 0.8 ? "PT_Pine_Tree_03_green" : "PT_Fruit_Tree_01_green";
        if (InKeepOut(position, 3f))
        {
            return;
        }

        Nature(parent, prefab, position, Range(random, 0f, 360f), Range(random, 0.8f, 1.15f), 0.3f);
        trees.Add(position);
    }

    // 땅 안쪽 빈 곳(구역에서 margin 이상, 같은 종류끼리 spacing 이상)에 count개를 놓는다.
    private static void Scatter(System.Random random, int count, float margin, float spacing, System.Collections.Generic.List<Vector3> placed, System.Action<Vector3> place)
    {
        var target = placed.Count + count;
        for (var attempt = 0; attempt < count * 40 && placed.Count < target; attempt++)
        {
            var p = new Vector3(Range(random, GroundMinX + 10f, GroundMaxX - 10f), 0f, Range(random, GroundMinZ + 10f, GroundMaxZ - 10f));
            if (InKeepOut(p, margin) || placed.Any(q => (q - p).sqrMagnitude < spacing * spacing))
            {
                continue;
            }

            placed.Add(p);
            place(p);
        }
    }

    private static bool InKeepOut(Vector3 p, float margin) =>
        NatureKeepOut.Any(r => p.x > r.Item1 - margin && p.x < r.Item3 + margin && p.z > r.Item2 - margin && p.z < r.Item4 + margin);

    // Polytope 프리팹 하나를 놓는다. trunkRadius > 0이면 줄기(바위) 높이 3 m 캡슐 충돌을 붙인다 (원본 프리팹엔 충돌이 없다).
    private static GameObject Nature(Transform parent, string prefabName, Vector3 position, float yaw, float scale, float trunkRadius)
    {
        if (_naturePrefabs == null)
        {
            _naturePrefabs = AssetDatabase.FindAssets("t:Prefab", new[] { NaturePrefabFolder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .ToDictionary(Path.GetFileNameWithoutExtension, AssetDatabase.LoadAssetAtPath<GameObject>);
        }

        if (!_naturePrefabs.TryGetValue(prefabName, out var prefab))
        {
            Debug.LogWarning($"[WorldBuilder] 자연 프리팹 없음: {prefabName} ({NaturePrefabFolder})");
            return null;
        }

        // 바람에 흔들리는 셰이더라 정적 배칭하지 않는다
        var go = Spawn(prefab, parent, position, yaw, scale, false);
        if (trunkRadius > 0f)
        {
            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.radius = trunkRadius / scale;
            capsule.height = 3f / scale;
            capsule.center = new Vector3(0f, 1.5f / scale, 0f);
        }

        return go;
    }

    private static float Range(System.Random random, float min, float max) => min + (float)random.NextDouble() * (max - min);

    // ───────────────────────────── 스폰 · 이동 ─────────────────────────────

    // 중앙 광장 남쪽 절반에 5×4 = 20곳, 모두 북쪽(패널·거울)을 본다.
    private static void SetupSpawnPoints()
    {
        var spawnPoints = Object.FindAnyObjectByType<SpawnPoints>();
        if (spawnPoints == null)
        {
            spawnPoints = new GameObject("SpawnPoints").AddComponent<SpawnPoints>();
        }

        for (var i = spawnPoints.transform.childCount - 1; i >= 0; i--)
        {
            Object.DestroyImmediate(spawnPoints.transform.GetChild(i).gameObject);
        }

        for (var i = 0; i < SpawnCount; i++)
        {
            var point = new GameObject($"SpawnPoint_{i}").transform;
            point.SetParent(spawnPoints.transform, false);
            point.position = new Vector3(-4f + (i % 5) * 2f, 0f, 7.5f - (i / 5) * 1.6f); // 북쪽 벽 거울 줄 정면 5~9.8 m (지시서 027)
            point.rotation = Quaternion.identity;
        }
    }

    private static void SetupLocomotion()
    {
        var rig = Object.FindAnyObjectByType<OVRCameraRig>(FindObjectsInactive.Include);
        if (rig == null)
        {
            Debug.LogWarning("[WorldBuilder] OVRCameraRig가 없어 이동 컴포넌트를 붙이지 못했습니다.");
            return;
        }

        // 에디터에서 GetComponent는 "가짜 null"을 돌려줄 수 있어 ?? 대신 TryGetComponent
        var locomotion = rig.TryGetComponent<PlayerLocomotion>(out var existing) ? existing : rig.gameObject.AddComponent<PlayerLocomotion>();
        var so = new SerializedObject(locomotion);
        so.FindProperty("_vignetteMaterial").objectReferenceValue = GetOrCreateVignetteMaterial();
        so.ApplyModifiedPropertiesWithoutUndo();

        // 스폰 근처에서 시작 (접속 전에도 광장에 서 있게)
        rig.transform.SetPositionAndRotation(new Vector3(0f, 0f, -1.5f), Quaternion.identity);
    }

    // 광장 손 카메라 (PhotoCamera): 리그 루트에 붙이고 몸통·렌즈·화면 머티리얼을 에셋으로 넣는다 (셰이더가 빌드에 포함되게)
    private static void SetupPhotoCamera()
    {
        var rig = Object.FindAnyObjectByType<OVRCameraRig>(FindObjectsInactive.Include);
        if (rig == null)
        {
            Debug.LogWarning("[WorldBuilder] OVRCameraRig가 없어 손 카메라를 붙이지 못했습니다.");
            return;
        }

        var camera = rig.TryGetComponent<PhotoCamera>(out var existing) ? existing : rig.gameObject.AddComponent<PhotoCamera>();
        var so = new SerializedObject(camera);
        so.FindProperty("_bodyMaterial").objectReferenceValue = Mat("World_PhotoCameraBody", new Color(0.18f, 0.2f, 0.24f));
        so.FindProperty("_lensMaterial").objectReferenceValue = Mat("World_PhotoCameraLens", new Color(0.05f, 0.05f, 0.07f));
        so.FindProperty("_screenMaterial").objectReferenceValue = GetOrCreateUnlitMaterial("PhotoCamera_Screen");
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Material GetOrCreateVignetteMaterial()
    {
        var path = $"{MaterialFolder}/Comfort_Vignette.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find(VignetteShader));
            AssetDatabase.CreateAsset(material, path);
        }

        return material;
    }

    // 타이틀(0) → 월드(1) 순서로 둘 다 켠다 (지시서 013). 타이틀 씬이 아직 없으면 월드만.
    private static void SetAsFirstBuildScene() => TitleSceneBuilder.SetBuildScenes();

    // ───────────────────────────── 도우미 ─────────────────────────────

    private static Material Mat(string name, Color color) => TestSceneBuilder.GetOrCreateMaterial(name, color);

    // URP Unlit 반투명 머티리얼 (유리 바닥·벽·문)
    private static Material GlassMat(string name, Color color)
    {
        var path = $"{MaterialFolder}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null)
        {
            return material;
        }

        material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        material.SetFloat("_Surface", 1f); // Transparent
        material.SetFloat("_Blend", 0f);   // Alpha
        material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
        material.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_ZWrite", 0f);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.SetOverrideTag("RenderType", "Transparent");
        material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        material.SetColor("_BaseColor", color);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    // 충돌하는 정적 블록
    private static GameObject Block(Transform parent, string name, Vector3 position, Vector3 size, Material material)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        go.transform.localScale = size;
        var renderer = go.GetComponent<Renderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        return go;
    }

    // 충돌 없는 장식
    private static GameObject Decor(Transform parent, string name, Vector3 position, Vector3 size, Material material)
    {
        var go = Block(parent, name, position, size, material);
        Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    private static void Checkpoint(Transform parent, string name, Vector3 position, Quaternion rotation, Vector3 size, Material padMaterial, string doneMessage)
    {
        var root = new GameObject(name).transform;
        root.SetParent(parent, false);
        root.SetPositionAndRotation(position, rotation);

        var padGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
        padGo.name = "Pad";
        Object.DestroyImmediate(padGo.GetComponent<Collider>());
        padGo.transform.SetParent(root, false);
        padGo.transform.localPosition = new Vector3(0f, 0.015f, 0f);
        padGo.transform.localScale = new Vector3(size.x - 0.4f, 0.02f, Mathf.Min(size.z, 1.2f));
        var padRenderer = padGo.GetComponent<Renderer>();
        padRenderer.sharedMaterial = padMaterial;
        padRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // 글자판은 루트 방향(진행 방향)을 그대로 따라, 뒤에서 다가오는 플레이어에게 읽힌다.
        var label = SignText(root, new Vector3(0f, 0.6f, 0f), 2.6f, 0.4f, "체크포인트", 40);

        var checkpoint = root.gameObject.AddComponent<TutorialCheckpoint>();
        var so = new SerializedObject(checkpoint);
        so.FindProperty("_size").vector3Value = size;
        so.FindProperty("_indicator").objectReferenceValue = padRenderer;
        so.FindProperty("_label").objectReferenceValue = label;
        so.FindProperty("_doneMessage").stringValue = doneMessage;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>안내판. towardViewer = 판에서 읽는 사람 쪽 방향.</summary>
    /// 반환: 본문 Text (본문이 없으면 null) — 런타임에 내용을 바꿀 때 쓴다.
    private static Text Sign(Transform parent, string name, Vector3 position, Vector3 towardViewer, float width, float height,
        string title, string body, int titleSize = 48, int bodySize = 34)
    {
        var canvasGo = new GameObject(name, typeof(RectTransform));
        canvasGo.transform.SetParent(parent, false);
        canvasGo.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        var rect = (RectTransform)canvasGo.transform;
        rect.sizeDelta = new Vector2(width * 1000f, height * 1000f);
        rect.localScale = Vector3.one * 0.001f;
        // Canvas는 +z 방향으로 보는 사람에게 읽히므로, 읽는 사람 쪽의 반대를 forward로 둔다.
        rect.SetPositionAndRotation(position, Quaternion.LookRotation(-towardViewer));

        var bg = new GameObject("Background", typeof(RectTransform)).GetComponent<RectTransform>();
        bg.SetParent(rect, false);
        Stretch(bg);
        var image = bg.gameObject.AddComponent<Image>();
        image.sprite = _uiSprite;
        image.type = Image.Type.Sliced;
        image.color = new Color(0.1f, 0.12f, 0.18f, 0.88f);
        image.raycastTarget = false;

        var hasBody = !string.IsNullOrEmpty(body);
        var titleText = CreateText(rect, "Title", title, titleSize, FontStyle.Bold);
        titleText.rectTransform.anchorMin = new Vector2(0f, hasBody ? 0.62f : 0f);
        titleText.rectTransform.anchorMax = Vector2.one;
        Pad(titleText.rectTransform, 30f);

        if (hasBody)
        {
            var bodyText = CreateText(rect, "Body", body, bodySize, FontStyle.Normal);
            bodyText.rectTransform.anchorMin = Vector2.zero;
            bodyText.rectTransform.anchorMax = new Vector2(1f, 0.62f);
            bodyText.color = new Color(0.85f, 0.9f, 0.95f);
            Pad(bodyText.rectTransform, 30f);
            return bodyText;
        }

        return null;
    }

    // 체크포인트용 작은 글자판 (배경 없음). 반환: 글자 Text
    private static Text SignText(Transform parent, Vector3 localPosition, float width, float height, string content, int size)
    {
        var canvasGo = new GameObject("Label", typeof(RectTransform));
        canvasGo.transform.SetParent(parent, false);
        canvasGo.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        var rect = (RectTransform)canvasGo.transform;
        rect.sizeDelta = new Vector2(width * 1000f, height * 1000f);
        rect.localScale = Vector3.one * 0.001f;
        rect.localPosition = localPosition;
        var text = CreateText(rect, "Text", content, size, FontStyle.Bold);
        Stretch(text.rectTransform);
        return text;
    }

    private static Text CreateText(RectTransform parent, string name, string content, int size, FontStyle style)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var text = go.AddComponent<Text>();
        text.font = _font;
        text.text = content;
        text.fontSize = size;
        text.fontStyle = style;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = Color.white;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        return text;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void Pad(RectTransform rect, float padding)
    {
        rect.offsetMin = new Vector2(padding, padding * 0.5f);
        rect.offsetMax = new Vector2(-padding, -padding * 0.5f);
    }

    private static GameObject FindRoot(string name) =>
        EditorSceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(g => g.name == name);

    // ───────────── 광장 거울 줄 (지시서 027) ─────────────

    private static readonly float[] MirrorRowX = { -4.4f, -2.2f, 0f, 2.2f, 4.4f };
    private const float MirrorPanelY = 2.25f; // 패널 1.85~2.65 m (거울 유리 0.4~1.6 m, 이름표 1.75 m 위)

    // 가운데는 원본 거울·패널을 옮기고, 나머지는 CharacterMirror_1~4 / CharacterSelectPanel_1~4로 복제한다.
    private static void PlaceMirrorRow()
    {
        foreach (var go in EditorSceneManager.GetActiveScene().GetRootGameObjects())
        {
            var isMirrorCopy = go.name.StartsWith("CharacterMirror_") && go.name != "CharacterMirror_Village";
            if (isMirrorCopy || go.name.StartsWith("CharacterSelectPanel_"))
            {
                Object.DestroyImmediate(go);
            }
        }

        var copy = 1;
        foreach (var x in MirrorRowX)
        {
            var mirrorPosition = new Vector3(x, 0f, PanelWallZ - 0.35f);
            var panelPosition = new Vector3(x, MirrorPanelY, PanelWallZ - 0.25f);
            if (Mathf.Approximately(x, 0f))
            {
                MoveRoot("CharacterMirror", mirrorPosition, Quaternion.LookRotation(Vector3.back));
                MoveRoot("CharacterSelectPanel", panelPosition, Quaternion.identity);
                continue;
            }

            PlaceMirror($"CharacterMirror_{copy}", mirrorPosition, Vector3.back);
            var panel = Object.Instantiate(FindRoot("CharacterSelectPanel"), panelPosition, Quaternion.identity);
            panel.name = $"CharacterSelectPanel_{copy}";
            copy++;
        }
    }

    // 손 카메라 안내: 스폰 동쪽에 혼자 선 판 (거울 줄과 겹치지 않게, 스폰 쪽을 본다)
    private static void BuildPhotoSign(Transform plaza, Material wall)
    {
        var center = new Vector3(8f, 1.6f, 6f);
        Block(plaza, "Sign_Photo_Board", center + new Vector3(0.08f, 0f, 0f), new Vector3(0.1f, 1.4f, 2.9f), wall);
        Block(plaza, "Sign_Photo_Post", new Vector3(center.x + 0.08f, 0.45f, center.z), new Vector3(0.12f, 0.9f, 0.12f), wall);
        Sign(plaza, "Sign_Photo", center, Vector3.left, 2.8f, 1.3f, "사진 찍기",
            "A 버튼(왼손잡이 X): 카메라 꺼내기·넣기\n트리거: 찰칵 · 그립: 셀카\n찍은 사진은 자리의 QR로 휴대폰에 받아요", 200, 100);
    }

    // 광장 둘레 거울·패널·스폰만 지금 World 씬에 다시 적용한다 (MCP에서 부름, 확인 창 없음). 다른 구역은 건드리지 않는다.
    public static void ApplyPlazaMirrorRow()
    {
        var scene = EditorSceneManager.GetActiveScene();
        _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        _uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

        // 원본 거울을 새 크기로 다시 만들면 복제본(마을 거울)도 새로 복제해야 크기가 맞는다
        var village = FindRoot("CharacterMirror_Village");
        var villagePose = village != null ? (village.transform.position, village.transform.forward) : (Vector3.zero, Vector3.zero);
        CharacterSetupBuilder.RefreshMirror();
        if (village != null)
        {
            Object.DestroyImmediate(village);
            PlaceMirror("CharacterMirror_Village", villagePose.Item1, villagePose.Item2);
        }

        PlaceMirrorRow();

        var plaza = FindRoot("Environment")?.transform.Find("CentralPlaza");
        if (plaza != null)
        {
            foreach (var name in new[] { "Sign_Photo", "Sign_Photo_Board", "Sign_Photo_Post" })
            {
                var old = plaza.Find(name);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }

            BuildPhotoSign(plaza, Mat("World_LobbyWall", new Color(0.55f, 0.65f, 0.8f)));
        }

        SetupSpawnPoints();

        var zones = Object.FindAnyObjectByType<WorldZones>();
        var environment = FindRoot("Environment");
        if (zones != null && environment != null)
        {
            var so = new SerializedObject(zones);
            SetZone(so.FindProperty("_zones").GetArrayElementAtIndex(0), "광장", new Bounds(), HubRoots(environment.transform), false);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[WorldBuilder] 광장 거울 줄 적용 (거울·패널 5개, 사진 안내판, 스폰, 광장 구역)");
    }

    /// <summary>
    /// 지금 World 씬에 장애물 레이스만 더한다 (지시서 024, 월드 전체를 다시 짓지 않음): 레이스 방·광장 입구를 다시 만들고,
    /// 입구 자리의 자연물을 치우고, 구역 3개(광장·경기장·레이스)를 다시 정한 뒤 저장한다. 여러 번 불러도 같다.
    /// </summary>
    public static void ApplyRaceRoom()
    {
        var scene = EditorSceneManager.GetActiveScene();
        _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        _uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        var environment = FindRoot("Environment")?.transform;
        var arenaRoom = FindRoot("ArenaRoom")?.transform;
        var zones = Object.FindAnyObjectByType<WorldZones>();
        if (environment == null || arenaRoom == null || zones == null)
        {
            Debug.LogError("[WorldBuilder] World 씬(Environment·ArenaRoom·WorldZones)이 열려 있지 않습니다.");
            return;
        }

        var oldRoom = FindRoot("RaceRoom");
        if (oldRoom != null) Object.DestroyImmediate(oldRoom);
        var oldGate = environment.Find("RaceGate");
        if (oldGate != null) Object.DestroyImmediate(oldGate.gameObject);

        // 레이스·미로 입구 자리의 자연물 (Build는 NatureKeepOut으로 처음부터 비운다)
        var nature = environment.Find("Nature");
        if (nature != null)
        {
            foreach (var child in nature.Cast<Transform>().ToArray())
            {
                var p = child.position;
                if (p.x > -26f && p.x < -16f && Mathf.Abs(p.z) > 6f && Mathf.Abs(p.z) < 14f)
                {
                    Object.DestroyImmediate(child.gameObject);
                }
            }
        }

        var raceRoom = BuildRaceRoom();
        BuildRaceGate(environment);
        var westSign = environment.Find("CentralPlaza/Sign_ToArena/Title");
        if (westSign != null) westSign.GetComponent<Text>().text = PlazaWestSign;
        var so = new SerializedObject(zones);
        SetRoomZones(so, environment, arenaRoom, raceRoom);
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[WorldBuilder] 장애물 레이스 방 적용 (레이스 방, 광장 입구, 구역 3개)");
    }

    // 레이스 방 내부만 교체한다 (지시서 052a). 광장 입구·자연물·미로·다른 구역 설정은 그대로 둔다.
    public static void ApplyRaceInterior()
    {
        var scene = EditorSceneManager.GetActiveScene();
        var race = FindRoot("RaceRoom");
        var zones = Object.FindAnyObjectByType<WorldZones>();
        if (Application.isPlaying || scene.isDirty || scene.path != "Assets/_Project/Scenes/World.unity" ||
            race == null || zones == null || zones.Zones.Count < 3 || zones.Zones[2].Kind != ZoneKind.Race)
            throw new System.InvalidOperationException("저장된 World 씬의 레이스 구역이 필요합니다.");

        _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        _uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        var newRace = BuildRaceRoom();
        newRace.SetSiblingIndex(race.transform.GetSiblingIndex());
        var serialized = new SerializedObject(zones);
        var list = serialized.FindProperty("_zones");
        SetZone(list.GetArrayElementAtIndex(2), "장애물 레이스", RaceZoneBounds, new[] { newRace }, false, ZoneKind.Race);
        serialized.ApplyModifiedPropertiesWithoutUndo();
        Object.DestroyImmediate(race);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new IOException("World 씬 저장 실패");
        EditorUtility.RequestScriptReload();
    }

    /// <summary>
    /// 저장된 World 씬에서 미로 방만 다시 짓는다 (지시서 054: 광장 입구·자연물·레이스는 그대로). 미로 구역 roots만 바꾸고 저장한다.
    /// </summary>
    /// <summary>배치 모드용: World 씬을 열고 ApplyMazeInterior (-executeMethod WorldBuilder.BatchApplyMazeInterior -quit)</summary>
    public static void BatchApplyMazeInterior()
    {
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/World.unity", OpenSceneMode.Single);
        ApplyMazeInterior();
        Debug.Log("[WorldBuilder] 미로 방 다시 짓기 완료");
    }

    public static void ApplyMazeInterior()
    {
        var scene = EditorSceneManager.GetActiveScene();
        var maze = FindRoot("MazeRoom");
        var zones = Object.FindAnyObjectByType<WorldZones>();
        if (Application.isPlaying || scene.isDirty || scene.path != "Assets/_Project/Scenes/World.unity" ||
            maze == null || zones == null || zones.Zones.Count != 4 || zones.Zones[3].Kind != ZoneKind.Maze)
            throw new System.InvalidOperationException("저장된 World 씬의 미로 구역이 필요합니다.");

        _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        _uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        var newMaze = BuildMazeRoom();
        newMaze.SetSiblingIndex(maze.transform.GetSiblingIndex());
        var serialized = new SerializedObject(zones);
        var list = serialized.FindProperty("_zones");
        SetZone(list.GetArrayElementAtIndex(3), "공포 미로", MazeZoneBounds, new[] { newMaze }, false, ZoneKind.Maze);
        serialized.ApplyModifiedPropertiesWithoutUndo();
        Object.DestroyImmediate(maze);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new IOException("World 씬 저장 실패");
        EditorUtility.RequestScriptReload();
    }

    // 두 방의 내부만 교체한다. 광장 포털·자연물·메뉴·다른 구역 설정은 그대로 둔다.
    public static void ApplyActivityInteriors()
    {
        var scene = EditorSceneManager.GetActiveScene();
        var race = FindRoot("RaceRoom");
        var maze = FindRoot("MazeRoom");
        var zones = Object.FindAnyObjectByType<WorldZones>();
        if (Application.isPlaying || scene.isDirty || scene.path != "Assets/_Project/Scenes/World.unity" ||
            race == null || maze == null || zones == null || zones.Zones.Count != 4 ||
            zones.Zones[2].Kind != ZoneKind.Race || zones.Zones[3].Kind != ZoneKind.Maze)
            throw new System.InvalidOperationException("저장된 World 씬의 레이스·미로 구역이 필요합니다.");

        _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        _uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        var newRace = BuildRaceRoom();
        var newMaze = BuildMazeRoom();
        var serialized = new SerializedObject(zones);
        var list = serialized.FindProperty("_zones");
        SetZone(list.GetArrayElementAtIndex(2), "장애물 레이스", RaceZoneBounds, new[] { newRace }, false, ZoneKind.Race);
        SetZone(list.GetArrayElementAtIndex(3), "공포 미로", MazeZoneBounds, new[] { newMaze }, false, ZoneKind.Maze);
        serialized.ApplyModifiedPropertiesWithoutUndo();
        Object.DestroyImmediate(race);
        Object.DestroyImmediate(maze);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new IOException("World 씬 저장 실패");
        EditorUtility.RequestScriptReload();
    }

    // 광장 구역에서 끄고 켤 루트: 환경 + 캐릭터 패널(복제 포함) + 거울
    private static Transform[] HubRoots(Transform environment) =>
        environment.gameObject.scene.GetRootGameObjects()
            .Where(g => g == environment.gameObject || g.TryGetComponent<CharacterSelectPanel>(out _) || g.TryGetComponent<CharacterPreview>(out _))
            .Select(g => g.transform).ToArray();

    private static void PlaceMirror(string name, Vector3 position, Vector3 forward)
    {
        var mirror = Object.Instantiate(FindRoot("CharacterMirror"), position, Quaternion.LookRotation(forward));
        mirror.name = name;
    }

    private static void MoveRoot(string name, Vector3 position, Quaternion rotation)
    {
        var go = FindRoot(name);
        if (go == null)
        {
            Debug.LogWarning($"[WorldBuilder] '{name}'이 씬에 없어 옮기지 못했습니다.");
            return;
        }

        go.transform.SetPositionAndRotation(position, rotation);
    }
}
