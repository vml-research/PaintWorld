using System.Linq;
using JobExperienceWorld.Character;
using JobExperienceWorld.Network;
using JobExperienceWorld.World;
using Oculus.Interaction.Editor.QuickActions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// 런타임 캐릭터 로딩 구성: 플레이어 프리팹의 아바타(공유 패키지 Character) + CharacterAppearance,
/// 씬의 캐릭터 선택 패널과 캐릭터 거울. 여러 번 실행해도 안전하다.
/// 캐릭터 모델·장식·AccessoryDatabase는 페인팅 팀 공유 패키지(com.wonju.character-shared)의 것을 그대로 쓴다.
/// </summary>
public static class CharacterSetupBuilder
{
    private const string SharedPackage = "Packages/com.wonju.character-shared/Runtime";
    private const string CharacterPrefabPath = SharedPackage + "/Prefabs/Character.prefab";
    private const string DatabasePath = SharedPackage + "/AccessoryDatabase.asset";
    private const string PlayerPrefabPath = "Assets/_Project/Prefabs/NetworkPlayer.prefab";
    private const string MaterialFolder = "Assets/_Project/Art/Materials";
    private const string StencilMaskShader = "JobExperience/MirrorStencilMask";
    private const string DepthClearShader = "JobExperience/MirrorDepthClear";
    private const string MirrorFeatureName = "MirrorReflection";
    private const int MirrorStencilRef = 64; // MirrorStencilMask.shader의 _StencilRef 기본값과 같아야 한다
    private const string AvatarName = "Avatar";
    private static readonly string[] TrackedParts = { "Head", "LeftHand", "RightHand" };

    // WorldBuilder.Build가 호출한다 (메뉴 없음).
    public static void Apply()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(CharacterPrefabPath) == null)
        {
            Debug.LogError($"[CharacterSetupBuilder] {CharacterPrefabPath} 가 없습니다. Packages/manifest.json의 com.wonju.character-shared (../3D_Paninting) 경로를 확인하세요.");
            return;
        }

        SetupPlayerPrefab();

        var reflectionLayer = EnsureLayer(CharacterPreview.ReflectionLayerName);
        SetupMirrorRendererFeature(reflectionLayer);

        var scene = EditorSceneManager.GetActiveScene();
        SetupSelectPanel();
        SetupPreview(reflectionLayer);
        SetupEditorServerIp();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();

        Debug.Log($"[CharacterSetupBuilder] {scene.path} 에 캐릭터 구성 완료");
    }

    /// <summary>
    /// 플레이어 프리팹: 추적용 Head/LeftHand/RightHand의 임시 비주얼을 지우고, 루트 아래에 공유 캐릭터 아바타(머리를 따라가는 몸)를 둔다.
    /// </summary>
    public static void SetupPlayerPrefab()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath) == null)
        {
            Debug.LogWarning($"[CharacterSetupBuilder] {PlayerPrefabPath} 가 없습니다.");
            return;
        }

        var root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
        try
        {
            foreach (var partName in TrackedParts)
            {
                var visual = root.transform.Find(partName + "/Visual");
                if (visual != null)
                {
                    Object.DestroyImmediate(visual.gameObject);
                }
            }

            var avatar = root.transform.Find(AvatarName);
            if (avatar == null)
            {
                avatar = CreateAvatar(root.transform, root.transform.Find("Head"));
            }

            if (!root.TryGetComponent<JobExperienceWorld.Paint.PaintPlayerState>(out _))
            {
                root.AddComponent<JobExperienceWorld.Paint.PaintPlayerState>(); // 색·HP·잉크
            }

            if (!root.TryGetComponent<JobExperienceWorld.Paint.PlayerPaintGun>(out _))
            {
                root.AddComponent<JobExperienceWorld.Paint.PlayerPaintGun>(); // 물감총 아레나
            }

            var feet = GetOrCreateFeet(root.transform);
            var bodySo = new SerializedObject(avatar.GetComponent<AvatarBody>());
            bodySo.FindProperty("_feetTarget").objectReferenceValue = feet;
            bodySo.ApplyModifiedPropertiesWithoutUndo();

            // 코드 애니메이션(팔 IK·걷기·머리) + 물감 몸 판정
            var animator = avatar.TryGetComponent<AvatarAnimator>(out var existingAnimator)
                ? existingAnimator
                : avatar.gameObject.AddComponent<AvatarAnimator>();
            animator.SetTargets(root.transform.Find("Head"), root.transform.Find("LeftHand"), root.transform.Find("RightHand"), feet);
            EditorUtility.SetDirty(animator);
            if (!avatar.TryGetComponent<JobExperienceWorld.Paint.AvatarHitboxes>(out _))
            {
                avatar.gameObject.AddComponent<JobExperienceWorld.Paint.AvatarHitboxes>();
            }

            EnsureHitboxLayer();

            var appearance = root.TryGetComponent<CharacterAppearance>(out var existing)
                ? existing
                : root.AddComponent<CharacterAppearance>();
            ConfigureAppearance(appearance, avatar);

            var playerSo = new SerializedObject(root.GetComponent<NetworkPlayer>());
            playerSo.FindProperty("_appearance").objectReferenceValue = appearance;
            playerSo.FindProperty("_feet").objectReferenceValue = feet;
            playerSo.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // 발(이동 리그 루트) 위치: 머리·손처럼 NetworkTransform(Owner 권한, 월드 좌표)으로 동기화한다. 위치만 보낸다.
    // 아바타가 다리·탑 위나 점프 중에도 실제 발 높이에 서도록 AvatarBody가 쓴다.
    private static Transform GetOrCreateFeet(Transform root)
    {
        var feet = root.Find("Feet");
        if (feet == null)
        {
            feet = new GameObject("Feet").transform;
            feet.SetParent(root, false);
        }

        var nt = feet.TryGetComponent<Unity.Netcode.Components.NetworkTransform>(out var existing)
            ? existing
            : feet.gameObject.AddComponent<Unity.Netcode.Components.NetworkTransform>();
        nt.AuthorityMode = Unity.Netcode.Components.NetworkTransform.AuthorityModes.Owner;
        nt.InLocalSpace = false;
        nt.SyncRotAngleX = false;
        nt.SyncRotAngleY = false;
        nt.SyncRotAngleZ = false;
        nt.SyncScaleX = false;
        nt.SyncScaleY = false;
        nt.SyncScaleZ = false;
        return feet;
    }

    // 공유 패키지 Character 프리팹 인스턴스 + AvatarBody. headTarget은 parent의 직계 자식이어야 한다.
    internal static Transform CreateAvatar(Transform parent, Transform headTarget)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterPrefabPath);
        var avatar = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        avatar.name = AvatarName;
        avatar.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);

        foreach (var r in avatar.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // Quest: 실시간 그림자 최소화
        }

        var body = avatar.AddComponent<AvatarBody>();
        var bodySo = new SerializedObject(body);
        bodySo.FindProperty("_headTarget").objectReferenceValue = headTarget;
        bodySo.ApplyModifiedPropertiesWithoutUndo();
        return avatar.transform;
    }

    internal static void ConfigureAppearance(CharacterAppearance appearance, Transform avatar)
    {
        var skinRenderers = avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        var so = new SerializedObject(appearance);
        so.FindProperty("_accessoryDatabase").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<Wonju.CharacterShared.AccessoryDatabase>(DatabasePath);
        so.FindProperty("_boneRoot").objectReferenceValue = avatar;
        var renderersProp = so.FindProperty("_skinRenderers");
        renderersProp.arraySize = skinRenderers.Length;
        for (var i = 0; i < skinRenderers.Length; i++)
        {
            renderersProp.GetArrayElementAtIndex(i).objectReferenceValue = skinRenderers[i];
        }

        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // 월드 공간 캐릭터 선택 패널(캐러셀: 이전 작게 · 지금 크게 · 다음 작게) + Ray 인터랙션.
    // 예전 버전(버튼 목록)이 있으면 지우고 다시 만든다. 위치는 WorldBuilder가 MoveRoot로 옮긴다.
    private static void SetupSelectPanel()
    {
        var existing = Object.FindAnyObjectByType<CharacterSelectPanel>(FindObjectsInactive.Include);
        if (existing != null)
        {
            if (existing.transform.Find("Current/Inner/Hint") != null)
            {
                return;
            }

            Object.DestroyImmediate(existing.gameObject);
        }

        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

        var canvasGo = new GameObject("CharacterSelectPanel", typeof(RectTransform));
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvasGo.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;
        canvasGo.AddComponent<GraphicRaycaster>();

        var canvasRect = (RectTransform)canvasGo.transform;
        canvasRect.sizeDelta = new Vector2(1200f, 800f);
        canvasRect.localScale = Vector3.one * 0.001f; // 1.2m x 0.8m
        canvasRect.SetPositionAndRotation(new Vector3(0f, 1.5f, 1.8f), Quaternion.identity);

        var background = CreateImage("Background", canvasRect, sprite, new Color(0.1f, 0.12f, 0.16f, 0.92f));
        Stretch(background.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        var title = CreateText("Title", canvasRect, font, "캐릭터 선택", 56, TextAnchor.MiddleLeft);
        Stretch(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(40f, -110f), new Vector2(-300f, -20f));

        var status = CreateText("Status", canvasRect, font, "", 34, TextAnchor.MiddleLeft);
        status.color = new Color(0.8f, 0.85f, 0.9f);
        Stretch(status.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(40f, -170f), new Vector2(-40f, -110f));

        var refresh = CreateButton("RefreshButton", canvasRect, font, sprite, "새로고침");
        Stretch((RectTransform)refresh.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-280f, -100f), new Vector2(-40f, -30f));

        // 가운데 큰 카드 (지금 내 캐릭터, 누를 수 없음)
        var current = CreateImage("Current", canvasRect, sprite, new Color(0.95f, 0.75f, 0.25f));
        Stretch(current.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-260f, 40f), new Vector2(260f, 590f));
        current.raycastTarget = false;
        var currentInner = CreateImage("Inner", current.rectTransform, sprite, new Color(0.16f, 0.2f, 0.3f));
        Stretch(currentInner.rectTransform, Vector2.zero, Vector2.one, new Vector2(8f, 8f), new Vector2(-8f, -8f));
        currentInner.raycastTarget = false;
        var currentText = CreateText("Label", currentInner.rectTransform, font, "?", 120, TextAnchor.MiddleCenter);
        currentText.fontStyle = FontStyle.Bold;
        Stretch(currentText.rectTransform, Vector2.zero, Vector2.one, new Vector2(20f, 90f), new Vector2(-20f, -20f));
        var hint = CreateText("Hint", currentInner.rectTransform, font, "", 30, TextAnchor.MiddleCenter);
        hint.color = new Color(0.8f, 0.85f, 0.9f);
        Stretch(hint.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(20f, 20f), new Vector2(-20f, 80f));

        // 양옆 작은 카드 (누르면 그 캐릭터로)
        var previous = CreateButton("Previous", canvasRect, font, sprite, "◀");
        Stretch((RectTransform)previous.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(40f, 140f), new Vector2(300f, 490f));
        var next = CreateButton("Next", canvasRect, font, sprite, "▶");
        Stretch((RectTransform)next.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-300f, 140f), new Vector2(-40f, 490f));
        foreach (var side in new[] { previous, next })
        {
            ((Image)side.targetGraphic).color = new Color(0.25f, 0.35f, 0.55f);
            var label = side.GetComponentInChildren<Text>();
            label.fontSize = 44;
            label.color = new Color(0.85f, 0.9f, 0.95f);
        }

        var panel = canvasGo.AddComponent<CharacterSelectPanel>();
        var so = new SerializedObject(panel);
        so.FindProperty("_previousButton").objectReferenceValue = previous;
        so.FindProperty("_nextButton").objectReferenceValue = next;
        so.FindProperty("_currentText").objectReferenceValue = currentText;
        so.FindProperty("_hintText").objectReferenceValue = hint;
        so.FindProperty("_refreshButton").objectReferenceValue = refresh;
        so.FindProperty("_statusText").objectReferenceValue = status;
        so.ApplyModifiedPropertiesWithoutUndo();

        try
        {
            QuickActionsAPI.AddRayCanvasInteraction(canvasGo);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[CharacterSetupBuilder] Ray Canvas 인터랙션 추가 실패, 수동으로 추가하세요: {e.Message}");
        }
    }

    // 패널 오른쪽의 거울. 거울 속 아바타는 플레이어와 같은 공유 캐릭터 + AvatarBody라 같은 장식 규칙이 적용된다.
    // 예전 버전(마네킹 스탠드, 스텐실 마스크·아바타 없는 거울)이 있으면 지우고 다시 만든다.
    // 거울 크기. 바꾸면 다음 빌드 때 예전 크기 거울을 지우고 다시 만든다.
    // 광장 거울 줄 위에 캐릭터 패널을 두려고 낮춤 (지시서 027). 평면거울은 키의 절반이면 온몸이 비친다 (눈높이 1.3 m → 0.65~1.35 m 필요)
    private const float MirrorWidth = 1.5f, MirrorBottom = 0.4f, MirrorTop = 1.6f;

    /// <summary>원본 거울(CharacterMirror)만 최신 크기·구성으로 맞춘다 (WorldBuilder.ApplyPlazaMirrorRow).</summary>
    public static void RefreshMirror() => SetupPreview(EnsureLayer(CharacterPreview.ReflectionLayerName));

    private static void SetupPreview(int reflectionLayer)
    {
        var existing = EditorSceneManager.GetActiveScene().GetRootGameObjects()
            .FirstOrDefault(go => go.name == "CharacterMirror")?.GetComponent<CharacterPreview>();
        if (existing != null)
        {
            var glassOld = existing.transform.Find("Glass");
            var sizeOk = glassOld != null && Mathf.Approximately(glassOld.localScale.x, MirrorWidth) && Mathf.Approximately(glassOld.localScale.y, MirrorTop - MirrorBottom);
            if (sizeOk && existing.HasAvatar && existing.transform.Find("StencilMask") != null && existing.transform.Find("DepthClear") != null && existing.transform.Find("Backdrop") != null)
            {
                return;
            }

            Object.DestroyImmediate(existing.gameObject);
            AssetDatabase.DeleteAsset("Assets/_Project/Art/Materials/Preview_Stand.mat"); // 예전 스탠드 전용
        }

        var frameMat = TestSceneBuilder.GetOrCreateMaterial("Mirror_Frame", new Color(0.35f, 0.25f, 0.15f));
        var glassMat = GetOrCreateGlassMaterial();

        // 루트 = 거울면. forward가 스폰 포인트 쪽(사람이 서는 쪽)을 향한다.
        var root = new GameObject("CharacterMirror");
        var position = new Vector3(1.4f, 0f, 1.6f);
        var lookAt = new Vector3(0f, 0f, -0.4f); // 스폰 포인트 반원의 중심 근처
        root.transform.SetPositionAndRotation(position, Quaternion.LookRotation(lookAt - position));

        // 프레임 (폭 1.5m, 높이 2.4m, 바닥에서 0.1m)
        const float width = MirrorWidth, bottom = MirrorBottom, top = MirrorTop, bar = 0.06f, depth = 0.06f;
        var frameParts = new[]
        {
            ("Frame_Left", new Vector3(-(width + bar) / 2f, (bottom + top) / 2f, 0f), new Vector3(bar, top - bottom + bar * 2f, depth)),
            ("Frame_Right", new Vector3((width + bar) / 2f, (bottom + top) / 2f, 0f), new Vector3(bar, top - bottom + bar * 2f, depth)),
            ("Frame_Top", new Vector3(0f, top + bar / 2f, 0f), new Vector3(width, bar, depth)),
            ("Frame_Bottom", new Vector3(0f, bottom - bar / 2f, 0f), new Vector3(width, bar, depth)),
            ("Frame_Base", new Vector3(0f, 0.02f, 0f), new Vector3(width + bar * 2f, 0.04f, 0.4f)),
        };

        foreach (var (name, localPosition, scale) in frameParts)
        {
            var part = CreateVisual(root.transform, name, PrimitiveType.Cube, frameMat);
            part.transform.localPosition = localPosition;
            part.transform.localScale = scale;
            GameObjectUtility.SetStaticEditorFlags(part, StaticEditorFlags.BatchingStatic);
        }

        // 살짝 푸른 반투명 유리. Quad 앞면이 거울 앞(+z) 쪽을 향하도록 180도 회전.
        var glass = CreateVisual(root.transform, "Glass", PrimitiveType.Quad, glassMat);
        glass.transform.localPosition = new Vector3(0f, (bottom + top) / 2f, 0f);
        glass.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        glass.transform.localScale = new Vector3(width, top - bottom, 1f);

        var backdrop = CreateVisual(root.transform, "Backdrop", PrimitiveType.Cube,
            TestSceneBuilder.GetOrCreateMaterial("Mirror_Backdrop", new Color(0.52f, 0.74f, 0.88f)));
        backdrop.transform.localPosition = glass.transform.localPosition - Vector3.forward * 0.03f;
        backdrop.transform.localScale = new Vector3(width, top - bottom, 0.04f);

        // 유리와 같은 영역에 스텐실만 쓰는 마스크. 거울 속 아바타는 이 영역 안에서만 그려진다.
        var mask = CreateVisual(root.transform, "StencilMask", PrimitiveType.Quad, GetOrCreateMirrorMaterial("Mirror_StencilMask", StencilMaskShader));
        mask.transform.SetLocalPositionAndRotation(glass.transform.localPosition, glass.transform.localRotation);
        mask.transform.localScale = glass.transform.localScale;

        // 마스크 영역의 깊이를 비워, 거울이 벽에 붙어 있어도 거울 속 아바타(거울면 뒤)가 벽에 가리지 않게 한다.
        var depthClear = CreateVisual(root.transform, "DepthClear", PrimitiveType.Quad, GetOrCreateMirrorMaterial("Mirror_DepthClear", DepthClearShader));
        depthClear.transform.SetLocalPositionAndRotation(glass.transform.localPosition, glass.transform.localRotation);
        depthClear.transform.localScale = glass.transform.localScale;

        // 반사 공간: z를 뒤집어 거울 앞의 포즈를 그대로 넣으면 거울 뒤에 좌우가 뒤집힌 모습으로 보인다.
        var reflection = new GameObject("Reflection").transform;
        reflection.SetParent(root.transform, false);
        reflection.localScale = new Vector3(1f, 1f, -1f);

        // 거울 속 머리 타깃. 기본 자세 = 거울 앞 1m에서 거울을 바라보는 사람 (접속 전 표시용).
        var headTarget = new GameObject("HeadTarget").transform;
        headTarget.SetParent(reflection, false);
        headTarget.SetLocalPositionAndRotation(new Vector3(0f, 1.3f, 1.0f), Quaternion.Euler(0f, 180f, 0f));
        var avatar = CreateAvatar(reflection, headTarget);

        foreach (var t in reflection.GetComponentsInChildren<Transform>(true))
        {
            t.gameObject.layer = reflectionLayer;
        }

        var appearance = root.AddComponent<CharacterAppearance>();
        ConfigureAppearance(appearance, avatar);

        // 거울 위 이름표. Canvas는 forward 방향으로 보는 사람에게 읽히므로 180도 회전.
        var labelCanvasGo = new GameObject("NameLabel", typeof(RectTransform));
        labelCanvasGo.transform.SetParent(root.transform, false);
        labelCanvasGo.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        var labelRect = (RectTransform)labelCanvasGo.transform;
        labelRect.sizeDelta = new Vector2(1000f, 120f);
        labelRect.localScale = Vector3.one * 0.001f;
        labelRect.localPosition = new Vector3(0f, top + 0.15f, 0f);
        labelRect.localRotation = Quaternion.Euler(0f, 180f, 0f);

        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var label = CreateText("Text", labelRect, font, "", 64, TextAnchor.MiddleCenter);
        Stretch(label.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        var preview = root.AddComponent<CharacterPreview>();
        var previewSo = new SerializedObject(preview);
        previewSo.FindProperty("_appearance").objectReferenceValue = appearance;
        previewSo.FindProperty("_nameLabel").objectReferenceValue = label;
        previewSo.FindProperty("_reflectionRoot").objectReferenceValue = reflection;
        previewSo.FindProperty("_head").objectReferenceValue = headTarget;
        previewSo.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Material GetOrCreateMirrorMaterial(string name, string shaderName)
    {
        var path = $"{MaterialFolder}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null)
        {
            return material;
        }

        material = new Material(Shader.Find(shaderName));
        material.SetFloat("_StencilRef", MirrorStencilRef);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    /// <summary>TagManager의 빈 사용자 레이어(8~31)에 등록하고 인덱스를 돌려준다. 이미 있으면 그 인덱스.</summary>
    // 물감 몸 판정 레이어: 레이(물감 공)에만 걸리고 어떤 콜라이더와도 부딪히지 않는다 (플레이어 이동·잡기를 막지 않게).
    private static void EnsureHitboxLayer()
    {
        var layer = EnsureLayer(JobExperienceWorld.Paint.AvatarHitboxes.LayerName);
        for (var i = 0; i < 32; i++)
        {
            Physics.IgnoreLayerCollision(layer, i, true);
        }
    }

    private static int EnsureLayer(string layerName)
    {
        var existing = LayerMask.NameToLayer(layerName);
        if (existing >= 0)
        {
            return existing;
        }

        var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var layers = tagManager.FindProperty("layers");
        for (var i = 8; i < layers.arraySize; i++)
        {
            var element = layers.GetArrayElementAtIndex(i);
            if (string.IsNullOrEmpty(element.stringValue))
            {
                element.stringValue = layerName;
                tagManager.ApplyModifiedPropertiesWithoutUndo();
                Debug.Log($"[CharacterSetupBuilder] 레이어 {i} '{layerName}' 추가");
                return i;
            }
        }

        throw new System.InvalidOperationException($"빈 레이어가 없어 '{layerName}'을 추가할 수 없습니다.");
    }

    /// <summary>
    /// 모든 URP Renderer(Mobile/PC)에서 반사 레이어를 기본 패스에서 빼고,
    /// 거울 스텐실 영역에서만 그리는 RenderObjects 피처를 추가한다.
    /// </summary>
    private static void SetupMirrorRendererFeature(int reflectionLayer)
    {
        var layerBit = 1 << reflectionLayer;

        foreach (var guid in AssetDatabase.FindAssets("t:UniversalRendererData"))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.StartsWith("Assets/"))
            {
                continue;
            }

            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
            renderer.opaqueLayerMask &= ~layerBit;
            renderer.transparentLayerMask &= ~layerBit;

            if (!renderer.rendererFeatures.Any(f => f != null && f.name == MirrorFeatureName))
            {
                var feature = ScriptableObject.CreateInstance<RenderObjects>();
                feature.name = MirrorFeatureName;
                var settings = feature.settings;
                settings.passTag = MirrorFeatureName;
                settings.Event = RenderPassEvent.AfterRenderingOpaques;
                settings.filterSettings.RenderQueueType = RenderQueueType.Opaque;
                settings.filterSettings.LayerMask = layerBit;
                settings.stencilSettings.overrideStencilState = true;
                settings.stencilSettings.stencilReference = MirrorStencilRef;
                settings.stencilSettings.stencilCompareFunction = CompareFunction.Equal;
                settings.stencilSettings.passOperation = StencilOp.Keep;
                settings.stencilSettings.failOperation = StencilOp.Keep;
                settings.stencilSettings.zFailOperation = StencilOp.Keep;

                AssetDatabase.AddObjectToAsset(feature, renderer);
                renderer.rendererFeatures.Add(feature);
                SyncRendererFeatureMap(renderer);
                Debug.Log($"[CharacterSetupBuilder] {path} 에 '{MirrorFeatureName}' 렌더러 피처 추가");
            }

            renderer.SetDirty();
            EditorUtility.SetDirty(renderer);
        }

        AssetDatabase.SaveAssets();
    }

    // URP는 피처 목록과 m_RendererFeatureMap(서브 에셋 localId)이 짝이 맞아야 한다.
    private static void SyncRendererFeatureMap(ScriptableRendererData renderer)
    {
        var so = new SerializedObject(renderer);
        var map = so.FindProperty("m_RendererFeatureMap");
        map.arraySize = renderer.rendererFeatures.Count;
        for (var i = 0; i < renderer.rendererFeatures.Count; i++)
        {
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(renderer.rendererFeatures[i], out _, out long localId);
            map.GetArrayElementAtIndex(i).longValue = localId;
        }

        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // URP Unlit 반투명 머티리얼 (유리용).
    private static Material GetOrCreateGlassMaterial()
    {
        var path = $"{MaterialFolder}/Mirror_Glass.mat";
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
        material.SetColor("_BaseColor", new Color(0.75f, 0.85f, 1f, 0.12f));
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static GameObject CreateVisual(Transform parent, string name, PrimitiveType shape, Material material)
    {
        var visual = GameObject.CreatePrimitive(shape);
        visual.name = name;
        Object.DestroyImmediate(visual.GetComponent<Collider>());
        visual.transform.SetParent(parent, false);
        var renderer = visual.GetComponent<Renderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return visual;
    }

    // 에디터 테스트 시 NGO 접속과 캐릭터 HTTP가 로컬 서버(127.0.0.1)를 쓰도록 한다. 이미 값이 있으면 유지.
    private static void SetupEditorServerIp()
    {
        var bootstrap = Object.FindAnyObjectByType<NetworkBootstrap>();
        if (bootstrap == null)
        {
            Debug.LogWarning("[CharacterSetupBuilder] 씬에 NetworkBootstrap이 없습니다 (TestScene.unity의 NetworkManager 확인).");
            return;
        }

        var so = new SerializedObject(bootstrap);
        var ipProp = so.FindProperty("_editorServerIpOverride");
        if (string.IsNullOrWhiteSpace(ipProp.stringValue))
        {
            ipProp.stringValue = "127.0.0.1";
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    private static Image CreateImage(string name, RectTransform parent, Sprite sprite, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var image = go.AddComponent<Image>();
        image.sprite = sprite;
        image.type = Image.Type.Sliced;
        image.color = color;
        return image;
    }

    private static Text CreateText(string name, RectTransform parent, Font font, string content, int size, TextAnchor alignment)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var text = go.AddComponent<Text>();
        text.font = font;
        text.text = content;
        text.fontSize = size;
        text.alignment = alignment;
        text.color = Color.white;
        text.raycastTarget = false;
        return text;
    }

    private static Button CreateButton(string name, RectTransform parent, Font font, Sprite sprite, string label)
    {
        var image = CreateImage(name, parent, sprite, new Color(0.25f, 0.45f, 0.8f));
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;

        var text = CreateText("Label", image.rectTransform, font, label, 36, TextAnchor.MiddleCenter);
        Stretch(text.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        return button;
    }

    private static void Stretch(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
    }
}
