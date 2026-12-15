# 039 — 레이스·미로 기록판 분리와 025 연동

상태: 완료
담당: Claude
검토: 생략

## 목표
[028 검토 보고서](../reviews/028-codex-review.md) · R10

두 종목의 완주 기록을 서로 다른 서버 기록판에 제출한다. 025에서 미로 기록판을 추가해도 레이스 기록 조회와 초기화 대상이 바뀌지 않게 한다.

## 범위
- 수정 — `Assets/_Project/Scripts/Race/RaceRecords.cs`, `Race/RaceTimer.cs`, `Server/ServerConsole.cs`. 025와 같은 파일은 순차 작업한다.
- 신규 파일 없음. `docs/specs/025-horror-maze.md`, `Scripts/Maze/`, 미로 좌표·입구, 빌더와 생성 씬은 이 작업에서 변경하지 않는다. 미로 연결은 025 담당자에게 인계한다.

## 재사용할 기존 코드
- `ZoneKind.Race/Maze`, `RaceRecords.SubmitRpc/ServerReset/Top`, `RaceTimer.Finish`, `ServerConsole.DrawRace`를 사용한다. `WorldBuilder.BuildRaceRoom`의 기존 레이스 기록 오브젝트는 유지한다.

## 설계
- 등록 순서에 따라 바뀌는 단일 `Instance` 대신 종목별 참조를 제공한다. 예시로 `RaceRecords.For(ZoneKind kind)`와 직렬화한 종목 필드를 사용한다. 기존 씬에 새 값이 없을 때는 명시적으로 `ZoneKind.Race`를 기본으로 둔다.
- 활성 기록판을 종목별로 등록하고 해제할 때 같은 객체인지 검사한다. 같은 종목의 중복 등록은 경고하고 기존 대상을 덮지 않는다. 정적 저장소는 `SubsystemRegistration`에서 비운다. 미등록 종목을 다른 종목으로 대체하지 않는다.
- 타이머와 관제 레이스 패널은 레이스만 조회한다. `_best`, `_top`과 초기화는 인스턴스별로 유지한다. 서버 발신자 검증과 3~600초 조건, 상위 10명, 메모리 저장 정책은 유지한다.
- 025 담당자에게 빌더에서 미로용 기록판을 `ZoneKind.Maze`로 설정하고 탈출·관제·초기화에서 미로 참조만 쓰도록 정확한 API를 현황판에 남긴다. 025가 먼저 진행되었으면 기존 호출부와 호환을 확인하고 통합 검증을 별도로 기록한다.

## 완료 조건
- [x] 컴파일 오류가 없다. 기존 레이스 단독 씬에서 기록과 관제 상위 3개가 유지된다.
- [x] 두 판의 생성 순서와 무관하게 조회·갱신·초기화가 독립적이다. 025 연동 결과 또는 담당자에게 전달할 미검증 항목이 기록된다.

## 확인 절차
1. PaintWorld에서 `refresh_unity` → `read_console`(Error)로 확인하고 에디터 Host와 같은 변경을 포함한 Windows 클라이언트 1대로 검증한다.
2. 저장하지 않는 격리 테스트에서 두 종목을 반대 순서로 등록하고 각각 다른 기록을 넣는다. 레이스만 초기화한 뒤 미로 기록을 확인하고 반대 순서도 검증한다.
3. Play를 두 번 실행해 이전 참조가 남지 않는지 확인한다. 025 통합 때 실제 서버·클라이언트의 완주, 중간 접속과 관제 표시를 재확인한다.

## 결과 (2026-12-14 Claude)
- `RaceRecords`에 `[SerializeField] ZoneKind _kind = ZoneKind.Race`(예전 씬은 값이 없어 레이스), 정적 `Dictionary<ZoneKind, RaceRecords>`(`SubsystemRegistration`에서 비움), `RaceRecords.For(kind)`(없으면 null), `Kind`. Awake에서 같은 종목이 이미 있으면 경고하고 등록하지 않음, OnDestroy는 자기 자신일 때만 지움. `Instance`는 없앰.
- `RaceTimer.Finish`·`ServerConsole.DrawRace`(상위 3·초기화)는 `RaceRecords.For(ZoneKind.Race)`만 씀.
- 확인: 컴파일 오류 없음. 저장 안 하는 에디터 격리 테스트(레이스→미로, 미로→레이스 두 순서): 종목마다 다른 인스턴스·다른 `_best`, 같은 종목 중복은 등록 안 됨, 중복을 지워도 원래 등록 유지, 레이스를 지워도 미로 유지, 광장은 null. World 씬 Host Play: 레이스 기록판 스폰·`SubmitRpc`(1초는 버림, 37.25초 최고 기록 유지) → `ServerReset` 뒤 0행. Play 두 번째에도 새 씬 오브젝트를 가리킴.
- 못 한 것: Windows 클라이언트 1대 검증(빌드 안 함, 040 최종 빌드 때), 실제 미로 기록판과의 통합(025).

### 025 담당자에게 (미로 연결 API)
- 빌더: 미로 방에 `RaceRecords`를 하나 더 만들고 SerializedObject로 `_kind` = `ZoneKind.Maze`(enum 값 3), `_boards` = 미로 기록판 Text들. 레이스 쪽 `BuildRaceRoom`은 건드리지 않는다(기본 Race).
- 탈출 제출: `RaceRecords.For(ZoneKind.Maze)?.SubmitRpc(seconds)` (`IsSpawned` 확인, 3~600초 범위는 그대로 — 미로가 10분을 넘을 수 있으면 상수 조정 필요).
- 관제: 미로 칸은 `RaceRecords.For(ZoneKind.Maze)`의 `Top`·`ServerReset()`만 쓴다. `DrawRace`의 레이스 참조는 바꾸지 않는다.
- 통합 검증: 두 판에 각각 기록 → 레이스만 초기화 → 미로 유지(반대도), 중간 접속 기기에 두 판이 각각 보이는지.
