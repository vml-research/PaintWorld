# 055·056 검증 기록

구현: Codex (2026-12-16, 사용량 소진으로 마무리 보고 없이 멈춤). 정리·재확인: Claude (2026-12-16).
화면 목록의 적용 여부는 [ui-guide.md §7](ui-guide.md)에 있다.

## Claude 재확인 (2026-12-16)
- 컴파일: `refresh_unity` 뒤 콘솔 Error 0.
- EditMode: 38/38 통과 (`MazeRulesTests`·`ArenaRulesTests`·`UiPaletteTests`).
- 레이스 잔재: `grep -rn "RaceParty\|RaceTimer\|RaceSurvivalPad\|RaceMud\|RaceShift\|RaceHall\|RaceGate" Assets/` 결과 없음. `World.unity` 안 `RaceRoom`·`RaceGate` 0건. 코드·UXML·USS의 "레이스" 글자 0건.
- 광장 서쪽 안내: `WorldBuilder.PlazaWestSign = "아레나 · 미로"`.

## Codex 확인 (Codex 마지막 메시지 기준, Claude가 다시 실행하지 않음)
- 함정 동기화: 두 클라이언트, 두 번째 지도에서도 공통 시간 구간 61개 모두 일치. 서버 시간 차이 5 ms로 찍힌 두 화면에서 같은 쪽 바닥 타일이 사라짐.
- 형광등: 맞았을 때 두 데스크톱 클라이언트 모두 최대 약 1.4 m 밀림.
- 출구 문 줄무늬: 필요한 병 5·6·7·8개 각각 개수와 가운데 정렬 확인.

## 토큰을 거치지 않는 색 (055 완료 조건)
`grep -rn "new Color(" Assets/_Project/Scripts --include=*.cs` (UiPalette 제외) 34건. 모두 UI가 아니라 예외로 둔다.

| 파일 | 건수 | 이유 |
|---|---|---|
| `Paint/PaintPalette.cs` | 16 | 물감 색 (게임 데이터) |
| `Maze/MazeMap.cs` | 7 | 형광등 깜빡임·벽/바닥 절차 텍스처 |
| `Maze/ZoneAtmosphere.cs` | 3 | 안개·환경광·손전등 |
| `Maze/MazeBeams.cs` | 2 | 손전등 원뿔 메시 정점색 |
| `Maze/MazeRun.cs` | 2 | 출구 문 빈 줄무늬 재질 색, 손도장 텍스처 |
| `Maze/MazeExit.cs` | 1 | 잡힘 회색 비네트 재질 |
| `World/TutorialCheckpoint.cs` | 1 | 체크포인트 통과 재질 색 |
| `Paint/PaintArena.cs`, `World/FallZone.cs` | 2 | 에디터 Gizmo |

## 확인하지 못한 것
- 056: 혼자 한 판·3명 한 판 시간 (목표 8~10분 / 5~7분) → 040 리허설에서 재고 병 수(`MazeRunRules.NeededJars`) 조정 여부 판단.
- 056: 바닥 빠짐·셔터 → 들어온 쪽 앞 칸 복귀(양방향, 병 유지), VR 형광등 Stun은 기록 없음.
- 055: 화면별 전후 캡처는 남아 있지 않다.
- 서버·Quest·Windows 클라이언트 재빌드 (`docs/release.md` 순서). 054·056 이전 빌드와 섞지 않는다.

## 헤드셋 확인 항목 (Quest 실기, 사람)
- 미로 목표 판(`MazeGoalPanel`, 다른 손 위): 글자 읽힘, 왼손잡이일 때 들고 있는 병과 겹치지 않음.
- 설정 창·타이틀·캐릭터 패널·아레나 로비 판: Pretendard 글자 가독성, 레이로 누르기와 누름 표시.
- 미로 안 프레임: 17×17 벽 + 함정 오브젝트, 72fps 유지.
- 형광등 Stun이 멀미를 일으키지 않는지.
