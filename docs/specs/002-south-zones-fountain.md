# 002 — 남쪽 구역 ④(점프맵 · 캐릭터 전시관 · 포토존) + 하늘 정원 분수

상태: 검토 완료

> **이어서 하기 (2026-10-26):** 첫 Codex 실행이 "Selected model is at capacity" 오류로 중간에 끊겼다. 작업 트리에 일부 구현이 남아 있다 (`WorldBuilder.cs`의 `BuildJumpMap`/`BuildGallery`/`BuildPhotoZone`·분수, `CharacterSetupBuilder.cs`, `CharacterGallery.cs`, `FountainWater.shader`). 처음부터 다시 쓰지 말고 `git diff`·새 파일을 읽어 지시서와 대조한 뒤 빠진 부분만 완성하고, 끝 보고를 `Library/Codex/002-south-zones-fountain.result.md`에 저장한다.

## 목표
남쪽 "준비 중" 부지 3곳을 실제 구역으로 채운다: 체크포인트가 있는 점프맵, 서버 캐릭터 1~20번이 받침대 위에 서 있는 전시관, 사진 찍기 좋은 포토존.
하늘 정원 가운데 분수(지금은 원기둥 3개 + 구)를 층층 수반 + 흐르는 물 + 물보라가 있는 그럴싸한 분수로 바꾼다.
모두 `WorldBuilder.Build`가 절차적으로 만든다 (다시 Build하면 같은 결과). 판타지 마을 콘셉트(RPGPP·Daniel·Polytope 에셋)를 따른다.

## 범위
- 수정할 파일:
  - `Assets/Editor/WorldBuilder.cs`
- 새로 만들 파일:
  - `Assets/_Project/Scripts/World/CharacterGallery.cs` (전시관 런타임)
  - `Assets/_Project/Art/Shaders/FountainWater.shader` (분수 물, 셰이더 이름 `JobExperience/FountainWater`)
- 건드리면 안 되는 것: `.unity`/`.prefab`/`.asset`/`.meta`(Build 실행 때 코드가 만드는 에셋은 괜찮음), `Packages/`, 공유 패키지, 기존 런타임 스크립트, 다른 구역(광장·트램폴린·하늘 탑의 분수 외 부분·아레나·마을·호수)의 배치·수치.

## 재사용할 기존 코드
- `WorldBuilder.cs`: `Block`(충돌 있는 정적 상자), `Decor`(충돌 없는 상자), `Prim`(원기둥·구), `Prop(parent, assetPath, pos, yaw, scale, solid)`(에셋 프리팹, 경로는 `.prefab` 없이), `Nature`, `Mat`, `GlassMat`, `GroundMat`, `Sign`, `SignText`, `Checkpoint`, `BuildJumpPad`, `PathStrip`, `GroundRect`, `TopOf`, `Range`, `SetArray`, 상수 `RpgRoot`, `ArmoryRoot`, `ArmoryProps`, `BenchYawOffset`.
- 하늘 탑 엘리베이터(`BuildSkyTower`)의 `MovingPlatform` 설정 방식(Rigidbody kinematic, Static 끔, `_travel`·`_waitTime`·`_travelTime`을 SerializedObject로) — 점프맵 움직이는 발판에 그대로.
- `BuildLake`의 `FallZone` 사용 방식 — 점프맵 물웅덩이.
- `Assets/_Project/Scripts/World/CharacterSelectPanel.cs`: 목록 5초 폴링(`CharacterService.Instance.LoadList`), 헤드리스 서버에서 끄기, `NetworkPlayer.Local` 확인 — 전시관이 같은 방식으로.
- `Assets/_Project/Scripts/Character/CharacterBinding.cs`: `new CharacterBinding(appearance, isAlive)`, `Load(id)`, `Load(CharacterBinding.NoCharacter)`, `Applied` 이벤트, `Dispose()`. 버전 갱신·캐시·Release는 이미 여기서 한다.
- `Assets/Editor/CharacterSetupBuilder.cs`: `CreateAvatar`(Character 프리팹 인스턴스 + 그림자 끔 + `AvatarBody`), `ConfigureAppearance`(AccessoryDatabase·skin renderers·boneRoot), 상수 `CharacterPrefabPath`·`DatabasePath`. 지금 `private`이면 `internal static`으로 바꿔 WorldBuilder에서 부른다 (이 파일 수정 허용, 그 두 메서드의 접근 한정자만).
- `Assets/_Project/Scripts/Character/AvatarAnimator.cs` (`SetTargets(head, left, right, feet)`): 손 목표가 멀면(추적 안 됨) 팔을 내리고, 서 있으면 숨쉬기·체중 이동 아이들. 전시 캐릭터도 이걸로 자연스러운 서 있는 자세를 만든다 (읽고 확인할 것: 손 목표를 머리 위치에 두면 "내린 팔"이 되는지 — `NetworkPlayer`/데스크톱 클라이언트가 "손을 머리에 둬 팔을 내린 자세"를 쓴다고 CLAUDE.md에 있음).
- 셰이더 작성 방식: `Assets/_Project/Art/Shaders/PaintSplatLiquid.shader`, `WorldGround.shader` (URP HLSL, Quest용 단순 패스, `#pragma multi_compile_instancing`, 단일 패스 스테레오 대응 매크로).

## 설계

### 0. 공통
- 남쪽 부지: x 중심 −24(점프맵) / 0(전시관) / 24(포토존), z −49 ~ −31 (중심 −40), 각 18×18. 북쪽 z −28에 동서 흙길이 이미 있다 (`BuildPlaza`). 각 부지 북쪽 가운데로 들어간다.
- `BuildPlots`를 지우고 `BuildJumpMap`, `BuildGallery`, `BuildPhotoZone`으로 바꾼다 (`Build`에서 같은 자리 호출). 부모 오브젝트 이름 `JumpMap`, `Gallery`, `PhotoZone`.
- 기존 단색 부지 바닥 `World_*Floor` 판은 없앤다. 바닥은 Terrain: 전시관·포토존 바닥은 `GroundRect(1, ...)`(광장 돌 섞인 흙)로, 부지 입구 길은 `PathStrip(…, 3f)`로 z −28 길에서 각 부지 북쪽 끝(z −31)까지.
- 광장 남쪽 안내판 `Sign_ToSouth` 본문 "준비 중이에요" → "점프 코스 · 친구 캐릭터 구경 · 사진 찍기". 파일 맨 위 `/// 배치` 주석, `Build`의 완료 로그에서 "준비 중" 표현을 실제 내용으로.
- `NatureKeepOut`의 세 부지 칸은 그대로 둔다.
- 모든 소품은 기존과 같이 `Prop()` (그림자 끔·정적 배칭·작은 소품 LOD 컬링이 자동). 새 단색 머티리얼은 `Mat("World_…", color)`.
- Quest 성능: 새로 추가하는 소품은 구역당 대략 60개 이하, 실시간 라이트 추가 금지, 파티클은 분수에만.

### 1. 점프맵 (x −24, z −40)
판타지 "물 위 징검다리" 코스. 부지 대부분은 얕은 물웅덩이(빠지면 마지막 체크포인트로), 시작은 북쪽 가운데.
- 물: `Decor`로 부지 안쪽 16×14 판 (x −32~−16, z −48~−34) 윗면 y 0.03, 머티리얼 `World_GardenWater`(호수와 같은 물, `Mat("World_GardenWater", new Color(0.4f, 0.72f, 0.95f))`). 둘레는 낮은 돌 테두리(`Block` 0.3 높이·0.4 폭, 머티리얼 `World_GardenStone`) — 북쪽 가운데 출발 데크 자리만 비운다. 그 안 `FallZone` (중심 y 0.4, 높이 0.8, 물 크기와 같게) — 테두리 위·출발 데크 위는 FallZone 밖.
- 출발 데크: 북쪽 가운데 (x −24, z −33) 4×2 m, 높이 0.4 나무색 `Block`(`World_Deck`), 바로 위 `Checkpoint(... "출발!")`, 데크 앞 땅에 안내판 `Sign`("점프 코스", "왼손 트리거로 점프!\n물에 빠지면 체크포인트로 돌아가요\n깃발까지 가 보자").
- 코스 (북 → 남 → 북으로 S자, 높이는 0.4에서 최고 2.4 m까지 천천히 올라간다). 발판 사이 수평 간격 1.2~1.8 m, 높이 차 한 번에 0.5 m 이하 (PlayerLocomotion 점프로 넘을 수 있는 정도 — `PlayerLocomotion`의 점프 높이를 읽고 그 70 % 이하로 맞춘다). 순서:
  1. 둥근 돌 징검다리 6개 (`Prim` 원기둥 지름 1.2, 윗면 0.4→0.9, 돌색, 충돌 있음).
  2. 통나무 다리 2개 (좁은 `Block` 0.6 폭 × 3 m, 나무색, 윗면 1.1·1.3) — 그 끝에 중간 체크포인트 섬 1 (3×3, 윗면 1.4, `Checkpoint("절반 왔어요!")`).
  3. 움직이는 발판 1개: 섬 1 → 섬 2 사이 4 m 간격을 좌우(x)로 오가는 2×2 발판 (`MovingPlatform`, `_travel` 4 m, `_waitTime` 1.5, `_travelTime` 3). 문(`_gatesAtStart/_End`)·글자는 비운다.
  4. 섬 2 (3×3, 윗면 1.6) → 계단식 나무 상자 발판 5개 (`Block` 1×1, 윗면 1.9→2.4 지그재그).
  5. 골인 탑 (3×3, 윗면 2.4) + `Checkpoint("골인! 최고예요")` + 깃발(RPGPP `Props/Banners/rpgpp_lt_banner_01a` 를 탑 위에) + 내려오는 길: 골인 탑에서 출발 데크 쪽 땅으로 이어지는 `BuildJumpPad`(target = 출발 데크 앞 땅 위 빈 Transform, 지름 1.4) 하나.
- 구역 장식: 둘레 바깥에 RPGPP 바위·풀꽃, Daniel 횃불 4개(부지 모서리), 출발 데크 옆 벤치 1개.
- 전체 수치(좌표)는 위 조건을 지키면 Codex가 정한다. 발판끼리·물 테두리와 겹치지 않게, 모든 발판이 부지(x −33~−15, z −49~−31) 안.

### 2. 캐릭터 전시관 (x 0, z −40)
열린 판타지 전시 정원. 서버 캐릭터 ID 1~20(=학생 PC 번호)이 받침대 위에 서 있고 이름표가 붙는다.
- 배치: 가운데 남북 통로(폭 3 m)를 두고 양옆(동·서)에 받침대 10개씩, 각 줄은 2열(앞열 x ±2.6, 뒷열 x ±5.6, 뒷열 받침대가 0.3 m 더 높다), 줄마다 z −33 ~ −47 사이 5칸 간격 3.2 m. 받침대는 통로 쪽(가운데)을 본다. 번호: 서쪽 1~10, 동쪽 11~20, 북쪽부터.
- 받침대: 돌 원기둥 (`Prim` 지름 1.4, 높이 0.5 / 뒷열 0.8, 충돌 있음) + 위 테두리 얇은 원판(진한 색). 받침대 앞쪽(통로 쪽) 아래에 작은 이름표 Canvas(`SignText` 방식, 0.9×0.25 m, 글자 36) — 내용은 런타임이 채운다.
- 전시 캐릭터 한 명 (`Gallery/Slot_{id}`):
  - 루트 = 받침대 윗면 중심, 방향 = 통로를 본다.
  - `CharacterSetupBuilder.CreateAvatar(root, head)`로 아바타를 만들고, 루트에 `CharacterAppearance` + `ConfigureAppearance`.
  - 목표 Transform: `Head`(루트 기준 (0, 1.3, 0) — AvatarBody가 높이로 크기를 정하므로 플레이어 기본 눈높이 1.3 m와 같게), `Feet`(루트 위치), 손 목표 2개(팔을 내린 자세가 나오는 위치 — 위 재사용 항목 참고). `AvatarBody._feetTarget` 연결, `AvatarAnimator` 추가 + `SetTargets`.
  - 그림자 끔은 CreateAvatar가 한다. `AvatarHitboxes`·물감 관련은 붙이지 않는다.
- 런타임 `CharacterGallery` (`JobExperienceWorld.World`, `Gallery` 루트에 하나):
  ```csharp
  [Serializable] public class Slot { public int id; public CharacterAppearance appearance; public AvatarAnimator animator; public Text label; }
  [SerializeField] private Slot[] _slots;
  [SerializeField] private float _activeDistance = 30f; // 이 기기 플레이어가 전시관 중심에서 이 안일 때만 캐릭터를 받는다
  ```
  - 헤드리스 서버(`IsServer && !IsClient`)면 비활성 (CharacterSelectPanel과 같게).
  - `NetworkPlayer.Local`이 없거나 거리 밖이면 "비활성 상태": 모든 슬롯 `Load(NoCharacter)` → 캐릭터 숨김(`SetVisualsHidden(true)`), animator 끔, 이름표 "{id}번". 텍스처는 CharacterBinding이 Release.
  - 활성 상태: 5초마다 `LoadList`. 목록에 있는 id면 `Load(id)` + 이름표 "{id}번 {name}"(name이 비면 "{id}번"), 캐릭터 보임·animator 켬. 목록에 없으면 숨김 + "{id}번 · 아직 없어요". 목록을 못 받으면 지금 상태 유지.
  - 캐릭터는 `Applied`(null이 아닌) 뒤에만 보이게 한다 (기본 텍스처 캐릭터가 잠깐 보이지 않게).
  - `OnDestroy`에서 모든 binding `Dispose`. 정적 상태 없음.
- WorldBuilder가 `_slots`를 SerializedObject로 채운다.
- 구역 장식: 입구(북쪽 z −31)에 Daniel `EntranceArch` + 그 위/옆 안내판(`Sign` "캐릭터 전시관", "친구들이 칠한 캐릭터를 구경해요\n번호 = 자리 번호"), 통로 양옆 Daniel 화로 4개, 남쪽 끝 가운데 큰 RPGPP 깃발 2개, 받침대 사이 RPGPP 꽃·화분, 뒷열 뒤쪽 (x ±7.8)에 낮은 RPGPP 나무 울타리 줄 (`FenceAlong`).

### 3. 포토존 (x 24, z −40)
"사진 찍고 가요" 꽃 정원. 앉아서도 예쁘게 나오게 배경을 눈높이~3 m에 모은다.
- 메인 배경 (남쪽 가운데, z −46 근처, 북쪽을 본다): 큰 나무 액자 — `Block` 4개로 만든 4.2 × 3 m 프레임(두께 0.25, 나무색, 충돌 있음) 안은 비우고, 액자 뒤 1 m에 꽃벽(`Block` 6 × 3.4 m 진한 초록 + 앞면에 RPGPP 꽃 프리팹을 격자로 20개 남짓, 충돌 없음) → 액자 너머 꽃벽이 보인다. 액자 위 `SignText` "직업체험 VR 월드 ♥" (큰 글자). 액자 앞 바닥에 "여기 서요" 발자국 표시(`Decor` 얇은 노란 원판 2개 + 작은 글자).
- 보조 포토 스팟 2곳 (동·서쪽, 서로 마주 보지 않게 북쪽 비스듬히):
  - 서쪽: 꽃 아치(Daniel `EntranceArch` + 둘레 RPGPP 꽃·덤불) + 벤치 1개(아치 아래에서 앉아 찍기).
  - 동쪽: "왕좌" — 큰 Daniel 의자(`Chair`) 1.6배 스케일 + 양옆 RPGPP 깃발 + 앞에 상자·통 소품(Daniel `Chest`, `Vase`).
- 바닥 가운데에 촬영 방법 안내판 (`Sign` "포토존", "Meta 버튼 + 트리거: 사진 찍기\n친구랑 같이 서 보세요!"), 입구 북쪽.
- 둘레: RPGPP 나무 울타리(입구 3 m 비움), 모서리에 Daniel 횃불, 빈 곳에 꽃·화분.

### 4. 하늘 정원 분수 (`BuildSkyTower`의 "가운데 분수" 부분만 교체, 중심 `fountain = (BridgeX, HighY, gardenZ)`)
층층 돌 분수 + 움직이는 물. 원래 `Fountain_Basin`(지름 3.6)과 같은 바닥 크기(바깥 반지름 1.8)를 넘지 않게 (꽃밭 위치는 그대로).
- 아래 수반: 돌 테두리 링 = 12각형 (`Block` 12조각, 바깥 반지름 1.8, 높이 0.55, 두께 0.28, 조각마다 원 둘레 방향으로 회전, 충돌 있음) + 테두리 위 얇은 갓돌(조금 밝은 돌, 충돌 없음) + 바닥 원판(`Prim`, 충돌 없음, 테두리 안 y +0.05).
- 가운데 기둥: `Prim` 원기둥 지름 0.45 높이 1.1 (돌) + 중간 수반(지름 1.5, 두께 0.15, 윗면 y +1.15) + 위 작은 수반(지름 0.8, 두께 0.12, 윗면 y +1.75) + 그 위 꽃봉오리 장식 구(지름 0.22).
- 물 메시는 코드로 만들어 `Assets/_Project/Art/Meshes/Fountain_*.asset`에 저장 (다시 Build하면 덮어쓰기):
  - 수면 원판 3장 (아래 반지름 1.5 at y +0.42, 중간 0.68 at +1.17, 위 0.34 at +1.77): 원판 메시(가운데 1점 + 둘레 32점, UV = xz/지름 + 0.5).
  - 물 커튼 2개: 중간 수반 가장자리 → 아래 수면, 위 수반 가장자리 → 중간 수면으로 떨어지는 열린 원뿔대 띠 (위 반지름 = 수반 반지름 + 0.02, 아래 반지름 + 0.12 바깥으로 벌어짐, 둘레 32칸, 세로 6칸, 위→아래로 살짝 바깥 휘는 곡선, UV.y는 위 0 → 아래 1, 양면).
  - 꼭대기 물줄기: 위 장식에서 0.5 m 솟는 가는 원뿔(바닥 반지름 0.05, 둘레 12칸), UV.y 아래 0 → 위 1.
- 셰이더 `JobExperience/FountainWater` (URP, Transparent, ZWrite Off, Cull Off, 한 패스, 텍스처 없음):
  - `_ShallowColor`, `_DeepColor`, `_FoamColor`, `_Mode`(0 = 수면, 1 = 흐르는 물), `_FlowSpeed`, `_Alpha`.
  - 수면: UV 중심 거리로 시간에 따라 퍼지는 동심 물결(정점은 안 움직이고 색·가짜 법선만) + 가장자리 쪽 밝은 띠, 메인 라이트 방향으로 반짝이는 하이라이트(`GetMainLight`), 시야각 프레넬로 가장자리 투명도 감소.
  - 흐르는 물: UV.y를 `_Time.y * _FlowSpeed`로 흘려 세로 줄무늬 노이즈(해시 기반 값 노이즈 2개 겹침) → 밝은 물줄기/투명한 틈, 아래 끝(UV.y > 0.85) 흰 거품, 위 끝 페이드.
  - 단일 패스 인스턴스 스테레오 매크로 (`UNITY_VERTEX_INPUT_INSTANCE_ID`, `UNITY_VERTEX_OUTPUT_STEREO`, `UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX` 등) 필수 (Quest).
  - 머티리얼 2개: `World_FountainSurface`(_Mode 0), `World_FountainFall`(_Mode 1). `GetOrCreateShaderMaterial` 사용.
- 물보라: 위 물줄기 끝에서 `ParticleSystem` 하나 (`Fountain_Spray`, 최대 60, 초당 40, 수명 0.9, 위로 2 m/s 원뿔 15°, 중력 1, 크기 0.04~0.07, 흰 파랑, 렌더러 Billboard, 머티리얼 = URP `Universal Render Pipeline/Particles/Unlit` 알파 블렌드 머티리얼 `World_FountainSpray`(코드로 생성, Surface Type Transparent 키워드·프로퍼티 설정), 그림자 끔, 충돌 없음, `playOnAwake`·loop) + 아래 수면 둘레 튀김 파티클 하나 (`Fountain_Splash`, 최대 40, 커튼 바닥 반지름 링에서 위로 0.6 m/s, 수명 0.5).
- 수반 안 장식: 수면 아래 바닥에 작은 RPGPP `rocks_tiny`·`rock_small` 4개 (충돌 없음), 테두리 바깥 둘레에 RPGPP 꽃 6개.
- 오브젝트 이름은 `Fountain_…` 접두사, 부모는 `SkyTower/Fountain` (새 빈 오브젝트). 물·파티클은 Static 아님(배칭 대상 아님).

## 완료 조건
- [ ] 컴파일 오류 없음 (에디터·런타임 모두)
- [ ] `WorldBuilder.Build(false)` 한 번으로 세 구역 + 새 분수가 생기고 `Plots` 오브젝트·`World_*Floor` 판이 없다
- [ ] 점프맵 모든 발판이 점프 높이 조건을 지키고, 물에 빠지면 체크포인트로 돌아간다 (FallZone)
- [ ] `CharacterGallery`: 서버 없이 Play해도 오류 로그 없음, 헤드리스 서버에서 꺼짐, 바인딩 Dispose
- [ ] 셰이더: URP + 싱글 패스 인스턴스 스테레오 매크로, 텍스처 없음
- [ ] CLAUDE.md는 고치지 않는다 (Claude Code가 갱신)

## Claude Code가 할 확인
- `refresh_unity` → `read_console`(Error) → `WorldBuilder.Build(false)` 실행 → 콘솔 확인
- 씬 카메라로 세 구역·분수 스크린샷 확인, 발판 간격·높이 확인
- 캐릭터 서버 + Host Play로 전시관에 샘플 캐릭터가 서는지 확인
- CLAUDE.md "체험 월드" 갱신
