# 027 — 광장 거울 한 줄 + 거울마다 캐릭터 패널

상태: 완료
<!-- 담당: Claude / Codex / 누구나. 검토: 필요 / 생략 (필요면 구현 완료 → 다른 에이전트가 검토 완료) -->
담당: Claude
검토: 생략

## 목표
광장 배치가 이상하다는 사용자 의견(2026-12-14). 지금은 스폰(z −1.5~−6.3)에서 북쪽 벽(z 12.85)까지 14~19 m 떨어져 있다. 벽 가운데 거울 1개 옆에 패널 하나가 붙어 있고, 거울 3개는 광장 밖 동·서·남(±16 m)에 흩어져 있다.
바꾼 뒤에는 이렇게 된다. 학생이 스폰하면 바로 정면 벽에 거울 5개가 한 줄로 있다. 거울마다 위에 캐릭터 선택 패널이 있어서 자기 거울 앞에서 고르고 바로 자기 모습을 본다. 학생이 한곳에 몰리지 않는다.

사용자 결정 (2026-12-14):
- 거울을 시작 구역 정면에 한 줄로 두고, 캐릭터 선택 패널을 거울 위에 둔다.
- 패널은 **거울마다 하나**를 둔다.
- 방법: 빌더 코드를 고친 뒤 **광장 부분만** 기존 World 씬에 적용한다 (월드 전체 재생성 안 함).
- 목록 받기: `CharacterService.LoadList`가 짧게 캐시한다 (패널이 여러 개여도 기기당 요청은 그대로).
- 순서: 023 다음, 021보다 먼저 한다.

## 접근 방법 (고려한 것)
- 씬 반영
  - **A (선택)**: 빌더를 고치고 광장 거울·패널·스폰·구역 목록만 기존 씬에 다시 만든다. 지형·경기장 칠하기 메시를 건드리지 않아 행사 직전에 위험이 적다 (020도 이 방식).
  - B: `WorldBuilder.Build(false)`로 전체를 다시 만든다. 빌더와 씬이 완전히 같아지지만 지형·경기장 메시를 모두 새로 만들어 다시 확인할 것이 많다.
- 패널 목록
  - **A (선택)**: `LoadList`가 4초 안에 받은 결과를 다시 쓰고, 받는 중인 요청은 함께 기다린다. 고칠 곳이 한 군데다.
  - B: 가장 가까운 패널만 받고 나머지에 복사한다. 패널끼리 엮여 복잡하다.

## 범위
- 수정할 파일:
  - `Assets/Editor/WorldBuilder.cs`
    - `BuildPlaza`: 거울 줄, 패널 복제, 사진 안내판 옮김
    - `SetupSpawnPoints`: 스폰을 북쪽으로
    - `SetupZones`: 광장 구역에 복제 패널 포함
    - 광장만 다시 적용하는 메뉴/메서드
  - `Assets/Editor/CharacterSetupBuilder.cs` — 거울 크기 `MirrorBottom`/`MirrorTop`
  - `Assets/_Project/Scripts/World/CharacterSelectPanel.cs` — 데스크톱 ←→가 패널 수만큼 넘어가지 않게
  - `Assets/_Project/Scripts/Character/CharacterService.cs` — `LoadList` 4초 캐시 + 같이 기다리기
  - `Assets/_Project/Scenes/World.unity` — 광장 부분만
  - `AGENTS.md` — 거울 줄 설명
- 건드리면 안 되는 것:
  - `CharacterPreview`의 거울 하나 고르기·스텐실(64)·RenderObjects
  - 마을 포토존 거울 `CharacterMirror_Village`
  - 경기장·지형·마을 오브젝트
  - Title 씬 (타이틀 캐릭터 선택은 그대로)

## 재사용할 기존 코드
- `WorldBuilder.PlaceMirror(name, position, forward)` — `CharacterMirror`를 복제한다. 패널도 같은 방식으로 `CharacterSelectPanel`을 복제한다.
- `WorldBuilder.MoveRoot`, `FindRoot`
- `CharacterPreview` (020) — 기기마다 머리에서 앞쪽 10 m 안의 가장 가까운 거울 하나만 비춘다. 거울을 붙여 놓아도 그대로 동작한다.
- `CharacterSelectPanel` — 정적 상태가 없어 복제해도 된다. 선택은 `LocalPlayerChoice`·`NetworkPlayer`로 모든 패널이 공유한다 (`CurrentId`가 바뀌면 각 패널이 다시 그림).

## 설계
- **좌표** (광장 북쪽 벽은 그대로 `PanelWallZ` 12.85, 폭 12 m, 북쪽 길 x ±8.5도 그대로)
  - 거울 5개: x = −4.4, −2.2, 0, 2.2, 4.4, z = `PanelWallZ − 0.35`, 남쪽(스폰 쪽)을 본다. 프레임 바깥이 x ±5.2라 벽 안에 들어간다.
    - 가운데는 기존 `CharacterMirror`를 옮기고, 나머지 4개는 `PlaceMirror`로 `CharacterMirror_1`~`_4`를 만든다.
    - 기존 `CharacterMirror_E/_W/_S`는 만들지 않는다 (줄로 옮김).
  - 거울 크기: `MirrorBottom` 0.4, `MirrorTop` 1.6 (지금 0.1~2.5)
    - 평면거울은 키의 절반이면 온몸이 비친다. 눈높이 1.3 m 아바타는 0.65~1.35 m만 있으면 된다.
    - `SetupPreview`의 `sizeOk` 검사가 크기 변경을 보고 거울을 다시 만든다.
    - 이름표는 `top + 0.15` = 1.75 m 그대로다.
  - 패널 5개: 각 거울 바로 위, 중심 y 2.25(1.85~2.65 m, 크기 1.2×0.8 m 그대로), z = `PanelWallZ − 0.25`. 가운데는 기존 `CharacterSelectPanel`을 옮기고, 나머지는 `CharacterSelectPanel_1`~`_4`로 복제한다.
    - 1.5 m 앞에서 눈높이 1.3 m로 보면 패널 중심이 위로 약 32°다. 앉아서 레이로 누를 수 있는 높이다.
  - `Sign_Title`(y 3.1, 2.75~3.45 m)은 그대로 둔다. 패널 위쪽 끝 2.65 m와 겹치지 않는다.
  - `Sign_Photo`(지금 x 3.7, y 1.6)는 거울 줄과 겹친다. 그래서 광장 안 스폰 동쪽에 혼자 서는 안내판으로 옮긴다. 대략 (8, 1.6, 6)에서 스폰 쪽을 본다. 정확한 자리는 만드는 사람이 정한다.
  - 스폰 20곳: 벽을 당기지 않고 스폰을 북쪽으로 옮긴다. 이렇게 하면 벽·안내판·북쪽 길이 그대로라 바뀌는 것이 적다.
    - x = −4 + (i % 5)·2, z = 7.5 − (i / 5)·1.6 → z 7.5, 5.9, 4.3, 2.7. 북쪽을 본다.
    - 거울 유리(z 12.5)까지 맨 앞줄 5 m, 맨 뒷줄 9.8 m라 모두 `CharacterPreview` 선택 거리 10 m 안이다. 스폰하자마자 자기 모습이 보인다.
- **구역**: `SetupZones`의 광장 `hubRoots` 필터를 이름(`"CharacterSelectPanel"`) 대신 `CharacterSelectPanel` 컴포넌트로 바꾼다. 그래야 복제 패널도 경기장에 있을 때 꺼진다.
- **데스크톱 ←→**: 패널 5개가 각자 `Step`을 부르면 한 번 누를 때 5칸을 넘어간다.
  - 정적 `_lastStepFrame`을 두어 같은 프레임에는 한 패널만 넘기게 한다.
  - 이 필드는 `SubsystemRegistration`으로 초기화한다.
- **목록 캐시**: `CharacterService.LoadList`
  - 마지막으로 성공한 목록이 4초(`ListCacheSeconds`) 안이면 바로 돌려준다.
  - 받는 중인 요청이 있으면 대기자로 붙인다.
  - 실패는 캐시하지 않는다.
  - 다른 호출자(`CharacterGallery` 5초, `TitleMenu`)가 받는 목록은 최대 4초 늦을 수 있다. 버전 갱신이 최대 4초 늦어지는 것은 받아들인다.
  - 정적 상태가 생기면 `SubsystemRegistration`으로 초기화한다.
- **씬 적용**: `WorldBuilder`에 광장만 다시 적용하는 메서드를 둔다 (MCP에서 부르기, 확인 창 없음). 하는 일:
  - `CharacterSetupBuilder` 거울 갱신 (크기)
  - 예전 `CharacterMirror_E/_W/_S`·`_1~_4`·`CharacterSelectPanel_*` 삭제
  - `BuildPlaza`의 거울·패널·`Sign_Photo` 부분 다시 배치
  - `SetupSpawnPoints`
  - `SetupZones`
  - 씬 저장
  - `Environment` 아래 다른 오브젝트는 건드리지 않는다.

## 완료 조건
- [x] 컴파일 오류 없음
- [x] 씬: 북쪽 벽에 거울 5개 한 줄, 각 위에 패널, 동·서·남 거울 없음, 마을 거울 그대로
- [x] Host Play: 스폰하자마자 정면 거울에 내 모습. 옆 거울 앞으로 가면 그 거울로 바뀜
- [x] 어느 패널로 바꿔도 모든 패널 가운데 카드와 거울 모습이 같이 바뀜
- [x] 데스크톱 ← → 한 번에 한 칸
- [x] 경기장에 가면 패널 5개 모두 안 그려짐 (`WorldZones`)
- [x] 캐릭터 서버 로그에서 기기 하나의 `/api/characters` 요청이 5초에 약 1번
- [x] `git diff`에서 씬 변경이 광장 오브젝트·스폰·구역뿐 (Unity 재저장 순서 차이 제외)

## 확인 절차
- `refresh_unity` → `read_console`(Error)
- 광장 적용 메서드 실행 → 계층 구조 확인 → Host Play (데스크톱 모드):
  - 스폰 → 거울
  - 패널 클릭·←→
  - 경기장 포털 왕복
- 거울 높이·패널 누르기 편한지는 Quest에서 리허설 때 본다 (사용자).
