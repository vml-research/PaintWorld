# 광장 거울 한 줄 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 광장 북쪽 벽에 거울 5개를 한 줄로 두고 거울마다 위에 캐릭터 패널을 두며, 스폰을 그 정면으로 옮긴다.
**Architecture:** 빌더(`WorldBuilder`·`CharacterSetupBuilder`)가 정본이다. 광장 부분만 기존 World 씬에 다시 적용하는 `WorldBuilder.ApplyPlazaMirrorRow()`를 둔다. 런타임은 패널 복제에 필요한 두 곳(`CharacterSelectPanel` ←→, `CharacterService.LoadList` 캐시)만 고친다.
**Tech Stack:** Unity 6000.3 Editor 스크립트, MCP for Unity
**Spec:** `docs/specs/027-plaza-mirror-row.md`

## Global Constraints
- 거울 x = −4.4, −2.2, 0, 2.2, 4.4 / z = `PanelWallZ − 0.35` / 유리 0.4~1.6 m
- 패널 중심 y 2.25, z = `PanelWallZ − 0.25`, 크기 그대로
- 스폰 x = −4 + (i % 5)·2, z = 7.5 − (i / 5)·1.6
- `ListCacheSeconds` = 4
- 정적 상태는 `SubsystemRegistration`으로 초기화한다. `CharacterPreview` 스텐실·선택 로직, 마을 거울, 경기장·지형은 건드리지 않는다.

## Review Focus
- 같은 이름의 오브젝트가 여러 개일 때 `FindRoot("CharacterSelectPanel")`가 원본을 잡는지 → 복제본은 `_1~_4` 이름으로 둔다.
- 광장 다시 적용을 두 번 실행해도 거울·패널이 늘어나지 않는지 → 적용 전에 `_E/_W/_S`·`_1~_4`를 지운다.
- 경기장에서 복제 패널이 렌더되는지 → `WorldZones` 광장 roots에 포함됐는지 확인한다.
- `LoadList` 실패 뒤 대기자가 영원히 기다리는지 → 실패도 대기자에게 null로 알린다.
- 데스크톱 ←→ 한 번에 한 칸만 넘어가는지.

---

### Task 1: 런타임 (패널 키보드 + 목록 캐시)
**Files:** Modify `Assets/_Project/Scripts/World/CharacterSelectPanel.cs`, `Assets/_Project/Scripts/Character/CharacterService.cs`
- [ ] `CharacterSelectPanel`: 정적 `_lastStepFrame`을 두고, `Step` 앞에서 `Time.frameCount`가 같으면 건너뛴다. `SubsystemRegistration`으로 초기화한다.
- [ ] `CharacterService.LoadList`: 마지막 성공 결과와 시각을 보관한다. 4초 안이면 바로 돌려준다. 받는 중이면 대기 목록에 붙인다. 끝나면 모두에게 알리고, 실패는 캐시하지 않는다.
- [ ] `refresh_unity` → 콘솔 Error 0

### Task 2: 빌더 + 씬 적용
**Files:** Modify `Assets/Editor/CharacterSetupBuilder.cs` (`MirrorBottom/Top`), `Assets/Editor/WorldBuilder.cs` (`BuildPlaza`, `SetupSpawnPoints`, `SetupZones` hubRoots, 새 `ApplyPlazaMirrorRow`), Scene `World.unity`
- [ ] 거울 크기 0.4/1.6
- [ ] `BuildPlaza`: 거울 줄 + 패널 복제(`PlacePanel`), `Sign_Photo` 이동, `_E/_W/_S` 제거
- [ ] `SetupSpawnPoints` 새 좌표
- [ ] hubRoots 필터를 `CharacterSelectPanel` 컴포넌트로
- [ ] `ApplyPlazaMirrorRow()`: 거울 갱신 → 예전 복제 삭제 → 거울·패널·안내판 배치 → 스폰 → 구역 → 저장
- [ ] MCP로 실행 → 계층 확인 → Host Play 확인 (지시서 완료 조건)
