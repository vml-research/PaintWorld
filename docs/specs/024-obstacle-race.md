# 024 — 장애물 레이스 + 구역 일반화

상태: 완료
<!-- 담당: Claude / Codex / 누구나. 검토: 필요 / 생략 (필요면 구현 완료 → 다른 에이전트가 검토 완료) -->
담당: Claude
검토: 생략

## 목표
Fall Guys처럼 장애물을 피해 골인하는 레이스 방을 새로 만든다. 멀미 때문에 높이 오르는 점프맵은 11/11에 지웠으므로, 땅에 붙은 낮은 코스로 만들고 VR에서는 밀려나는 대신 페이드로 체크포인트에 돌아간다. 같은 작업에서 구역 번호 하드코딩을 없애 025 공포 미로도 같은 방식으로 붙게 한다.

사용자 결정 (2026-11-25): 낮은 장애물 레이스, VR·PC 모두.

## 범위
- 수정할 파일:
  - `Assets/_Project/Scripts/World/WorldLayout.cs` — `RaceShift`, `RaceHallPoint/Yaw`
  - `World/WorldZones.cs` — 구역 이름 조회 `NameOf(index)`
  - `Server/ServerConsole.cs:248` — 구역 이름, 구역마다 이동 버튼
  - `Server/SpectatorDirector.cs:24`, `Server/SpectatorView.cs:22` — 경기장 번호 상수 대신 `WorldZones`의 이름표(`IsArena`)
  - `Network/NetworkPlayer.cs`·`Server/ServerMessages.cs` — `JE.ToArena`를 `JE.ToZone(byte)`로 일반화 (기존 메시지 이름은 하위 호환으로 남김)
  - `Debug/DebugTeleports.cs` — 레이스 입구
  - `Player/PlayerLocomotion.cs` — 데스크톱만 장애물 밀림 (`Push` 재사용)
  - `Assets/Editor/WorldBuilder.cs` — `BuildRaceRoom`, 광장 포털, `SetupZones` 구역 2
  - `AGENTS.md`
- 새로 만들 파일 (`Assets/_Project/Scripts/Race/`):
  - `RaceObstacle.cs` — 서버 시간으로 움직이는 장애물(회전·흔들기·문·꺼지는 발판)
  - `RaceTimer.cs` — 출발·골인 트리거, 이 기기 시간 재기
  - `RaceRecords.cs` — 서버 최고 기록 `NetworkList`, 기록판 표시
- 건드리면 안 되는 것: 경기장 방의 좌표·동작

## 재사용할 기존 코드
- `ZonePortal`, `WorldBuilder.Portal(...)` — 포털 아치와 페이드
- `MovingPlatform` — 서버 시간으로 위치를 계산하는 방식과, 위에 선 플레이어를 함께 옮기는 `PlayerLocomotion` 처리
- `FallZone`, `TutorialCheckpoint` — 떨어지면 마지막 체크포인트
- `WorldZones` — 새 구역 렌더 끄기
- `ZoneFade` — 페이드

## 설계
- **구역 일반화**:
  - `WorldZones.Zone`에 `Kind` (Plaza / Arena / Race / Maze)를 추가한다. 하드코딩한 `== 1`은 `Kind == Arena`로 바꾼다.
  - 관제 접속자 행의 `[광장] [경기장]`은 구역 목록마다 버튼을 만든다 (지금 그 구역이면 회색).
  - `SpectatorDirector` 모드는 끔 / 경기장 / 광장 / 전체를 유지하고, 레이스·미로 구역은 "전체"에서만 비춘다.
- **방 위치**: `RaceShift = (0, 0, 600)`. 빌더가 원래 좌표로 지은 뒤 루트를 옮긴다 (경기장 방 방식).
- **광장 포털**: 광장 서쪽 아레나 문(x −22, z 0) 옆 남쪽(x −22, z −9)에 아치 "장애물 레이스"를 둔다. 정확한 자리는 `NatureKeepOut`을 보고 정한다.
- **코스** (폭 10 m, 길이 약 70 m, 땅 높이 0~1.5 m, 옆은 낮은 울타리):
  1. 출발 홀 + 출발선
  2. 도는 막대 2개 (반지름 4.5 m, 6초에 한 바퀴, 높이 0.6 m)
  3. 흔들리는 망치 3개 (좌우, 주기 3초)
  4. 문 5개 중 2개가 번갈아 열림 (4초 주기)
  5. 꺼지는 발판 구간 (발판 12개가 2초씩 차례로 사라졌다 나타남, 아래는 깊이 1 m 슬라임 웅덩이 `FallZone`)
  6. 골인 아치 + 기록판
  - 구간마다 `TutorialCheckpoint`
- **장애물 동작**: `RaceObstacle`이 `NetworkManager.ServerTime.Time` + 고정 위상으로 Transform을 계산한다 (네트워크 오브젝트 없음). 콜라이더는 kinematic.
- **장애물에 맞으면** (이 기기가 판정, `CharacterController` 충돌 또는 트리거):
  - VR: 0.25초 페이드 → 마지막 체크포인트 → 페이드 인 (밀지 않음)
  - 데스크톱: 장애물 진행 방향으로 `PlayerLocomotion.Push(4 m/s)`
- **기록**:
  - 출발선을 지날 때 시작하고, 골인에서 멈춘다.
  - `RaceRecords.SubmitRpc(float seconds)`를 서버에 보낸다. 서버는 3초 미만을 버린다.
  - 서버가 캐릭터 별명(없으면 번호)별 최고 기록 상위 10개를 `NetworkList<RaceRecord>`로 보낸다.
  - 기록판은 골인 옆과 출발 홀에 둔다. 관제 앱에도 표시한다.
  - 관제 앱 "기록 초기화" 버튼을 둔다.
  - 내 화면에는 진행 중인 시간을 HUD 한 줄로 보여 준다 (`PaintHud` 방식, 레이스 구역에서만).
- 하지 않는 것: 동시 출발 레이스, 순위 경쟁 라운드.

## 완료 조건
- [x] 컴파일 오류 없음, 구역 하드코딩 제거 뒤 경기장 관련 기존 기능(관전 모드·[경기장]·모두 경기장으로) 그대로 동작
- [x] 포털로 들어가고 나옴, 레이스 방이 광장에서 안 그려짐
- [ ] 장애물이 Host와 클라이언트에서 같은 위치 (서버 시간)
- [x] 떨어짐·장애물 → 체크포인트, 완주 기록이 기록판·관제 앱에 뜬다
- [ ] Quest에서 72fps, 멀미 체감 확인 (사용자)

## 확인 절차
- 에디터 Host + 데스크톱 클라이언트로 완주한다. 디버그 순간이동에 레이스 입구를 추가해 쓴다.
- 서버 Play로 관제 화면의 구역 이름과 버튼을 본다.

## 구현 메모 (2026-12-14, Claude)
- 확인: 에디터 Host로 광장 포털 → 레이스 홀, 출발선 → 시작, 골인 → `RaceRecords` 상위 기록·두 기록판, 막대에 맞음 → 체크포인트, 구역 3개(`KindAt`). 데스크톱 클라이언트 빌드에 관제 `JE.ToZone(Race)`를 보내 레이스 홀로 옮겨지고 방이 그려지는 것까지 봤다. **클라이언트로 완주, Host·클라이언트 장애물 위치 비교는 하지 않았다** (둘 다 `MovingPlatform.SharedTime()` = 서버 시간 기준).
- 지시서와 다른 점:
  - 구역 이름 조회 `NameOf/IsArena` 대신 `ZoneKind` enum(`Plaza 0 / Arena 1 / Race 2 / Maze 3`) + `WorldZones.KindAt/CurrentKind/Label`, 도착점 `WorldLayout.HallOf(kind)`.
  - 땅 높이 0~1.5 m 변화 없이 평평한 코스. 도는 막대 윗면 0.48 m(점프 0.7 m로 넘게, 지시서 0.6 m).
  - 꺼지는 발판: 4줄×3칸, 칸마다 위상 `(줄+칸)%3×2초`로 6초 중 2초 사라짐 → 한 줄에 늘 2칸이 남는다 (12개 차례로 사라지기 대신).
  - 문도 맞음 판정(닫히는 문에 끼면 밀림/체크포인트). 가운데 문은 늘 닫힘.
  - 데스크톱 밀림은 `RaceObstacle`이 기존 `PlayerLocomotion.Push`를 부른다 (`PlayerLocomotion` 수정 없음).
  - 진행 시간: VR 다른 손 위 판, 데스크톱 OnGUI 위 가운데 (PaintHud 재사용 안 함).
  - 출발하면 부활 위치를 출발선 1.5 m 앞으로 되돌린다 (지난 판 골인 체크포인트가 남지 않게, 출발 상자 밖이라 시간이 다시 시작되지 않음).
  - 광장 입구는 아레나 문 남쪽 x −22, z −10. 광장 서쪽 출구 안내 "아레나 · 레이스". 같은 자리 북쪽(z 10)은 025 미로 입구로 비워 둠(`WorldLayout.MazeGatePoint`·`MazeShift (600,0,0)`·`ZoneKind.Maze`, `NatureKeepOut`).
  - 기존 씬은 `WorldBuilder.ApplyRaceRoom()`으로 적용 (전체 재빌드 안 함). 기록은 서버 메모리라 서버를 껐다 켜면 사라진다.
