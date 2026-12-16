# 056 — 공포 미로 분량 늘리기 + 레이스 함정 합치기 + 목표 표시

상태: 완료
담당: Codex
검토: 생략

## 목표
장애물 레이스와 공포 미로가 금방 끝난다는 플레이 의견에 따라 두 활동을 **공포 미로 하나로 합친다** (2026-12-16 사용자 결정).
- 미로를 키우고 필요한 물감 병을 늘려 한 판을 길게 만든다.
- 레이스 장애물(꺼지는 바닥·문·흔들리는 망치)을 사무소 분위기의 **함정**으로 미로 복도에 판마다 다르게 놓는다.
- 지금 할 일을 **왼쪽 위(데스크톱) / 다른 손 위 판(VR)** 에 계속 띄운다.
- 장애물 레이스는 **지운다**: 광장 입구(`RaceGate`)·레이스 방(`RaceRoom`)·레이스 전용 코드. 광장에서 가는 활동은 아레나와 공포 탈출(미로) 둘이다. 미로가 쓰는 `RaceObstacle`(함정)·`RaceRecords`(미로 팀 기록)는 남긴다. 되돌리기는 056d 커밋 revert.

**시기: 12/18 행사 전에 반영** (사용자 결정). 시간이 모자라면 056b·056c를 뒤에서부터 뺀다. **056a·056d는 항상 넣는다**(056c 결과와 상관없이 레이스는 지운다). 하위마다 따로 커밋해 하나만 되돌릴 수 있게 한다.

설계 검토: [055·056 검토안](../design/055-056-review.md) (Codex, 2026-12-16). 아래 본문에 코드로 확인된 지적을 반영했다.

## 결정 (2026-12-16 사용자 승인)
- 미로 13×13칸 → **17×17칸** (4.2 m 그대로, 한 변 71.4 m).
- 목표 시간: 혼자 **8~10분**, 4명 이상 **5~7분** (리허설에서 수치 조정).
- 함정 3종: 꺼지는 바닥(`Tile`)·셔터 문(`Door`)·흔들리는 형광등(`Swing`). VR은 시점을 밀지 않는다(지금 레이스 규칙 그대로).
- 병 **0~2개**만 함정 구간 너머에 둔다(보너스). 함정을 모두 막아도 실제로 놓인 병만으로 완주할 수 있어야 한다 → 함정 길은 고를 수 있는 길이지 강제가 아니다. (원안 2~3개 → 검토안 따라 변경, 2026-12-16 사용자 결정)
- 레이스: 입구·방·전용 코드를 **지운다**("준비 중" 판 없음). 056c와 상관없이 넣는다. (2026-12-16 사용자 결정)
- 목표 표시: 데스크톱 왼쪽 위, VR 다른 손 위 판(머리에 붙이면 멀미).
- 그대로: 귀신 3종(그림자·경비·마네킹), 무서움 상한 "중간", 무서움 줄이기, 판마다 새 지도, 손도장, 코인 규칙(+3 붓기, +10 탈출), 관제 귀신 켜기·끄기·느리게·[새 지도].

## 하위 작업 (이 순서로, 하나씩 확인·커밋)
1. **056a 목표 표시** — 작고 지금 미로에도 바로 쓸모 있다.
2. **056b 미로 키우기** — 17×17, 병 수, 휴게실 3곳, 사무실 수.
3. **056c 함정** — 지도에 함정 구간, 병 일부를 함정 끝에.
4. **056d 레이스 지우기** — 광장 입구·레이스 방·전용 코드, 관제·관전의 레이스 칸. 056c를 못 넣어도 넣는다.

## 범위
- 수정할 파일:
  - `Assets/_Project/Scripts/Maze/MazeGrid.cs` (크기, 휴게실 3, 함정 구간, 병 자리)
  - `Assets/_Project/Scripts/Maze/MazeRunRules.cs` (병 수 공식)
  - `Assets/_Project/Scripts/Maze/MazeMap.cs` (함정 짓기, 휴게실 3)
  - `Assets/_Project/Scripts/Maze/MazeRun.cs` (목표 문구 상태, 판 시작 인원 계산, 문 열림 때 문 옆 안내판 문구)
  - `Assets/_Project/Scripts/Maze/MazeDirector.cs` (귀신은 함정 칸에 안 들어감, 휴게실 3)
  - `Assets/_Project/Scripts/Maze/MazeExit.cs` (함정 되돌림 지점)
  - `Assets/_Project/Scripts/Maze/MazeGuide.cs` (휴게실 3 — `Show`의 `for i < 2`, 인원 카운터·신호를 방 수만큼)
  - `Assets/_Project/Scripts/World/FallZone.cs` (선택적 되돌림 콜백 — 미로 구덩이는 `MazeExit`로)
  - `Assets/_Project/Scripts/Race/RaceObstacle.cs` (되돌림 지점을 바꿀 수 있게: 미로에서는 함정 앞 칸)
  - `Assets/_Project/Scripts/Player/DesktopMenu.cs`, `UI/Resources/Desktop/DesktopMenu.uxml`·`.uss` (왼쪽 위 목표 줄)
  - `Assets/_Project/Scripts/Server/ServerConsoleMatches.cs`, `UI/Resources/ServerConsole/*` (레이스 칸 지우기)
  - `Assets/_Project/Scripts/Server/SpectatorDirector.cs`·`SpectatorView.cs` (레이스 모드·`RaceParty` 참조 지우기)
  - 056d 레이스 지우기 대상은 아래 "056d" 표
  - `Assets/_Project/Scripts/Server/ServerConsolePlayers.cs` (구역 필터·개별 이동에서 레이스 빼기 확인)
  - `Assets/Editor/WorldBuilder.cs` (미로 방 크기·출구 방 위치, 출구 문 줄무늬 수, 광장 서쪽 안내 "아레나 · 미로", `BuildRaceGate` 호출 제거)
  - `Assets/Editor/Tests/MazeRulesTests.cs`
  - `Assets/_Project/Scenes/World.unity` (빌더 다시 실행 결과)
- 새로 만들 파일:
  - `Assets/_Project/Scripts/World/ZoneGoal.cs` — 지금 목표 문구 하나(정적), 데스크톱·VR 표시가 읽는다
  - `Assets/_Project/Scripts/Maze/MazeGoalPanel.cs` — VR 다른 손 위 작은 판 (`RaceTimer` 손 판과 같은 방식)
- 건드리면 안 되는 것: 경기장(물감총)·광장 배치(서쪽 입구 자리 말고)·공유 패키지·플레이어 프리팹 기존 필드. `ZoneKind` 값(Race = 2는 메시지 값이라 번호를 비워 둠).

## 재사용할 기존 코드
- `Scripts/Race/RaceObstacle.cs` — `Configure(motion, axis, period, phase, amount, openFrom, openTo, hits)`: `MazeMap`이 실행 중에 함정을 만들 때 그대로 쓴다. `MovingPlatform.SharedTime()` + 위상이라 네트워크 추가 없이 모든 기기가 같다. VR 맞음 = `PlayerLocomotion.Stun`, 데스크톱 = `Push`.
  - `RaceObstacle.Hit`의 `RaceParty.Instance?.ReportHit(push)`는 056d에서 지운다(미로에서는 원래 버려지던 호출).
- `FallZone` — 꺼지는 바닥 아래 구덩이. 미로에서는 마지막 `TutorialCheckpoint` 대신 함정 앞 칸으로 보낸다(아래 설계).
- `MazeExit` — 잡힘·휴게실 저장·페이드 흐름. 함정 되돌림도 같은 페이드를 쓴다.
- `MazeGrid` — DFS·고리 뚫기·BFS. 크기 상수만 바꾸고 방·병 배치 규칙을 늘린다.
- `RaceTimer` 손 판 — VR 목표 판의 위치·크기·글꼴 기준. 056d에서 `RaceTimer`가 지워지므로 `MazeGoalPanel`은 클래스를 참조하지 말고 필요한 코드만 옮겨 온다.
- `AnnouncementDisplay` — 이벤트 알림은 그대로 둔다(목표 줄은 계속 보이는 것, 알림은 잠깐).
- `docs/design/ui-guide.md`, `UiPalette`, `UI/Theme/Tokens.uss` — 목표 줄 색·글자 크기.

## 설계

### 056a 목표 표시
- `ZoneGoal` (정적, `SubsystemRegistration`에서 비움): `public static string Text { get; private set; }`, `Set(string)`, `Clear()`. 구역이 미로일 때만 쓴다.
- `MazeRun`이 이 기기 기준으로 매 상태 변화 때 `ZoneGoal.Set`:
  | 상태 | 문구 |
  |---|---|
  | 입구 홀, 판 전 | `목표: 미로에서 물감 병을 찾아요` |
  | 진행, 병 없음 | `물감 병 {부은 수}/{필요} · 찾아서 출구 문에 부어요` |
  | 진행, 병 듦 | `병을 들었어요 · 북동쪽 출구 문으로` |
  | 문 열림, 아직 안 나감 | `출구 문이 열렸어요! 출구 방으로` |
  | 탈출함 | `탈출 성공! 팀 {m:ss.s}` |
  - 미로 구역(`WorldZones.CurrentKind == ZoneKind.Maze`)을 벗어나면 `Clear()`.
- 데스크톱: `DesktopMenu.uxml`에 `goal` 라벨(`picking-mode="Ignore"`), 왼쪽 위 `left: 16px; top: 72px`(디버그 상태 줄·광장 캐릭터 ID 입력 아래). 빈 문자열이면 숨김. 글자는 `ui-guide.md` 본문 크기, 반투명 어두운 판 위 흰 글자.
- VR: `MazeGoalPanel`(플레이어 리그, 미로 구역에서만 켬)을 다른 손(왼손잡이 설정이면 오른손) 위에 `RaceTimer` 판처럼 띄운다. 두 줄까지. 글자가 바뀌면 0.6초 노랑 강조.
- 관제·관전 화면에는 안 띄운다.
- 표시 우선순위(검토안 §1): 내 탈출 → 문 열림 → 판 전 대기 → 병 듦 → 탐색. 문구는 `MazeRun`의 서버 값(`NetworkVariable`·병 목록)에서 계산한다 — 공지로만 상태를 추정하면 중간에 들어온 사람이 놓친다. 입장·중간 접속 때 즉시 읽고, 바뀐 알림이 몰리면 한 프레임에 한 번만 갱신.
- 지도가 바뀌어도(출구 방 사람은 미로·홀이 비면 새 시드) 탈출한 사람의 "탈출 성공" 문구는 출구 방을 나갈 때까지 유지한다. 퇴장·연결 해제 때 구독과 문구를 정리한다.
- 데스크톱: Esc 메뉴가 열려 있으면 숨긴다. `AnnouncementDisplay`(y 60, 폭 최대 900)와 겹치면 목표 줄을 공지 아래로.
- VR: 내 병은 지금 `RightHand`에 붙는다(`MazeRun.cs` 506) → 왼손잡이면 목표 판과 같은 손. 판을 손 위로 띄워 겹치지 않는지 확인.

### 056b 미로 키우기
- `MazeGrid.Size` 13 → 17. `Extent` 71.4. 입구 (0,0), 출구 (16,16).
- 휴게실 3곳 (`Refuges` 길이 3): z 줄 3~5 / 7~9 / 11~13 범위에서 시드로 고름. 이웃 두 중심의 x·z 차이가 모두 3 미만이면 3×3 면적이 겹친다(검토안 실험 25/300 시드) → 다음 중심의 x를 2~14 안에서 한 칸씩 옮겨 겹치지 않게 한다(휴게실 칸 합계 27).
- 휴게실 2개를 가정한 곳을 모두 배열 길이 기준으로 바꾼다: `MazeGrid.IsRefugeCenter`(`[0]`·`[1]` 비교), `MazeMap`의 `_trails` 생성·해제(`_trails[0] = _trails[1] = null`)·`BuildRefuges` 반복·소파 조건 `i % 2 == r`·로그, `MazeGuide.Show`의 `for i < 2`·인원 카운터·`_lit` 비트(0~2 사용, 새 지도 때 비움), `MazeDirector` 쉼터. 순찰 기준 (3,9) 조합은 `Size`에서 계산한 (4,12)로.
- 사무실 `OfficeCount` 7 → 10, `MinOffices` 6 → 8.
- 병: `MazeRunRules.NeededJars(players)` = clamp(players + 4, **5, 8**), 놓는 병 = 필요 + 2, `JarSpotCount` 8 → 10.
  - 예상: 혼자 5개, 4명 8개. 리허설에서 시간이 안 맞으면 이 두 수만 바꾼다.
- 판 시작 인원: `MazeRun.ServerStart`가 `_inRoom.Count`를 쓰는데 `_inRoom`에 지난 판 출구 방 사람도 들어간다 → 필요한 병 수는 **입구 홀 + 미로 칸**에 있는 사람만 센다. 늦게 온 사람은 정해진 목표를 함께 쓴다.
- 출구 문 줄무늬: `WorldBuilder.BuildMazeDoor`가 6개 고정 → 8개(병 최대)로 만들고, 필요한 수만 문 폭 안에 가운데 정렬해 보인다. 병 색이 겹칠 수 있으니 수는 목표 줄 숫자로도 보인다.
- 귀신 3종·수는 그대로. 마네킹 등장 조건(미로 안 3명 이상) 그대로.
- `WorldBuilder`: 미로 방 바닥·천장·바깥 벽, 출구 방(`Extent` 기준 좌표), 출구 문 위치, `ZoneAtmosphere._brightAreas`가 새 크기에 맞게. `MazeGrid.InExitRoom`은 `Extent` 기준이라 그대로.
- 다시 짓기: `WorldBuilder.ApplyMazeInterior()` (또는 배치 `-executeMethod WorldBuilder.BatchApplyMazeInterior -quit`).

### 056c 함정
- 순수 모델 `MazeGrid`에 `public readonly List<Trap> Traps` (`struct Trap { int Start; int End; int Kind; int Direction; }`, 칸 번호·방향 = 함정 구간이 놓인 직선 복도).
  - 고르기: 시드로 **직선 복도 3칸 이상**(양 끝 말고는 옆으로 열린 곳 없음) 중 5~6구간. 휴게실·사무실·입구 2걸음·출구 2걸음 이내 제외, 구간끼리 2칸 이상 떨어짐. 종류는 세 가지를 고르게 섞는다.
  - 함정을 하나 넣을 때마다 함정 칸을 막고 입구 → 출구 BFS. 끊기면 그 함정은 취소한다(통로를 끊어서 구간 수를 채우지 않는다). 함정을 지나야 닿는 막다른 길이 생기는 후보를 먼저 본다(검토안 실험: 우선 배치 시 300시드 중 232개 지도에서 후보 2곳 이상).
  - 병 자리: `JarSpots` 앞쪽 **최대 2곳**만 **함정 구간 너머 막다른 길**로 예약한다(함정을 지나야만 닿는 칸). 나머지 자리는 함정을 모두 막아도 입구·출구에서 닿는 칸에서만 고른다. `ServerStart`가 목록 앞에서부터 놓으므로 놓는 병 7·8·9·10개 각각에 대해 "함정 막고도 필요한 수만큼 닿는가"를 검사하고, 안 되면 예약을 줄인다. 후보가 없으면 0개(기존 규칙).
- `MazeMap`이 함정 구간마다 `RaceObstacle`을 만들어 `Configure`. 위상 = 시드에서 계산(모든 기기 같음). 사무소 모습은 기본 도형 + 기존 `Maze_*` 머티리얼.
  | 종류 | 모습 | 움직임 (`RaceObstacle`) | 맞으면 |
  |---|---|---|---|
  | 꺼지는 바닥 | 회색 타일, 칸마다 2×2 = 2.1 m 타일 | `Tile`, 6초 중 2초 사라짐, 0.6초 전 떨림. 한 줄에 늘 1칸 이상 남게 위상 배치 | 아래 깊이 1 m 먹물 구덩이(`FallZone`) → 함정 **앞 칸**으로 페이드 |
  | 셔터 문 | 철제 셔터, 칸 경계마다 1개, 구간에 2~3개 | `Door`, 4초 주기 2초 열림(양 끝 0.3초 움직임 → 완전히 열림 1.4초), 이웃 문은 번갈아 | PC·VR 모두 페이드 → 함정 **앞 칸** |
  | 흔들리는 형광등 | 천장에 매단 긴 형광등 판(빛나는 면, 광원 없음), 몸 높이까지 내려옴 | `Swing` ±60°, 3초, 구간에 2~3개 위상 1초씩 | VR `Stun` + 진동·소리, 데스크톱 `Push` |
- `RaceObstacle` 되돌림: 지금은 마지막 `TutorialCheckpoint`. 미로 함정이면 **이 기기 플레이어가 들어온 쪽** 안전 칸으로 보낸다. 구간마다 양 끝 안전 칸 두 곳을 저장하고 마지막으로 지난 쪽을 기억한다(고정 지점 하나면 반대쪽에서 들어온 사람이 건너편에 도착). 새 지도·퇴장 때 기억을 비운다.
  - `RaceObstacle.Hit`는 지금 데스크톱이면 `Push` 후 바로 끝난다 → 미로 셔터는 이 분기보다 **앞에서** 페이드 복귀로 보낸다. (레이스 방은 056d에서 지워지므로 미로 동작만 맞추면 된다.)
  - 구덩이: `FallZone`은 즉시 `player.Respawn()` → 미로 구덩이는 선택적 콜백으로 `MazeExit`에 요청한다. 잡힘·함정·광장 이동이 겹치지 않게 되돌림은 `MazeExit` 한 곳에서, 페이드 중 시드·구역이 바뀌면 옛 위치로 보내지 않는다.
  - **병은 떨어뜨리지 않는다**(함정 실패로 `ServerDrop`을 부르지 않음). 구덩이 깊이 1 m라 `MazeGrid.TryCell` 높이 하한 −2 m 위 — 서버가 미로 밖으로 판정해 병을 되돌리지 않는지 확인.
- 꺼지는 바닥: 지금 `Floor_Maze`는 통짜 바닥 → 함정 칸만 비우고(행 단위로 합침) 아래 `OuterGround`도 구멍을 덮지 않게. 한 줄에 안전 타일이 하나만 남아도 다음 줄과 대각선일 수 있으니 연속 두 줄을 양방향으로 걸어 건널 시간이 있는지 확인.
- 귀신은 함정 칸에 들어가지 않는다: `MazeDirector` BFS에서 함정 칸을 막음. 순찰 지점·마네킹 등장 칸 = 출구에서 쉼터·함정 칸을 지나지 않고 닿는 칸(지금 쉼터 규칙을 넓힘). → 함정 길은 귀신을 피해 가는 길이 되기도 한다.
- 손도장·손전등은 함정 위에서도 그대로.
- 성능: 함정 구간 6 × 오브젝트 최대 12 → 70개 이하, 그림자 없음, 정적 아님(움직임). `RaceObstacle.Update`가 각자 `Physics.SyncTransforms()`를 부르므로 Quest에서 병목이면 미로 함정만 한꺼번에 옮기고 동기화 한 번으로 묶는다. 런타임 생성 시 자식·위치를 갖춘 뒤 `Awake`가 읽게 한다.

### 056d 레이스 지우기
레이스 방·입구·전용 코드를 지운다. 미로가 쓰는 것은 남긴다. 지운 뒤 `grep -rn "RaceParty\|RaceTimer\|RaceSurvivalPad\|RaceMud\|RaceShift\|RaceHall\|RaceGate" Assets/` 결과가 없어야 한다.

| 지움 | 남김 |
|---|---|
| `Scripts/Race/RaceParty.cs`·`RacePartyRules.cs`·`RaceSurvivalPad.cs`·`RaceTimer.cs`·`RaceMud.cs`, `Editor/Tests/RacePartyRulesTests.cs` (+ `.meta`) | `RaceObstacle.cs`(+ `Motion` enum) — 056c 함정. `RaceParty.ReportHit` 호출만 지움 |
| `WorldBuilder`: `BuildRaceRoom`·`BuildRaceExtras`·`BuildSurvivePad`·`RaceChicane`·`BuildRaceGate`·`ApplyRaceRoom`·`ApplyRaceInterior`, `Race*` 상수·`RaceZoneBounds`, `Build`의 호출, 구역 목록의 레이스 칸 | `RaceRecords.cs` — 미로 팀 기록(`For(ZoneKind.Maze)`, `MazeRun`·`MazeExit`). 기본값 `_kind = ZoneKind.Race`는 `Maze`로 |
| 씬 `World.unity`의 `RaceRoom`·광장 `RaceGate`(빌더 적용 메서드로 지우고 저장, 손으로 고치지 않음) | `ZoneKind.Race = 2` 값(번호 비워 둠, 주석 "지시서 056에서 삭제") |
| `WorldLayout.RaceShift`·`RaceHallPoint`·`RaceGatePoint`·`RaceGateYaw` 등, `HallOf(Race)` 분기 | `PlayerLocomotion.Stun`·`Push` — 함정이 씀 |
| `DebugTeleports` 9번 "레이스 출발" | `AvatarBody.Fling`·`CharacterAppearance.SetTint` — 공용 아바타 기능이라 남겨도 됨(호출자가 없으면 지움) |
| `PlayerLocomotion.SurfaceSpeedScale`(진흙 전용, 다른 호출 없음) | |
| `ServerConsoleMatches` 레이스 파티·기록 칸 + uxml·uss, `ServerConsolePlayers` 구역 필터·이동의 레이스 | `ServerConsoleMatches`의 미로 기록 칸 |
| `SpectatorDirector` 레이스 모드(`O` 순환·버튼, `RaceParty.ServerSpotlight`), `SpectatorView`의 `RaceParty.SpectatorStatus` | 관전 모드 enum 값(번호는 그대로, 버튼 순번을 enum 정수와 직접 비교하지 않음) |
| `DesktopMenu`의 레이스 구역 힌트, `WorldZones.Label`의 레이스 | |

- 광장 서쪽 안내 `PlazaWestSign` = `"아레나 · 미로"`. 입구 빈 자리는 메우지 않아도 된다.
- 저장된 World에 적용: 새 메서드(예: `WorldBuilder.ApplyRemoveRace()`)가 `RaceRoom`·`RaceGate`를 지우고 서쪽 안내·`WorldZones` 구역 목록을 고친 뒤 저장. 이어서 빌더 전체 재생성(`WorldBuilder.Build(false)`)으로도 같은 결과인지 확인.
- 코인: 레이스 코인이 없어진다. 미로 코인은 그대로(+3·+10). 4명이 8병을 나누면 각 16, 한 사람이 8병을 다 부으면 34(상한 아님). 바꾸지 않는다.
- 문서: `AGENTS.md`(+ `docs/agent-rules.md` 사본)의 "장애물 레이스 방" 절과 레이스 언급(관제·관전·디버그·구역 목록), `docs/event-1218.md` 레이스 동선, `docs/video/` 대사에 레이스가 있으면 같이 고친다.
- 위험: 레이스 RPC·NetworkObject가 사라지므로 서버·Quest·Windows를 함께 다시 빌드한다(섞이면 NGO 씬 오브젝트 불일치).

## 완료 조건
- [x] 컴파일 오류 없음, EditMode 전체 통과 (38/38, [검증 기록](../design/055-056-results.md))
- [x] `MazeRulesTests` 갱신: 300 시드 모든 칸 도달(17×17), 같은 시드 같은 벽 해시·같은 함정 목록, 함정이 휴게실·사무실·입구·출구 2걸음 안에 없음, 함정 너머 병 자리(0~2곳)는 함정 구간을 지나야 닿음, **함정을 모두 막아도 놓는 병 7~10개 각각에서 필요한 수만큼 닿고 출구까지 이어짐**, 귀신 순찰 지점이 함정·쉼터 없이 출구에서 닿음, 휴게실 3곳의 3×3 면적이 겹치지 않음(칸 합계 27)
- [ ] 데스크톱: 미로에 들어가면 왼쪽 위 목표 줄이 상태마다 바뀌고, 미로를 나가면 사라짐
- [ ] Host + 데스크톱 클라이언트 2개: 같은 시드 → 같은 함정 위치·같은 움직임(두 화면 비교), 바닥 빠짐·셔터 맞음 → 들어온 쪽 앞 칸(양방향 모두, 병 유지), 형광등 맞음 → 밀림(PC)·Stun(VR) — 동기화(공통 구간 61개 일치)·PC 밀림 약 1.4 m 확인, 되돌림 방향·VR Stun은 기록 없음
- [ ] 혼자 한 판 시간 기록(목표 8~10분), 3명 한 판 시간 기록 → 이 문서에 적고 병 수 조정 여부 판단 — 040 리허설로 넘김
- [x] 광장 서쪽 안내 "아레나 · 미로", 광장에 `RaceGate`·씬에 `RaceRoom` 없음(빌더 전체 재생성 후에도), 위 grep 결과 없음, 관제 [경기 운영]·[접속자]·관전 `O`에 레이스 없음, 미로 팀 기록(`RaceRecords` Maze) 정상
- [x] 출구 문 줄무늬가 필요한 병 수(5~8)만큼 보임, 판 시작 인원에 지난 판 출구 방 사람이 안 들어감
- [ ] 서버·Quest·Windows 클라이언트 다시 빌드 (054 이전·056 이전 빌드와 섞지 않는다) — 최종 빌드(`docs/release.md`)로 넘김

## 확인 절차
- 하위마다: `refresh_unity` → `read_console`(Error) → EditMode → (씬을 고쳤으면) `WorldBuilder.ApplyMazeInterior()` → 저장 → Play.
- 056a는 지금 13×13 미로에서 먼저 확인한다.
- 함정 동기화: 클라이언트 2개를 함정 구간에 세워 꺼지는 바닥 타일이 같은 순간 사라지는지 본다.
- Quest 실기(행사 전 가능하면): 미로 안 프레임(17×17 벽·함정 70개), VR 목표 판 글자 크기, 형광등 Stun이 멀미를 일으키지 않는지.
- 시간이 모자라면 056c → 056b 순으로 뺀다. 056a·056d는 항상 넣는다(레이스는 함정과 상관없이 지움, 2026-12-16 사용자 결정). 056c를 빼더라도 `RaceObstacle`은 지우지 않는다(나중에 함정에 씀).
- 위험: 054도 아직 Quest 실기 확인 전이다. World.unity 변경이 크다(미로 방). 행사 전 리허설에서 미로 한 판을 사람 손으로 끝까지 해 본다.
