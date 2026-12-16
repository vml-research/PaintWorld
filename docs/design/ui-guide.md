# PaintWorld UI 기준

지시서 051의 기준과 056·055의 적용 결과를 함께 기록한다. [검증 기록](055-056-results.md)
VR 크기·거리 수치의 근거(Meta 공식 문서)는 개인 스킬 `~/.agents/skills/game-ui/references/vr.md`에 있다. 이 문서는 그 요약과 이 프로젝트의 결정이다.

## 1. 결정 기록

| 날짜 | 결정 | 이유 |
|---|---|---|
| 2026-12-15 | **기준 디자인 = 학생 런처** (`3D_Paninting/Launcher/LibraryForm.cs` `LibraryTheme`). 런처 코드는 기준이므로 바꾸지 않는다. | 학생이 처음 보는 화면이고 관제 창(050)이 이미 같은 색이다. |
| 2026-12-15 | **색 토큰 하나로 합침**: `Tokens.uss`의 `--color-*` 하나. 예전 관전 묶음(`--color-*` 옛 값)과 관제 묶음(`--console-*` 색)을 없앴다. | 화면마다 다른 파랑·초록이 섞여 있었다. |
| 2026-12-15 | 관전 화면 강조색 `#5ec8ff` → **`#70ccff`** (런처 파랑) | 밝은 장면 위 반투명 판에서 대비 4.27 → 4.49로 오히려 높다(아래 3절). 프로젝터 실물 확인은 040·055에서. |
| 2026-12-15 | 위험색 = **`#ff8a7a`** (관제 `#ffab98`, 관전 `#ff5a4a`를 하나로) | 런처에 위험색이 없어 새로 정했다. 어두운 바탕 글자 대비 7.5, 회색으로 바꿨을 때 초록(0.63)·노랑(0.68)과 밝기(0.41)가 달라 HP 막대가 흑백에서도 구분된다. `#ffab98`(0.53)은 흑백에서 초록·노랑과 가까웠다. |
| 2026-12-15 | **VR 판 스타일 = 혼합** (사용자 결정, [목업](https://claude.ai/artifact/KSfYecTfkyPS7Q76tzGK5R)의 C안) | 월드에 서 있는 판은 마을의 일부로, 손·눈앞에 뜨는 판은 내 도구로 보이게 한다. 색의 뜻은 둘 다 같다. |
| 2026-12-15 | **글꼴: 웹만 Pretendard로 맞춘다** (사용자 결정). 런처는 맑은 고딕 유지. 055에서 적용했다. | 런처는 WinForms라 글꼴 파일을 넣고 학교 PC 배율을 다시 확인해야 해서 행사 위험이 크다. 웹은 서버 static에 글꼴만 넣으면 된다. |

## 2. 색 토큰

정본: `Assets/_Project/UI/Theme/Tokens.uss` (UI Toolkit). C# 사본: `Assets/_Project/Scripts/UI/UiPalette.cs` (uGUI·OnGUI). EditMode 테스트 `Assets/Editor/Tests/UiPaletteTests.cs`가 두 파일의 이름·값이 같은지 확인한다. **색을 바꾸면 두 파일을 함께 고친다.**

| 토큰 (`--color-…`) | C# (`UiPalette.…`) | 값 | 런처 이름 | 쓰는 곳 |
|---|---|---|---|---|
| `well` | `Well` | `#0a111d` | Header | 머리 띠, 오목한 칸(필터·입력칸·로그), 가장 어두운 층 |
| `bg` | `Bg` | `#111b2b` | Background | 창 바탕 |
| `surface` | `Surface` | `#1b2b41` | Surface | 카드·패널 |
| `raised` | `Raised` | `#263d58` | (관제) | 버튼·슬롯 |
| `hover` | `Hover` | `#355479` | (관제) | 가리킬 때 |
| `selected` | `Selected` | `#244466` | Selected | 고른 것, 누르는 중 |
| `border-subtle` | `BorderSubtle` | `#324760` | (관제) | 안쪽 선 |
| `border-strong` | `BorderStrong` | `#405673` | 입력칸 선 | 바깥 선 |
| `text` | `Text` | `#f4f9ff` | Ink | 글자 |
| `text-muted` | `TextMuted` | `#afc1d8` | Soft | 보조 글자 |
| `on-fill` | `OnFill` | `#0a111d` | Header | 밝은 칠(강조·초록·위험 버튼) 위 글자 |
| `accent` | `Accent` | `#70ccff` | Blue | 강조, 켜짐, 선택, 초점 |
| `positive` | `Positive` | `#79e5a5` | Green | 정상, 확인, 이동 |
| `warning` | `Warning` | `#ffcf82` | Amber | 주의, 대기 |
| `danger` | `Danger` | `#ff8a7a` | (새로) | 오류, 위험, 되돌릴 수 없는 버튼 |
| `disabled` | `Disabled` | `#7d8fa6` | (새로) | 못 쓰는 버튼 글자 (바탕 대비 5.2, 3:1 이상) |
| `live` | `Live` | `#ff4d5e` | — | 관전 "LIVE" 점 (글자와 함께) |
| `overlay` | `Overlay` | `rgba(17,27,43,0.72)` | Background 72 % | 게임 화면 위에 겹치는 판 (관전·데스크톱 안내) |
| `overlay-strong` | `OverlayStrong` | `rgba(17,27,43,0.86)` | Background 86 % | 같은 판 중 강조 (Esc 메뉴·배너) |
| `scrim` | `Scrim` | `rgba(4,9,18,0.68)` | — | 확인창 뒤 어둡게 |
| `track` | `Track` | `rgba(255,255,255,0.18)` | — | 막대 바탕 |
| `text-shadow` | `TextShadow` | `rgba(0,0,0,0.85)` | — | 게임 화면 위 글자 그림자 |
| `paper` | `Paper` | `#f8e8c1` | — | 양피지 |
| `paper-shade` | `PaperShade` | `#e7c68c` | — | 종이 가장자리 |
| `wood` | `Wood` | `#653b24` | — | 나무 틀 |
| `wood-light` | `WoodLight` | `#ad6c38` | — | 밝은 나뭇결 |
| `ink` | `Ink` | `#382418` | — | 월드 판 본문 |
| `ink-muted` | `InkMuted` | `#63422c` | — | 보조 글자 |
| `ink-danger` | `InkDanger` | `#952f20` | — | 경고 글자 |

규칙:
- 깊이 층은 `well < bg < surface < raised` 순서로 밝아진다. 평평해 보이면 층을 하나 더 쓴다 (`game-ui` SKILL.md 1절).
- `positive`·`warning`·`danger`·`accent`만으로 뜻을 전하지 않는다. 글자·아이콘·모양을 같이 둔다.
- 물감 색(`PaintPalette` 16색)은 데이터라 토큰이 아니다. 판 위에 물감 색을 놓을 때는 `border-subtle` 테두리를 둔다.
- 런처에만 있는 `Rail #0e1624`는 Unity 화면에서 쓰지 않아 토큰으로 두지 않았다.

## 3. 대비 확인 (WCAG, 2026-12-15 계산)

| 글자색 | `bg` 위 | `surface` 위 | `raised` 위 | 밝은 하늘 위 `overlay` |
|---|---|---|---|---|
| `text` | 16.3 | 13.5 | 10.5 | 7.6 |
| `text-muted` | 9.4 | 7.8 | 6.1 | 4.4 |
| `accent` | 9.7 | 8.0 | 6.2 | 4.5 |
| `positive` | 11.2 | 9.2 | 7.2 | 5.2 |
| `warning` | 11.9 | 9.9 | 7.7 | 5.5 |
| `danger` | 7.5 | 6.2 | 4.9 | 3.5 |
| `disabled` | 5.2 | 4.3 | 3.4 | 2.4 |

- "밝은 하늘 위 `overlay`"는 `#bfe1f3` 하늘에 72 % 판을 얹은 색(`#425263`)이다. 관전 화면의 가장 나쁜 경우로 잡았다.
- 이 경우 `danger` 3.5는 큰 글자(24px 굵게 이상)만 쓴다. 관전 화면에서 `danger`는 HP 막대 칠에만 쓰고 있다.
- `on-fill` 글자는 `accent` 위 10.6, `danger` 위 8.2.

## 4. 글꼴

| 화면 | 글꼴 | 상태 |
|---|---|---|
| Unity UI Toolkit (관제·관전·데스크톱 메뉴) | Pretendard Regular·SemiBold SDF (`UI/Fonts/`) | 완료 |
| VR 월드 판 (uGUI) | Pretendard Regular·SemiBold OTF (`UI/Resources/Fonts/`) | 적용. 기존 uGUI Text 참조와 빌더를 유지하고 OnGUI도 같은 원본 사용 |
| 웹 (`/download`, `/launcher/manage`, `/scan`) | Pretendard Regular·SemiBold | 적용. 서버 static의 로컬 WOFF2와 ui.css |
| 학생 런처·설치·관리자 창 | 맑은 고딕, 로고 Segoe UI | 유지 (1절) |

## 5. 글자 크기 (화면 종류별)

UI Toolkit 값은 `Tokens.uss`에 화면 종류별 묶음으로 있다 (1920×1080 기준 px).

| 화면 | 보는 상황 | 토큰 | 값 |
|---|---|---|---|
| 서버 관제 창 | 운영자, 가까운 모니터 | `--console-font-small/body/stat/title/brand`, `--console-control` | 17 / 20 / 24 / 26 / 32, 버튼 높이 44 |
| 관전 화면 | 기다리는 학생, 멀리 있는 프로젝터 | `--spectator-font-caption/body/title/display` | 24 / 32 / 44 / 64 |
| 데스크톱 메뉴 | 학생 PC, 게임 화면 위 | `--desktop-font-caption/body/title/display` | 24 / 32 / 44 / 64 |
| VR 판 | 거리마다 다름 | 아래 6절 | 각도 기준 |

관전과 데스크톱은 지금 값이 같지만 보는 거리가 달라 따로 둔다.

## 6. VR 판 규칙

근거는 `vr.md`. 크기는 **보는 각도**로 정하고 mm로 바꾼다. 스케일이 0.001인 판은 1 단위가 1 mm다. 다른 스케일은 글자 크기에 실제 배율을 곱해 확인한다. 예를 들어 미로 목표는 80 × 0.0002 m로 16 mm다.

| 용도 | 각도 | 0.7 m | 1 m | 1.2 m | 2 m | 4 m |
|---|---|---|---|---|---|---|
| 글자 최소 | 0.88° | 11 | 15 | 18 | 31 | 61 |
| 본문 | 1.13° | 14 | 20 | 24 | 39 | 79 |
| 제목 | 2° | 24 | 35 | 42 | 70 | 140 |
| 레이로 누르는 버튼 (보이지 않는 판정 포함) | 3° | 37 | 52 | 63 | 105 | 210 |
| 주요 버튼 | 3.75° | 46 | 65 | 79 | 131 | 262 |

중학생·처음 쓰는 사람용이므로 오래 읽는 판은 본문 값의 1.5배 이상으로 잡는다 [경험칙].

배치:
- 레이로 누르는 판은 **0.8~3 m**, 0.8 m보다 가깝게 두지 않는다 (Meta). 손으로 직접 누르는 판은 이 앱에 없다.
- 오래 보는 메뉴는 약 1 m, 눈높이보다 조금 아래.
- 메뉴·상태 정보를 머리에 고정하지 않는다. 대신 ① 월드에 세운 판 ② 손 위 판 ③ 머리를 부드럽게 늦게 따라오는 판.
- 앉아서 회전 의자로 한다: 판은 정면 ±30°, 아래로 0~30° 안 [경험칙]. 몸 뒤쪽에 UI를 두지 않는다.
- 누를 때: 가리키면 밝아짐(`hover`), 누르면 `selected` + 클릭 소리 + 짧은 진동. 토글은 지금 상태를 글자로 ("왼손잡이: 켜짐").

스타일 (1절 혼합 결정):

| 묶음 | 판 | 모양 |
|---|---|---|
| **월드 판** — 마을·방의 일부 | 안내판·규칙판, 미로 기록판, 아레나 점수판, 로비 색·무기 판, 관전석 판, 전시관 이름표, 캐릭터 선택 패널, 포털 표지 | 나무 틀 + 양피지 바탕, 글자는 진한 갈색. 버튼·강조는 토큰의 뜻 색(`accent`=선택, `positive`=이동·확인, `warning`=주의). 나무·양피지 9-slice 텍스처 1장을 공유 |
| **도구 판** — 내 화면 도구 | 설정 창·디버그 판, 물감총 HUD·필살기 신호, 공지, 다운 판, 미로 목표, 타이틀 메뉴, 이름표(아레나) | 런처 스타일: `bg`/`surface` 바탕, `border-subtle` 선, `raised` 버튼 |

- 두 묶음 모두 색의 **뜻**은 2절 토큰과 같다. 월드 판의 양피지 위에서는 밝은 토큰 색 글자를 쓰지 않고, 토큰 색은 칠한 버튼·표시로만 쓴다(대비 때문에).
- `WorldPanelStyle`은 `UI/WorldPanel.asset`의 배경과 테두리를 공유한다. 버튼의 누름 피드백과 글꼴은 `UiFeedback`에 있다.
- 판 바탕은 불투명 또는 거의 불투명. 반투명 판을 겹치지 않는다.
- 자주 바뀌는 글자(타이머·HP·점수)는 작은 별도 캔버스로 나눈다. 안 보이는 구역 캔버스는 `WorldZones`가 이미 끈다.

## 7. 화면 목록 (056·055 적용 결과)

정보 층: 1층 = 첫눈에 봐야 하는 것(HP·시간·위험), 2층 = 중요 신호(공지·카운트다운·다운), 3층 = 세부(규칙·기록·설정).

### UI Toolkit (토큰 적용 완료)

| 화면 | 파일 | 만드는 곳 | 보이는 상황 | 층 | 055 |
|---|---|---|---|---|---|
| 서버 관제 창 | `UI/Resources/ServerConsole/` | `ServerConsole` (실행 시) | 화면 있는 서버, 운영자 | 3 | 적용 |
| 관전 화면 | `UI/Resources/Spectator/`, `Theme/Spectator.tss` | `SpectatorView` (실행 시) | 관제 창 Tab, 프로젝터 | 1~2 | 적용 · 051 토큰 유지, 056 모드 정리 |
| 데스크톱 메뉴·안내·미로 목표 | `UI/Resources/Desktop/` | `PlayerLocomotion`이 `DesktopMenu` 생성 | 학생 PC 게임, 헤드셋 없음 | 1~3 | 적용 |

### VR 월드 판 (uGUI)

| 판 | 스크립트 | 만드는 빌더 메서드 | 보이는 상황 | 층 | 묶음 | 055 |
|---|---|---|---|---|---|---|
| 타이틀 메뉴 (캐릭터 목록·왼손잡이·멀미 방지·시작) | `Title/TitleMenu.cs` | `TitleSceneBuilder.Build` | 앱 시작 | 3 | 도구 | 적용 |
| 설정 창 (0.8×0.6 m, 눈앞 0.95 m) | `Player/SettingsMenu.cs` | `WorldBuilder.BuildSettingsMenu` (`SettingsButton`·`PlazaButton`) | 왼손 ☰ | 3 | 도구 | 적용 |
| 디버그 판 | `Debug/DebugVrPanel.cs` | `WorldBuilder.BuildSettingsMenu` | 설정 창 "디버그" (debug일 때) | 3 | 도구 | 적용 · 설정 창과 같은 바탕 |
| 캐릭터 선택 패널 ×5 | `World/CharacterSelectPanel.cs` | `CharacterSetupBuilder.SetupSelectPanel`, `WorldBuilder.ApplyPlazaMirrorRow` 복제 | 광장 거울 위 | 3 | 월드 | 적용 |
| 광장·공원·전시관·포토존·사진 안내판 | (글자만) | `WorldBuilder.Sign` — `BuildPlaza`·`BuildGardenPark`·`BuildGallery`·`BuildPhotoSpot`·`BuildPhotoSign` | 걸어 다닐 때 | 3 | 월드 | 적용 |
| 포털 표지 | (글자만) | `WorldBuilder.Portal` | 구역 입구 | 2 | 월드 | 적용 |
| 전시관 이름표 "{id}번 {별명}" | `World/CharacterGallery.cs` | `WorldBuilder.BuildGallery` | 전시관 30 m 안 | 3 | 월드 | 적용 |
| 체크포인트 표시 | `World/TutorialCheckpoint.cs` | `WorldBuilder.Checkpoint` (`SignText`) | 재사용 시 | 2 | 월드 | 적용 · 056에서 코스 삭제, 공용 코드 유지 |
| 아레나 점수판 ×3 (북쪽 벽·관전석·광장 입구) | `Paint/PaintScoreboard.cs` | `WorldBuilder.BuildPaintArena`, `BuildArenaGate` | 아레나·입구 | 1~2 | 월드 | 적용 |
| 로비 색 고르기 판 | `Paint/PaintLobbyPanel.cs` | `WorldBuilder.BuildPaintLobby`, `BuildPaintArena`(관전석) | 경기장 로비·관전석 | 3 | 월드 | 적용 |
| 무기 거치대 판 | `Paint/PaintWeaponPanel.cs` | `WorldBuilder.BuildPaintLobby`, `BuildPaintArena`(관전석) | 경기장 로비·관전석 | 3 | 월드 | 적용 |
| 관전석 판 (부활 위치·부활·나가기) | `Paint/PaintSpectatorPanel.cs` | `WorldBuilder.BuildPaintArena` | 다운 뒤 관전석 | 2 | 월드 | 적용 |
| 물감총 규칙판 | (글자만) | `WorldBuilder.BuildPaintLobby` | 로비 | 3 | 월드 | 적용 |
| 물감총 HUD (HP·잉크·무기·내 색 %, 라운드 시간) | `Paint/PaintHud.cs` | 실행 시 (플레이어 프리팹) | 아레나 안, 총 안 든 손 위 | 1 | 도구 | 적용 |
| 다운 판 (눈앞 회색) | `Paint/PaintHud.cs` | 실행 시 | 아레나에서 다운 | 2 | 도구 | 적용 |
| 필살기 신호 | `Paint/PaintSpecialPrompt.cs` | 실행 시 | 게이지 가득 | 2 | 도구 | 적용 |
| 이름표 (별명 + HP 바) | `Paint/PaintNameTag.cs` | `PaintPlayerState`가 실행 시 | 아레나 안 다른 사람 머리 위 | 1 | 도구 | 적용 |
| 데미지 숫자 | `Paint/PaintDamageNumbers.cs` (TextMesh) | 실행 시 | 쏜 기기, 맞힌 곳 | 2 | 도구 | 적용 |
| 미로 기록판 ×2 | `Race/RaceRecords.cs` | `WorldBuilder.BuildMazeRoom` | 미로 입구·출구 | 3 | 월드 | 적용 |
| 미로 규칙·입구·탈출·경고 표지 | (글자만) | `WorldBuilder.BuildMazeRoom`, `BuildMazeGate` | 미로 방·입구 | 3 | 월드 | 적용 |
| 미로 목표 | `Maze/MazeGoalPanel.cs` | 실행 시 | 미로에서 다른 손 위 | 1 | 도구 | 적용 |
| 출구 문 진행 안내 | `Maze/MazeRun.cs` | `WorldBuilder.BuildMazeRoom` | 병 모으기·문 열림 | 1 | 월드 | 적용 |
| 공지 (눈앞 1.2 m, 아래 10°, 머리 yaw 따라옴) | `Server/AnnouncementDisplay.cs` | 실행 시 (처음 Show) | 운영자 공지·라운드 발표·골인 | 2 | 도구 | 적용 |
| 손 카메라 미리보기 | `Player/PhotoCamera.cs` | `WorldBuilder` (OVRCameraRig) | 광장, A/X | 3 | 도구 | 적용 · 테두리와 표시, 촬영 영상은 원색 유지 |

056에서 레이스 규칙·출발·골인 표지, 기록판 2개, 손·PC 타이머를 함께 삭제했다.

### OnGUI 및 웹

| 화면 | 상황 | 층 | 결과 |
|---|---|---|---|
| `DebugPanel` F1·F2 | 개발자 진단 | 3 | 그대로 둠. 행사 화면에 노출되지 않는 진단용이다. |
| `NetworkBootstrap` | 연결·재접속 | 2 | 적용. 접속 중에도 씬에 의존하지 않도록 OnGUI 유지 |
| `PaintHud` | 경기 중 상태 | 1 | 적용. 매 프레임 그리는 기존 OnGUI 유지 |
| `PlayerPaintGun` | 조준·무기 | 1 | 적용. 조준 좌표와 동일한 OnGUI 유지 |
| `AnnouncementDisplay` | 공지·경기 신호 | 2 | 적용. 데스크톱 배너 아래로 목표를 이동 |
| `CharacterSelectPanel` | 광장 좌우 키 안내 | 3 | 적용. PC 전용 키 안내를 OnGUI로 유지 |
| `/download` | 학생 PC 설치 | 1~3 | 적용. 공통 글꼴·버튼 색 |
| `/launcher/manage` | 운영자 관리 | 2~3 | 적용. 공통 글꼴·상태 색 |
| `/scan` | 휴대폰 사진·모델 등록 | 1~3 | 적용. 공통 글꼴·카드·버튼·오류 색 |
| 런처·설치·관리자 앱 | 설치·실행 | 1~3 | 글꼴 그대로 둠. 051 결정에 따라 맑은 고딕 유지 |

공용 CSS는 `Server/static/ui.css`에서 제공한다. 057과 겹치는 `download.css`, `launcher-management.css`의 최종 정리는 Claude 담당이다.

## 8. 실기 확인표

- [ ] 앉은 채 설정을 열고 약 0.95 m에서 본문과 두 줄짜리 무서움 줄이기를 읽는다. 레이 판정 높이 약 50 mm 이상, 주요 버튼 약 63 mm 이상을 기준으로 모서리까지 확인한다.
- [ ] 왼손·오른손 모드를 바꿔 가리킴·누름·소리·진동과 실제 선택 결과를 확인한다. 캐릭터 선택, 로비, 관전석에서도 반복한다.
- [ ] 미로에서 병을 든 채 양쪽 손 설정에서 손 위 17 cm 목표와 병이 겹치는지, 두 줄과 0.6초 강조가 보이는지 확인한다.
- [ ] 이동 중 공지와 목표, 다운 판과 부활 안내가 겹치지 않는지 본다. 밝은 광장과 어두운 미로 양쪽에서 판과 그림자를 확인한다.
- [ ] 행사장 프로젝터 뒷줄에서 점수·관전 이름·위험 신호를 구분하고 운영 모니터에서 비활성 버튼을 확인한다.
