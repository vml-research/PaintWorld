# 013 — 타이틀 화면 (입장 전 준비)

상태: 완료
<!-- 담당: Claude / Codex / 누구나. 검토: 필요 / 생략 (필요면 구현 완료 → 다른 에이전트가 검토 완료) -->
담당: Claude
검토: 생략

## 목표
앱을 켜면 바로 광장에 떨어지는 대신, 어두운 무대의 타이틀에서 캐릭터·설정을 고르고 "시작"으로 광장에 들어간다.
주 목적은 입장 전 준비(캐릭터 선택·왼손잡이·멀미 방지·서버 연결 확인), 부 목적은 첫인상(로고 + 물감 연출).

사용자 결정 (2026-11-15):
- 캐릭터는 타이틀에서 서버 목록으로 고른다. 광장 `CharacterSelectPanel`에서도 계속 바꿀 수 있다.
- 배경은 어두운 무대 + 물감 연출.
- 별도 `Title` 씬 → "시작" → `World` 씬 로드.

범위 밖 (다음에 따로 설계): 물감총 아레나를 별도 방으로 분리하고 `World`는 광장 허브로.

## 범위
- 새로 만들 파일:
  - `Assets/_Project/Scripts/Title/TitleMenu.cs` — 목록·선택·설정·시작 흐름
  - `Assets/_Project/Scripts/Title/TitleStage.cs` — 시점 맞추기, 데스크톱 마우스 입력, 물감 연출, 미리보기 회전
  - `Assets/_Project/Scripts/Network/LocalPlayerChoice.cs` — 타이틀 선택을 World로 넘기는 정적 값
  - `Assets/Editor/TitleSceneBuilder.cs` — `Tools/Setup/Build Title Scene`
  - `Assets/_Project/Scenes/Title.unity` (빌더 생성물)
- 수정할 파일:
  - `NetworkBootstrap.cs` — 서버 역할 판정을 정적으로 공개
  - `NetworkPlayer.cs` — 소유자 스폰 때 `LocalPlayerChoice` 적용, `SelectCharacter`가 값 갱신
  - `WorldBuilder.SetAsFirstBuildScene` — Title(0)·World(1) 둘 다 활성
- 건드리면 안 되는 것: 공유 패키지, World 레이아웃, 물감 코드, 다른 에이전트의 미커밋 ProjectSettings 변경.

## 재사용할 기존 코드
- `CharacterService.LoadList` (HTTP 목록, NGO 불필요, DontDestroyOnLoad)
- `CharacterBinding` + `CharacterAppearance` (미리보기 입히기, `Dispose`로 해제)
- `CharacterSetupBuilder.CreateAvatar/ConfigureAppearance` + `AvatarAnimator.SetTargets` (전시관 슬롯과 같은 아이들 자세)
- `ControlSettings.LeftHanded/NextVignetteLevel` (정적, 씬 로드 후에도 유지)
- `Paint_SplatLiquid.mat` (`JobExperience/PaintSplatLiquid`), `PaintPalette.Colors`, `PaintSfx`
- `QuickActionsAPI.AddRayCanvasInteraction` (VR 레이 UI)

## 설계
- 역할: `NetworkBootstrap.IsServerLaunch()`(커맨드라인 `-server`, batchmode, 에디터 강제 역할 Server)이면 타이틀은 즉시 World를 불러온다. Host·Client는 타이틀 표시. World를 직접 열고 Play하면 지금과 같다.
- 서버 상태: `/api/characters` 성공 = "서버 연결됨", 실패 = "서버 연결 중…" 5초마다 재시도. 목록을 한 번도 못 받은 채 10초가 지나면 "캐릭터 없이 입장" 버튼을 보인다(캐릭터 서버 장애 때 행사가 멈추지 않게).
- "시작"은 캐릭터를 골라야 켜진다. 누르면 `LocalPlayerChoice.CharacterId` 저장 → 페이드 아웃 → `LoadSceneAsync("World")`.
- `NetworkPlayer.OnNetworkSpawn`(소유자): `LocalPlayerChoice.CharacterId > 0`이면 `SelectCharacter`. `SelectCharacter`도 값을 갱신해서 재접속 때 최신 선택을 다시 적용.
- 무대: 검은 배경(스카이박스 없음, 환경광 어둡게), 바닥·뒷벽 어두운 판, 스포트 조명(그림자 끔). 원점 기준 눈높이 1.3 m, 정면 +z.
  - 뒷벽 위 로고(`Art/Title/TitleLogo.png`가 있으면 이미지, 없으면 굵은 글자).
  - 왼쪽 패널: 캐릭터 버튼 4열 그리드 + 서버 상태 줄.
  - 가운데 받침대: 고른 캐릭터(아이들 자세, 천천히 회전).
  - 오른쪽 패널: 왼손잡이 / 멀미 방지 / 안내 / 시작 / 캐릭터 없이 입장.
  - 물감: 0.5~0.8초마다 뒷벽·바닥에 무작위 색 자국(풀 40개, 가장 오래된 것 재사용). 캐릭터를 고르면 받침대 주변에 자국 6개가 한꺼번에 찍힌다. `PaintSfx` 소리는 작게.
- 시점: 시작할 때와 B(주로 쓰는 손, `ControlSettings.RecenterButton`) 때 `RecenterPose` → 머리가 원점 위 1.3 m가 되게 trackingSpace를 옮긴다(`PlayerLocomotion`과 같은 방식).
- 데스크톱(헤드셋 없음): 카메라를 눈높이에 고정하고, `PointableCanvasModule` 대신 `InputSystemUIInputModule`을 켜 마우스로 누른다. 캔버스 `worldCamera` = 중앙 눈 카메라.

## 완료 조건
- [x] 컴파일 오류 없음
- [x] Title Play: 목록·미리보기·설정·시작 → World에서 고른 캐릭터·설정 유지
- [x] 캐릭터 서버가 꺼져 있으면 10초 뒤 "캐릭터 없이 입장"
- [x] 서버 역할이면 타이틀을 건너뜀, World 직접 Play는 기존과 같음
- [x] Build Settings: Title(0)·World(1) 활성

## 확인 절차
- `refresh_unity` → `read_console`(Error).
- `Tools/Setup/Build Title Scene` 실행 → Title.unity 열고 Play(로컬 캐릭터 서버 + 샘플).
- 서버 컨트롤 창 "게임 서버로 Play"(Title 열린 상태) → 바로 World 서버.
- Quest 실기기는 사용자 확인.

## 결과 (2026-11-15, Claude)
- 에디터 확인: 서버 꺼짐 → 10초 뒤 "캐릭터 없이 입장" → World Host 진입. 샘플 7~10 목록·미리보기(8번 장식 5개) → 왼손잡이 켬·멀미 방지 강·시작 → World에서 `_characterId=8`, 설정 유지, 경고·오류 0. 강제 역할 Server → `[Title] 게임 서버 실행 → 타이틀 없이 World`, `역할 Server`. World 직접 Play → Host 그대로.
- 설계와 다른 점:
  - 캐릭터 셰이더(`Wonju/CharacterPaint`)가 메인 방향광·환경광만 받아 스포트로는 미리보기가 검게 보여, 앞 위 약한 방향광 `KeyLight`(1.1, 그림자 없음, `RenderSettings.sun`)를 더했다.
  - 좌우 판을 x ±1.75, z 1.7 → x −1.4/+1.35, z 2.1로 당겼다 (데스크톱 16:9 화면에서 왼쪽 판이 잘림, VR에서도 고개를 덜 돌림).
  - 에디터에서 Title엔 `NetworkBootstrap`이 없어 캐릭터 HTTP가 config의 `192.168.0.10`으로 갔다 → `TitleMenu._editorServerIpOverride`(기본 `127.0.0.1`, 에디터 전용)를 설정을 읽은 뒤 적용하고, 그 뒤 첫 목록 요청.
  - `AppConfigLoader.Load`가 동시에 두 번 불리면 늦게 끝난 쪽이 `Current`를 새 객체로 바꿔 덮어쓴 IP가 사라졌다 → 먼저 정해진 `Current`를 유지 (범위 밖 `Config/AppConfig.cs` 한 곳).
- 사용자 피드백 반영: 자동 물감 0.5~0.8초 → 3~5초 + 시작 때 소리 없이 8개 미리 찍음(`_initialSplats`). 미리보기가 받침대 중심에서 벗어나 돌던 것(`AvatarBody`가 몸을 머리 목표보다 `_eyeForwardOffset × 스케일` 뒤에 둠) → 빌더가 머리·손 목표를 그만큼 앞으로(z 0.189) 당겨 몸 중심 오차 1 cm 이하.
- 확인 못 함: Quest 실기기(시점 맞추기·레이 UI·페이드·조명 세기).
