# 023 — 물감 게임 라운드

상태: 완료
<!-- 담당: Claude / Codex / 누구나. 검토: 필요 / 생략 (필요면 구현 완료 → 다른 에이전트가 검토 완료) -->
담당: Claude
검토: 생략

## 목표
물감 아레나는 지금 시간 제한이 없고, 운영자가 손으로 초기화한다. Splatoon 영역 배틀처럼 3분 라운드 → 결과 → 다음 라운드가 자동으로 돌게 해서 "누가 이겼다"는 순간을 만든다.

## 범위
- 새로 만들 파일: `Assets/_Project/Scripts/Paint/ArenaMatch.cs`
- 수정할 파일:
  - `Paint/TurfManager.cs` — 라운드 시작 때 초기화, `ClearRpc`에서 월드 자국도 비움
  - `Paint/PaintArena.cs` — `ClearWorldSplats()`
  - `Paint/PaintPlayerState.cs` — HP·잉크 가득, 라운드 중이 아니면 쏘기 거절 확인 지점
  - `Paint/PlayerPaintGun.cs`, `PlayerPaintGun.Special.cs` — `FireRpc`·`StartSpecialRpc`·`SwingRpc`·`WipeRpc` 서버 거절
  - `Paint/PaintScoreboard.cs` — 남은 시간, 결과 화면
  - `Paint/PaintHud.cs` — 남은 시간
  - `Paint/PaintSfx.cs` — 카운트다운 삑, 끝 호루라기
  - `Server/ServerConsole.cs` — 모드 전환, "지금 라운드 끝내기"
  - `Server/SpectatorView.cs` — 남은 시간
  - `Assets/Editor/WorldBuilder.cs` — TurfManager 오브젝트에 `ArenaMatch` 추가
  - `AGENTS.md`
- 건드리면 안 되는 것: 칠하기 판정, 무기 수치

## 재사용할 기존 코드
- `TurfManager.ServerReset()` — 칸·점수·다운 수·필살기 초기화 + `ClearRpc`
- `PaintArena.TryGetRespawnPoint`, `PaintPlayerState`의 `RespawnRpc` — 부활 위치로 보내기
- `PaintArena.Contains` — 아레나 안에 있는 사람
- `PaintPlayerState.Downed` 이벤트, `_downs` — 결과의 "가장 많이 다운시킨 사람"
- 지시서 014 "시간 제한 모드" 설계

## 설계
- `ArenaMatch : NetworkBehaviour` (TurfManager와 같은 오브젝트, 정적 `Instance`)
  - `NetworkVariable<byte> _mode` (0 자유, 1 라운드, 기본 1)
  - `NetworkVariable<byte> _state` (0 대기, 1 카운트다운, 2 진행, 3 결과)
  - `NetworkVariable<double> _stateEnd` (NGO `ServerTime.Time` 기준)
  - 결과: `NetworkVariable<FixedString…>` 또는 작은 구조체 = 1~3위 색 인덱스·%와 MVP clientId·다운 수
- 서버 흐름:
  - 대기: 아레나에 사람이 1명 이상이면 카운트다운 5초
  - 진행 3분 (`RoundSeconds = 180`)
  - 결과 15초
  - 결과 뒤 아레나에 사람이 있으면 카운트다운, 없으면 대기
  - 자유 모드로 바꾸면 대기 상태에서 멈춘다 (지금처럼 무제한)
- 카운트다운 시작할 때:
  - `TurfManager.ServerReset()`
  - 아레나 안의 각 플레이어: 다운 해제, HP·잉크 가득, `RespawnRpc`로 부활 위치
- 카운트다운·결과 중: 서버가 쏘기·필살기·휘두르기·닦기 RPC를 버린다. 클라이언트도 `ArenaMatch.CanFire`를 보고 총을 쏘지 않는다 (잉크를 쓰지 않게).
- 진행 중에 들어온 사람은 바로 참가한다.
- 화면:
  - 점수판 위에 `2:41` 타이머. 마지막 10초는 빨간색 + 초마다 삑.
  - 결과 15초 동안 점수판이 "1위 ● 빨강 42% 민수·지수" 3줄 + "MVP 민수 (다운 5)".
  - HUD에 타이머 한 줄, 관전 화면에 타이머 칩.
- 관제 앱: `[자유 | 라운드]` 전환, `[지금 끝내기]`(진행 → 결과). 기존 "물감 초기화"는 그대로 둔다.
- 정적 `Instance`는 `SubsystemRegistration`으로 초기화한다.

## 완료 조건
- [x] 컴파일 오류 없음
- [x] 라운드 한 바퀴(시간을 줄인 디버그 값으로): 카운트다운 → 진행 → 결과 → 다음
- [x] 카운트다운·결과 중 쏘기가 막히고, 시작 때 바닥·몸·벽 자국이 모두 비워진다
- [x] 늦게 접속한 클라이언트도 남은 시간이 같다
- [x] 자유 모드에서는 지금과 같다

## 확인 절차
- 에디터 Host + 데스크톱 클라이언트. 디버그일 때 `RoundSeconds`를 30초로 줄이는 상수를 둔다 (`AppConfig.Debug`).
