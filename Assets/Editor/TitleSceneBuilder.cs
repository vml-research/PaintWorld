using JobExperienceWorld.UI;
using System.IO;
using System.Linq;
using JobExperienceWorld.Character;
using JobExperienceWorld.Paint;
using JobExperienceWorld.Title;
using Oculus.Interaction.Editor.QuickActions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// <summary>
/// 타이틀 씬(Assets/_Project/Scenes/Title.unity)을 만든다 — 지시서 013.
/// TestScene을 복사해 VR 리그·UI 레이(Pointable Canvas Module)만 남기고, 어두운 무대·로고·캐릭터 목록·미리보기·설정·시작 판을 세운다.
/// 보는 사람은 원점(눈높이 1.3 m)에서 +z를 본다. 다시 실행하면 새로 만든다 (손으로 고친 내용은 사라짐).
/// </summary>
public static class TitleSceneBuilder
{
    private const string SourceScenePath = "Assets/_Project/Scenes/TestScene.unity";
    public const string TitleScenePath = "Assets/_Project/Scenes/Title.unity";
    private const string LogoPath = "Assets/_Project/Art/Title/TitleLogo.png";
    private const string SplatMaterialPath = "Assets/_Project/Art/Materials/Paint_SplatLiquid.mat";
    private const string MaterialFolder = "Assets/_Project/Art/Materials";
    private const float EyeHeight = 1.3f;
    private static readonly Vector3 Eye = new Vector3(0f, EyeHeight, 0f);
    private static readonly Vector3 PedestalCenter = new Vector3(0f, 0f, 2.4f);
    private const float PedestalHeight = 0.3f;

    // 남길 루트: VR 리그(프리팹 인스턴스)와 UI 레이 입력(EventSystem + PointableCanvasModule)
    private static readonly string[] KeepRoots = { "OVRCameraRig", "Pointable Canvas Module" };

    private static Font _font;
    private static Sprite _uiSprite;

    [MenuItem("Tools/Setup/Build Title Scene")]
    public static void Build() => Build(true);

    // askToReplace=false: 확인 창 없이 다시 만든다 (MCP·스크립트용)
    public static void Build(bool askToReplace)
    {
        if (askToReplace && File.Exists(TitleScenePath) &&
            !EditorUtility.DisplayDialog("Title Scene", $"{TitleScenePath} 를 다시 만듭니다. 이 씬에서 직접 고친 내용은 사라집니다.", "다시 만들기", "취소"))
        {
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        // 이미 있으면 파일만 덮어써 .meta(GUID)를 유지한다
        if (File.Exists(TitleScenePath))
        {
            File.Copy(SourceScenePath, TitleScenePath, true);
            AssetDatabase.ImportAsset(TitleScenePath, ImportAssetOptions.ForceUpdate);
        }
        else if (!AssetDatabase.CopyAsset(SourceScenePath, TitleScenePath))
        {
            Debug.LogError($"[TitleSceneBuilder] {SourceScenePath} 복사 실패");
            return;
        }

        var scene = EditorSceneManager.OpenScene(TitleScenePath, OpenSceneMode.Single);
        _font = UiFeedback.Regular;
        _uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

        foreach (var root in scene.GetRootGameObjects().Where(g => !KeepRoots.Contains(g.name)).ToArray())
        {
            Object.DestroyImmediate(root);
        }

        var rig = Object.FindAnyObjectByType<OVRCameraRig>(FindObjectsInactive.Include);
        if (rig == null)
        {
            Debug.LogError("[TitleSceneBuilder] OVRCameraRig가 없습니다.");
            return;
        }

        WorldBuilder.DisableTeleport();
        rig.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        SetupDarkness(rig);

        var stageRoot = new GameObject("TitleStage");
        var stage = stageRoot.AddComponent<TitleStage>();
        var splatAreas = BuildStage(stageRoot.transform);
        var turntable = BuildPreview(stageRoot.transform, out var appearance, out var animator);
        BuildLogo(stageRoot.transform);
        var fade = BuildFade(rig);

        var stageSo = new SerializedObject(stage);
        stageSo.FindProperty("_rig").objectReferenceValue = rig;
        stageSo.FindProperty("_eyeHeight").floatValue = EyeHeight;
        stageSo.FindProperty("_splatMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(SplatMaterialPath);
        SetArray(stageSo.FindProperty("_splatAreas"), splatAreas);
        stageSo.FindProperty("_turntable").objectReferenceValue = turntable;
        stageSo.FindProperty("_fadeQuad").objectReferenceValue = fade;
        stageSo.ApplyModifiedPropertiesWithoutUndo();

        var menu = stageRoot.AddComponent<TitleMenu>();
        var menuSo = new SerializedObject(menu);
        menuSo.FindProperty("_stage").objectReferenceValue = stage;
        menuSo.FindProperty("_previewAppearance").objectReferenceValue = appearance;
        menuSo.FindProperty("_previewAnimator").objectReferenceValue = animator;
        menuSo.FindProperty("_previewCenter").objectReferenceValue = turntable;
        BuildListPanel(stageRoot.transform, menuSo);
        BuildReadyPanel(stageRoot.transform, menuSo);
        menuSo.FindProperty("_previewLabel").objectReferenceValue =
            Panel(stageRoot.transform, "PreviewLabel", PedestalCenter + new Vector3(0f, 0.5f, -0.85f), 1.6f, 0.4f, false) // 받침대 앞 (머리 위면 로고를 가린다)
                .AddText("Text", "캐릭터를 골라 주세요", 56, FontStyle.Bold, Vector2.zero, Vector2.one);
        menuSo.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        SetBuildScenes();
        AssetDatabase.SaveAssets();
        Debug.Log($"[TitleSceneBuilder] {TitleScenePath} 생성 완료. Build Settings: Title(0) · World(1)");

        // 닫힌 씬의 OVRCameraRig 콜백이 남지 않게 (WorldBuilder와 같은 이유)
        EditorUtility.RequestScriptReload();
    }

    /// <summary>Build Settings: Title(0)·World(1)만 켜고 나머지는 끈다. WorldBuilder도 이것을 부른다.</summary>
    public static void SetBuildScenes()
    {
        const string worldPath = "Assets/_Project/Scenes/World.unity";
        var first = new[] { TitleScenePath, worldPath }.Where(File.Exists).Select(p => new EditorBuildSettingsScene(p, true));
        var others = EditorBuildSettings.scenes
            .Where(s => s.path != TitleScenePath && s.path != worldPath)
            .Select(s => new EditorBuildSettingsScene(s.path, false));
        EditorBuildSettings.scenes = first.Concat(others).ToArray();
    }

    // ───────────────────────────── 무대 ─────────────────────────────

    // 하늘·안개 없이 검은 배경, 아주 어두운 환경광. 원래 방향광은 지우고 스포트 조명만 쓴다.
    private static void SetupDarkness(OVRCameraRig rig)
    {
        RenderSettings.skybox = null;
        RenderSettings.fog = false;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.07f, 0.07f, 0.1f);
        RenderSettings.sun = null;

        foreach (var camera in rig.GetComponentsInChildren<Camera>(true))
        {
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.01f, 0.01f, 0.02f, 1f);
            EditorUtility.SetDirty(camera);
        }
    }

    // 반환: 물감 자국을 찍을 면 (뒷벽·바닥)
    private static Transform[] BuildStage(Transform parent)
    {
        var floorMat = Mat("Title_Floor", new Color(0.07f, 0.07f, 0.09f));
        var wallMat = Mat("Title_Wall", new Color(0.09f, 0.09f, 0.12f));
        var pedestalMat = Mat("Title_Pedestal", new Color(0.22f, 0.22f, 0.26f));

        Prim(parent, "Floor", PrimitiveType.Cube, new Vector3(0f, -0.05f, 2f), new Vector3(14f, 0.1f, 12f), floorMat);
        Prim(parent, "BackWall", PrimitiveType.Cube, new Vector3(0f, 3.5f, 6.1f), new Vector3(16f, 7f, 0.2f), wallMat);
        Prim(parent, "Pedestal", PrimitiveType.Cylinder, PedestalCenter + Vector3.up * (PedestalHeight / 2f),
            new Vector3(1.3f, PedestalHeight / 2f, 1.3f), pedestalMat);

        // 받침대를 비추는 스포트 조명 + 로고를 비추는 약한 조명 (그림자 없음, Quest 비용 최소)
        SpotLight(parent, "PedestalSpot", PedestalCenter + new Vector3(0f, 4.2f, -1.2f), PedestalCenter + Vector3.up * 1f, 55f, 12f, new Color(1f, 0.93f, 0.85f));
        SpotLight(parent, "WallSpot", new Vector3(0f, 0.3f, 2f), new Vector3(0f, 4f, 6f), 80f, 6f, new Color(0.75f, 0.8f, 1f));

        // 캐릭터 셰이더(Wonju/CharacterPaint)는 메인(방향) 조명과 환경광만 받아 스포트로는 어둡다.
        // 앞 위에서 약한 방향광을 둔다 (어두운 바닥·벽은 거의 그대로).
        var key = new GameObject("KeyLight");
        key.transform.SetParent(parent, false);
        key.transform.rotation = Quaternion.LookRotation(new Vector3(0.35f, -0.6f, 1f));
        var keyLight = key.AddComponent<Light>();
        keyLight.type = LightType.Directional;
        keyLight.intensity = 1.1f;
        keyLight.color = new Color(1f, 0.95f, 0.88f);
        keyLight.shadows = LightShadows.None;
        RenderSettings.sun = keyLight;

        // -forward = 보는 사람 쪽, localScale x·y = 찍을 범위
        var wall = new GameObject("SplatArea_Wall").transform;
        wall.SetParent(parent, false);
        wall.SetPositionAndRotation(new Vector3(0f, 3.4f, 5.99f), Quaternion.LookRotation(Vector3.forward));
        wall.localScale = new Vector3(13f, 5.5f, 1f);
        var floor = new GameObject("SplatArea_Floor").transform;
        floor.SetParent(parent, false);
        floor.SetPositionAndRotation(new Vector3(0f, 0f, 4f), Quaternion.LookRotation(Vector3.down, Vector3.forward));
        floor.localScale = new Vector3(11f, 3.5f, 1f);
        return new[] { wall, floor };
    }

    // 받침대 위 미리보기: 전시관 슬롯과 같은 구성(머리·발·손 목표 + AvatarBody + AvatarAnimator 아이들). 반환: 도는 받침 루트
    private static Transform BuildPreview(Transform parent, out CharacterAppearance appearance, out AvatarAnimator animator)
    {
        var turntable = new GameObject("PreviewTurntable").transform;
        turntable.SetParent(parent, false);
        turntable.SetPositionAndRotation(PedestalCenter + Vector3.up * PedestalHeight, Quaternion.LookRotation(Vector3.back));
        var head = new GameObject("Head").transform;
        head.SetParent(turntable, false);
        head.localPosition = Vector3.up * 1.3f;
        var feet = new GameObject("Feet").transform;
        feet.SetParent(turntable, false);
        var left = new GameObject("LeftHand").transform;
        left.SetParent(turntable, false);
        left.localPosition = head.localPosition; // 머리와 같으면 손 추적 없음 → 내린 팔
        var right = new GameObject("RightHand").transform;
        right.SetParent(turntable, false);
        right.localPosition = head.localPosition;

        var avatar = CharacterSetupBuilder.CreateAvatar(turntable, head);
        appearance = turntable.gameObject.AddComponent<CharacterAppearance>();
        CharacterSetupBuilder.ConfigureAppearance(appearance, avatar);
        var body = new SerializedObject(avatar.GetComponent<AvatarBody>());
        body.FindProperty("_feetTarget").objectReferenceValue = feet;
        body.ApplyModifiedPropertiesWithoutUndo();

        // AvatarBody는 눈이 얼굴 앞쪽이라 몸을 머리 목표보다 _eyeForwardOffset × 스케일만큼 뒤에 둔다.
        // 그대로면 받침이 돌 때 몸이 중심 둘레를 돌므로, 머리·손 목표를 그만큼 앞으로 당겨 몸 중심을 받침 중심에 맞춘다.
        // (AvatarBody.Awake와 같은 식으로 스케일을 구한다)
        var headBone = Wonju.CharacterShared.CharacterContract.FindBone(avatar.transform, "Head");
        if (headBone != null)
        {
            var restEye = Mathf.Max(0.1f, avatar.transform.InverseTransformPoint(headBone.position).y * body.FindProperty("_eyeHeightRatio").floatValue);
            var scale = Mathf.Clamp(head.localPosition.y / restEye, body.FindProperty("_minScale").floatValue, body.FindProperty("_maxScale").floatValue);
            var forwardOffset = body.FindProperty("_eyeForwardOffset").floatValue * scale;
            head.localPosition += Vector3.forward * forwardOffset;
            left.localPosition = head.localPosition;
            right.localPosition = head.localPosition;
        }
        animator = avatar.gameObject.AddComponent<AvatarAnimator>();
        animator.SetTargets(head, left, right, feet);
        animator.enabled = false;
        appearance.SetVisualsHidden(true);
        return turntable;
    }

    // 뒷벽 위 로고: 이미지가 있으면 이미지, 없으면 글자마다 물감 색을 입힌 굵은 글씨
    private static void BuildLogo(Transform parent)
    {
        // 눈(1.3 m)에서 보면 받침대 위 캐릭터 머리가 뒷벽 y 2.8 m 근처를 가리므로 로고는 그 위에 둔다.
        var panel = Panel(parent, "Logo", new Vector3(0f, 4.2f, 5.9f), 6f, 2.6f, false, Vector3.back);
        var logo = ImportLogoSprite();
        if (logo != null)
        {
            var image = new GameObject("Image", typeof(RectTransform)).AddComponent<Image>();
            image.rectTransform.SetParent(panel.Rect, false);
            Stretch(image.rectTransform);
            image.sprite = logo;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return; // 이미지 로고에는 부제를 붙이지 않는다 (캐릭터 머리에 가려진다)
        }
        else
        {
            const string title = "PAINT SURVIVOR";
            var colored = string.Concat(title.Select((c, i) => c == ' ' ? " " :
                $"<color=#{ColorUtility.ToHtmlStringRGB(PaintPalette.Colors[(i * 5) % PaintPalette.Count])}>{c}</color>"));
            var text = panel.AddText("Text", colored, 300, FontStyle.Bold, new Vector2(0f, 0.3f), Vector2.one);
            text.supportRichText = true;
            text.gameObject.AddComponent<Outline>().effectDistance = new Vector2(6f, -6f);
        }

        var subtitle = panel.AddText("Subtitle", "내가 칠한 캐릭터로 물감 세상에 들어가요", 90, FontStyle.Bold, Vector2.zero, new Vector2(1f, 0.3f));
        subtitle.color = UiPalette.TextMuted;
    }

    // 로고 PNG(sprite-gen으로 만든 투명 로고)를 UI 스프라이트로 가져온다. 없으면 null → 글자 로고.
    private static Sprite ImportLogoSprite()
    {
        if (AssetImporter.GetAtPath(LogoPath) is not TextureImporter importer)
        {
            return null;
        }

        if (importer.textureType != TextureImporterType.Sprite || importer.mipmapEnabled || importer.maxTextureSize < 2048)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.maxTextureSize = 2048;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(LogoPath);
    }

    // 눈앞을 덮는 검은 판 (World로 넘어갈 때 TitleStage가 서서히 불투명하게)
    internal static Renderer BuildFade(OVRCameraRig rig, string name = "TitleFade")
    {
        var path = $"{MaterialFolder}/Title_Fade.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            AssetDatabase.CreateAsset(material, path);
        }

        material.SetColor("_BaseColor", new Color(0f, 0f, 0f, 0f));
        material.SetFloat("_Surface", 1f);
        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_ZWrite", 0f);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.renderQueue = 4000;
        EditorUtility.SetDirty(material);

        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = name;
        Object.DestroyImmediate(quad.GetComponent<Collider>());
        quad.transform.SetParent(rig.centerEyeAnchor, false);
        quad.transform.localPosition = new Vector3(0f, 0f, 0.2f);
        quad.transform.localScale = new Vector3(2f, 2f, 1f);
        var renderer = quad.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        quad.SetActive(false);
        return renderer;
    }

    // ───────────────────────────── 판 ─────────────────────────────

    // 왼쪽: 캐릭터 목록 (4열 × 5줄 = 20명) + 서버 상태
    private static void BuildListPanel(Transform parent, SerializedObject menu)
    {
        var panel = Panel(parent, "CharacterListPanel", new Vector3(-1.4f, 1.25f, 2.1f), 1.4f, 1.25f, true);
        panel.AddText("Title", "내 캐릭터 고르기", 72, FontStyle.Bold, new Vector2(0f, 0.87f), Vector2.one);
        var status = panel.AddText("Status", "서버 연결 중...", 40, FontStyle.Normal, new Vector2(0f, 0.78f), new Vector2(1f, 0.87f));
        status.supportRichText = true;

        var grid = new GameObject("Grid", typeof(RectTransform)).GetComponent<RectTransform>();
        grid.SetParent(panel.Rect, false);
        grid.anchorMin = Vector2.zero;
        grid.anchorMax = new Vector2(1f, 0.78f);
        grid.offsetMin = new Vector2(30f, 20f);
        grid.offsetMax = new Vector2(-30f, -10f);
        var layout = grid.gameObject.AddComponent<GridLayoutGroup>();
        layout.cellSize = new Vector2(320f, 165f);
        layout.spacing = new Vector2(12f, 12f);
        layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        layout.constraintCount = 4;
        layout.childAlignment = TextAnchor.UpperCenter;

        var template = MakeButton(grid, "ButtonTemplate", "-", 40, Vector2.zero, Vector2.one, UiPalette.Raised);
        template.gameObject.SetActive(false);

        menu.FindProperty("_listRoot").objectReferenceValue = grid;
        menu.FindProperty("_buttonTemplate").objectReferenceValue = template;
        menu.FindProperty("_statusText").objectReferenceValue = status;
        panel.AddRay();
    }

    // 오른쪽: 설정·안내·시작
    private static void BuildReadyPanel(Transform parent, SerializedObject menu)
    {
        var panel = Panel(parent, "ReadyPanel", new Vector3(1.35f, 1.25f, 2.1f), 1.1f, 1.25f, true);
        panel.AddText("Title", "준비", 72, FontStyle.Bold, new Vector2(0f, 0.87f), Vector2.one);
        var blue = UiPalette.Raised;
        var leftHanded = MakeButton(panel.Rect, "LeftHandedButton", "왼손잡이: 꺼짐", 48, new Vector2(0.06f, 0.72f), new Vector2(0.94f, 0.85f), blue);
        var vignette = MakeButton(panel.Rect, "VignetteButton", "멀미 방지: 중", 48, new Vector2(0.06f, 0.57f), new Vector2(0.94f, 0.70f), blue);
        var hint = panel.AddText("Hint", "B 버튼: 시점 다시 맞추기\n☰ 버튼: 설정 (들어가서도 바꿀 수 있어요)", 34, FontStyle.Normal,
            new Vector2(0.04f, 0.40f), new Vector2(0.96f, 0.56f));
        hint.color = UiPalette.TextMuted;
        var start = MakeButton(panel.Rect, "StartButton", "캐릭터를 먼저 골라요", 64, new Vector2(0.06f, 0.17f), new Vector2(0.94f, 0.38f), UiPalette.Positive);
        var noCharacter = MakeButton(panel.Rect, "NoCharacterButton", "캐릭터 없이 입장", 34, new Vector2(0.2f, 0.03f), new Vector2(0.8f, 0.14f), UiPalette.Surface);

        menu.FindProperty("_leftHandedButton").objectReferenceValue = leftHanded;
        menu.FindProperty("_leftHandedLabel").objectReferenceValue = leftHanded.GetComponentInChildren<Text>();
        menu.FindProperty("_vignetteButton").objectReferenceValue = vignette;
        menu.FindProperty("_vignetteLabel").objectReferenceValue = vignette.GetComponentInChildren<Text>();
        menu.FindProperty("_startButton").objectReferenceValue = start;
        menu.FindProperty("_startLabel").objectReferenceValue = start.GetComponentInChildren<Text>();
        menu.FindProperty("_noCharacterButton").objectReferenceValue = noCharacter;
        panel.AddRay();
    }

    private readonly struct PanelRef
    {
        public readonly RectTransform Rect;

        public PanelRef(RectTransform rect) => Rect = rect;

        public Text AddText(string name, string content, int size, FontStyle style, Vector2 min, Vector2 max)
        {
            var text = new GameObject(name, typeof(RectTransform)).AddComponent<Text>();
            text.rectTransform.SetParent(Rect, false);
            text.rectTransform.anchorMin = min;
            text.rectTransform.anchorMax = max;
            text.rectTransform.offsetMin = new Vector2(20f, 5f);
            text.rectTransform.offsetMax = new Vector2(-20f, -5f);
            text.font = style == FontStyle.Bold ? UiFeedback.Bold : _font;
            text.text = content;
            text.fontSize = size;
            text.fontStyle = FontStyle.Normal;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = UiPalette.Text;
            text.raycastTarget = false;
            text.supportRichText = true;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        public void AddRay()
        {
            try
            {
                QuickActionsAPI.AddRayCanvasInteraction(Rect.gameObject);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[TitleSceneBuilder] {Rect.name} Ray Canvas 추가 실패: {e.Message}");
            }
        }
    }

    /// <summary>월드 공간 판 (1 m = 1000 px). facing이 없으면 눈(원점 위 1.3 m)을 바라본다.</summary>
    private static PanelRef Panel(Transform parent, string name, Vector3 position, float width, float height, bool background, Vector3? facing = null)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        go.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;
        go.AddComponent<GraphicRaycaster>();
        var rect = (RectTransform)go.transform;
        rect.sizeDelta = new Vector2(width * 1000f, height * 1000f);
        rect.localScale = Vector3.one * 0.001f;
        // Canvas는 +z 쪽에서 읽히므로 forward = 보는 사람 반대쪽
        var toViewer = facing ?? (Eye - position);
        toViewer.y = facing.HasValue ? toViewer.y : 0f;
        rect.SetPositionAndRotation(position, Quaternion.LookRotation(-toViewer.normalized));

        if (background)
        {
            var bg = new GameObject("Background", typeof(RectTransform)).AddComponent<Image>();
            bg.rectTransform.SetParent(rect, false);
            Stretch(bg.rectTransform);
            bg.sprite = _uiSprite;
            bg.type = Image.Type.Sliced;
            bg.color = UiPalette.Bg;
            bg.raycastTarget = false;
        }

        return new PanelRef(rect);
    }

    private static Button MakeButton(RectTransform parent, string name, string label, int size, Vector2 min, Vector2 max, Color color)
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
        image.color = color;
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        UiFeedback.Attach(button);
        var text = new PanelRef(rect).AddText("Label", label, size, FontStyle.Bold, Vector2.zero, Vector2.one);
        if (name == "StartButton") text.color = UiPalette.OnFill;
        text.rectTransform.offsetMin = new Vector2(10f, 4f);
        text.rectTransform.offsetMax = new Vector2(-10f, -4f);
        return button;
    }

    // ───────────────────────────── 도우미 ─────────────────────────────

    private static Material Mat(string name, Color color) => TestSceneBuilder.GetOrCreateMaterial(name, color);

    private static GameObject Prim(Transform parent, string name, PrimitiveType type, Vector3 position, Vector3 scale, Material material)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(position, Quaternion.identity);
        go.transform.localScale = scale;
        Object.DestroyImmediate(go.GetComponent<Collider>()); // 걸어 다니지 않는 무대라 충돌이 필요 없다
        var renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        go.isStatic = true;
        return go;
    }

    private static void SpotLight(Transform parent, string name, Vector3 position, Vector3 target, float angle, float intensity, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(target - position));
        var light = go.AddComponent<Light>();
        light.type = LightType.Spot;
        light.spotAngle = angle;
        light.range = 10f;
        light.intensity = intensity;
        light.color = color;
        light.shadows = LightShadows.None;
    }

    private static void SetArray(SerializedProperty property, Object[] values)
    {
        property.arraySize = values.Length;
        for (var i = 0; i < values.Length; i++)
        {
            property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
