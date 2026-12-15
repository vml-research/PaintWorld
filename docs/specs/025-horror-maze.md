# 025 — 공포 미로 (AI 귀신)

상태: 완료
<!-- 담당: Claude / Codex / 누구나. 검토: 필요 / 생략 (필요면 구현 완료 → 다른 에이전트가 검토 완료) -->
담당: Claude
검토: 생략

## 목표
어두운 미로에서 출구를 찾는다. 뒤에서 귀신이 발소리와 숨소리를 내며 쫓아온다. 중학생용이므로 피나 괴물 묘사 없이 "긴장감"만 준다. 무서운 학생은 언제든 광장으로 돌아간다.

사용자 결정 (2026-11-25): AI 귀신이 쫓아온다.

## 범위
- 새로 만들 파일 (`Assets/_Project/Scripts/Maze/`):
  - `MazeGrid.cs` — 고정 시드 미로 생성(빌더와 런타임이 같은 결과), 칸 ↔ 월드 좌표, BFS
  - `MazeGhost.cs` — 서버 AI (NetworkBehaviour)
  - `MazeAudio.cs` — 합성 소리 (귀신 발소리·숨소리 3D, 심장 2D, 바람)
  - `MazeExit.cs` — 탈출 판정, 탈출 시간 기록 (024 `RaceRecords` 재사용)
  - `ZoneAtmosphere.cs` — 구역마다 어둠·안개
  - `Flashlight.cs` — 내 머리 스포트라이트
- 수정할 파일:
  - `WorldLayout.cs` — `MazeShift`
  - `WorldBuilder.cs` — `BuildMazeRoom`, 광장 포털, 구역 3
  - `Player/SettingsMenu.cs` — "광장으로 돌아가기" 버튼 (모든 구역)
  - `Server/ServerConsole.cs` — 귀신 켜기·끄기·느리게
  - `Prefabs/` — `MazeGhost.prefab` (NetworkObject, NetworkManager 프리팹 목록에 추가)
  - `AGENTS.md`
- 건드리면 안 되는 것: 다른 구역의 조명 (미로에서 나오면 반드시 되돌린다)

## 재사용할 기존 코드
- 024의 구역 일반화(`WorldZones.Zone.Kind`), `Portal()`, `ZoneFade`, `RaceRecords`
- `PaintSfx.CreateClip` — `AudioClip.Create` 합성 방식
- `NetworkPlayer.Feet` — 플레이어 발 위치 (서버에서 귀신 목표)
- `NetworkPlayer.MoveRigToSpawnPoint` — 광장으로 돌아가기
- 캐릭터 프리팹 + `AvatarBody`·`AvatarAnimator` — 귀신 모습(걷기 애니메이션 공짜)

## 설계
- **미로**:
  - `MazeShift = (600, 0, 0)`
  - 13×13칸, 칸 3 m (39 m 정사각형), 벽 높이 2.5 m, 두께 0.3 m
  - 고정 시드 재귀 백트래킹에 막다른 길 일부를 뚫어 고리를 만든다 (귀신을 돌아서 피할 수 있게).
  - 입구는 남서 모서리, 출구는 북동 모서리다. 출구 방은 밝고, 포털로 광장에 돌아간다.
  - 벽은 빌더가 메쉬 하나로 합친다 (어두운 돌 머티리얼). 바닥은 단색, 천장은 없다 (하늘을 검게 만든다).
- **어둠** (`ZoneAtmosphere`, 화면 있는 기기만):
  - `WorldZones`의 내 구역이 미로가 되면 RenderSettings의 `ambientLight`·`fog`(Exp², 짙은 남색, 밀도 0.12)·메인 방향광 세기(0.05)를 바꾼다.
  - 다른 구역으로 가면 저장해 둔 값으로 되돌린다.
  - 스카이박스 대신 검은 배경을 쓴다 (카메라 `clearFlags`는 건드리지 않고 RenderSettings `skybox = null` 후 복원).
- **손전등**: 내 머리(CenterEyeAnchor)에 Spot Light (범위 12 m, 각도 50°, 그림자 없음). 미로 구역에서만 켠다.
  - 다른 사람의 손전등은 보이지 않는다 (Quest 추가 광원 비용).
  - 캐릭터 셰이더는 메인 라이트만 받으므로 다른 사람은 실루엣처럼 어둡다. 이것은 의도한 분위기다.
- **귀신** (`MazeGhost`, 서버 권한):
  - NetworkTransform(서버 쓰기, 위치·y 회전만)으로 동기화한다.
  - 미로 안 사람 수 `n`에 따라 귀신 수를 정한다: n ≤ 5 → 1마리, 그 이상 → 2마리. 미로에 아무도 없으면 0.
  - 귀신은 사람이 처음 들어오면 출구 쪽에서 생긴다.
  - 0.2초마다 미로 안 사람 중 BFS 거리 6칸 이내의 가장 가까운 사람을 쫓는다. 없으면 무작위 칸으로 배회한다.
  - 칸 중심을 따라 이동한다. 속도는 쫓을 때 2.4 m/s, 배회할 때 1.2 m/s다.
  - 잡은 뒤 3초는 그 사람을 쫓지 않는다.
  - 다른 귀신과 같은 사람을 쫓지 않는다.
- **잡힘**: 귀신과 사람 발 거리가 1 m 이내면 서버가 소유자에게 `CaughtRpc`를 보낸다.
  - 소유자 화면: 붉은 페이드 0.4초 + 비명 소리(2D) → 미로 입구로 순간이동 → 페이드 인.
  - 내 기록 타이머를 다시 시작한다.
- **소리** (`MazeAudio`, 화면 있는 기기만, `AudioClip.Create` 합성):
  - 귀신 발소리(3D, 낮은 쿵 + 끌림, 이동 속도에 맞춤)
  - 숨소리 반복(3D, 걸러낸 노이즈, 1~12 m)
  - 심장 소리(2D, 가장 가까운 귀신이 10 m → 2 m일 때 박자 60 → 140 bpm, 크기 0 → 0.8)
  - 바람 배경(2D, 미로 안에서만)
  - 합성 소리가 약하면 CC0 오디오 파일(`Art/Audio/Maze/`)로 바꿔도 된다. 출처는 README에 적는다.
- **귀신 모습**: 캐릭터 프리팹 인스턴스 + 검은 반투명 머티리얼 + 빛나는 눈 두 개(Emission 구, 추가 광원 없음). 키 1.1배. `AvatarBody`·`AvatarAnimator`로 걷는다.
- **탈출**: 출구 트리거에서 시간을 `RaceRecords`(미로용 인스턴스)에 제출한다. 출구 방 기록판, 관제 앱에 표시한다.
- **안전·운영**:
  - 광장 포털 옆에 "무서움 주의! 어두워요. 무서우면 설정(☰)에서 광장으로" 안내판을 둔다.
  - 설정 창 "광장으로 돌아가기" 버튼은 모든 구역에서 쓸 수 있다. 데스크톱은 022 Esc 메뉴에 있다.
  - 관제 앱: 귀신 `[켜기|끄기]`, `[보통|느리게]` (느리게 = ×0.6).
- 정적 상태는 `SubsystemRegistration`으로 초기화한다.

## 완료 조건
- [x] 컴파일 오류 없음
- [x] 미로에 들어가면 어둡고 손전등이 켜지며, 나오면 광장·경기장 조명이 원래대로다
- [ ] 귀신이 쫓아오고, 잡히면 붉은 페이드 후 입구로 간다. 귀신은 Host·클라이언트에서 같은 위치다
- [ ] 소리가 거리에 따라 커지고 방향이 들린다
- [x] 탈출 기록이 기록판에 뜬다
- [x] 설정 창 "광장으로 돌아가기"
- [ ] Quest에서 72fps (스포트라이트 + 안개)

## 확인 절차
- 에디터 Host + 데스크톱 클라이언트 2명으로 추적 전환을 본다.
- 관제 앱으로 귀신 끄기·느리게를 확인한다.
- Quest 실기기로 어둠 정도와 소리를 사용자와 함께 확인한다.

## 결과 (2026-12-14 Claude)
- 새 코드 `Scripts/Maze/`: `MazeGrid`(13×13 고정 시드, 막다른 길 35 % 뚫음, 최단 52칸, BFS, 벽 상자), `MazeGhost`(씬 NetworkObject, NetworkTransform, `_active`, `CaughtRpc`), `MazeDirector`(서버 AI·관제 켜기/느리게), `MazeExit`(탈출 시간·잡힘 처리), `MazeAudio`(합성 소리 5종), `ZoneAtmosphere`(어둠 + 손전등).
- 고친 코드: `WorldLayout`(`MazeHallPoint`, `HallOf(Maze)`), `WorldZones`(`SetFadeColor`), `NetworkPlayer.TryReturnToPlaza`(설정 창·데스크톱 Esc 메뉴 공용), `SettingsMenu`(`_plazaButton`), `DesktopMenu`(미로 힌트), `ServerConsole`("공포 미로" 칸, 레이스·미로 기록 칸을 `DrawRecords`로 합침), `WorldBuilder`(`BuildMazeRoom`·`BuildMazeGate`·`ApplyMazeRoom`, 구역 4개, 설정 창 버튼, `KeepExp2FogVariants`, 메쉬 저장 `SaveMeshAsset`로 분리), `ProjectSettings/GraphicsSettings.asset`(안개 변형 직접 고르기, Exp²만).
- World.unity에 `WorldBuilder.ApplyMazeRoom()`으로 적용·저장.
- 확인(에디터 Host, 데스크톱 모드): 홀은 밝고 미로 칸에 들어가면 어둠·안개·검은 하늘·손전등, 출구 방·광장으로 나오면 Trilight 환경광·하늘·방향광 1·안개 꺼짐으로 되돌아옴. 귀신이 출구 쪽에서 나타나 1칸 거리에서 쫓음 → 잡힘 → 입구 칸으로 이동, 그 사이 귀신은 목표를 놓음. 탈출 6.4초가 미로 기록판에만 올라감(레이스 0행). `TryReturnToPlaza`·관제 이동(`MoveRigToZone(Maze)` → 홀) 동작. 미로가 비면 귀신 숨김. 스크린샷으로 귀신 실루엣·빛나는 눈 확인.

### 지시서와 다르게 한 점
- 귀신은 `MazeGhost.prefab` 대신 미로 방에 씬 NetworkObject 2개를 두고 `_active`로 켜고 끈다 (네트워크 프리팹 목록·스폰 관리가 필요 없고 024 `RaceRecords`와 같은 방식).
- `Flashlight.cs`는 따로 만들지 않고 `ZoneAtmosphere`에 넣었다 (어둠과 같이 켜고 꺼진다). 지휘는 `MazeDirector.cs`로 따로 뺐다.
- 스카이박스는 null 대신 노출 0 Procedural 머티리얼(`Maze_DarkSky`): null이면 URP가 하늘을 하얗게 그렸다.
- 입구에서 1걸음 칸은 귀신이 들어가지 않는 쉼터로 두었다 (잡혀서 돌아온 자리에서 바로 또 잡히지 않게).
- 잡힘 소리는 비명 대신 낮게 떨어지는 효과음 (중학생용).

### 확인하지 못한 것
- [ ] 귀신은 Host·클라이언트에서 같은 위치 — Windows 클라이언트로 미확인 (NetworkTransform 기본 동작, 040 최종 빌드 때 확인).
- [ ] 소리가 거리·방향에 따라 들리는지 — 귀로 미확인.
- [ ] 2마리일 때 목표 나누기(6명 이상) — 코드로만 확인.
- [ ] Quest 72fps(스포트라이트 + 안개), 어둠 정도 — 실기기로 사용자와 확인.
