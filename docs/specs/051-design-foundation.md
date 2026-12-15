# 051 — 디자인 기반: 런처 기준 토큰 통일과 VR UI 기준

상태: 완료
담당: Claude
검토: 생략

## 목표
학생 런처(`3D_Paninting/Launcher` `LibraryTheme`)의 디자인을 PaintWorld 전체의 기준으로 삼는다. 이 지시서에서는 화면을 다시 그리지 않는다. 뒤의 콘텐츠 작업(052~054)과 디자인 마무리(055)가 같이 쓸 **규칙과 토큰만** 정한다.
- 색 토큰을 하나로 합친다.
- 글꼴 기준을 정한다.
- VR 월드 판의 스타일 방향을 정한다.
- VR UI 기준 문서를 만든다.

작업 순서: **051 디자인 기반** → 052 레이스 → 053 아레나 → 054 미로 → 055 디자인 마무리.

## 현황 (2026-12-15 조사)
| 화면 | 기술 | 색 | 글꼴 |
|---|---|---|---|
| 학생 런처·설치·관리자 창 (3D_Paninting/Launcher) | WinForms | `LibraryTheme` (`#111b2b` 바탕, `#1b2b41` 면, `#70ccff` 파랑, `#79e5a5` 초록, `#ffcf82` 노랑) | 맑은 고딕, 로고는 Segoe UI |
| 서버 관제 창 (050) | UI Toolkit | `Tokens.uss` `--console-*` = 런처 색과 같음 | Pretendard |
| 관전 화면 (018) | UI Toolkit | `Tokens.uss` `--color-*` (강조 `#5ec8ff`, 런처와 다른 묶음) | Pretendard |
| 데스크톱 메뉴 (022·036) | UI Toolkit | `DesktopMenu.uss` | Pretendard |
| VR 월드 판: 타이틀, 설정 창, 캐릭터 패널, 로비 색·무기 판, HUD, 점수판, 이름표, 레이스 기록, 공지, 디버그 판 등 | uGUI (스크립트 약 26개, 대부분 `WorldBuilder`·`TitleSceneBuilder`가 코드로 생성) | 코드에 직접 쓴 색. `Scripts`·`Editor`에 `new Color(...)` 148곳 (UI가 아닌 색 포함) | 판마다 다름 |
| OnGUI (데스크톱 HUD·디버그 등) | IMGUI | 코드 | 기본 |
| 웹: `/download`, `/launcher/manage`, `/scan` (3D_Paninting/Server/static) | HTML/CSS | 런처 색 값 없음 | Malgun·Pretendard 섞임 |

## 범위
- 수정할 파일:
  - `Assets/_Project/UI/Theme/Tokens.uss`: 색 묶음 하나로 합치기
  - `Assets/_Project/UI/Resources/Spectator/Spectator.uss`, `ServerConsole/*.uss`, `Desktop/DesktopMenu.uss`: 바뀐 토큰 이름만 따라가기
- 새로 만들 파일:
  - `docs/design/ui-guide.md`: PaintWorld UI 기준. 토큰 표, 글꼴, 화면 종류별 규칙, VR 판 규칙, 결정 기록
  - `Assets/_Project/Scripts/UI/UiPalette.cs` (이름은 구현 때 정함): uGUI·OnGUI가 쓸 C# 색 상수. `Tokens.uss`와 같은 값을 쓰고, 같은 값임을 확인하는 EditMode 테스트를 둔다
  - 개인 스킬 `~/.agents/skills/game-ui/references/vr.md`: VR UI 기준. 저장소 밖이며, 전역 지침의 "개인 스킬 경로"를 따른다
- 건드리면 안 되는 것:
  - 런처 코드: 기준이므로 바꾸지 않는다. 글꼴 통일이 결정되면 055에서 한다.
  - VR 판의 실제 모양: 055에서 바꾼다.
  - 씬·프리팹, 공유 패키지

## 재사용할 기존 코드
- `3D_Paninting/Launcher/LibraryForm.cs` — `LibraryTheme`: 기준 색·글자 크기
- `Assets/_Project/UI/Theme/Tokens.uss` — `--console-*`: 이미 런처 색이다. 합칠 때 이 묶음을 기준으로 남긴다
- 스킬 `game-ui` SKILL.md의 "최소 토큰 세트"와 깊이 층(`surface`/`well`/`raised`/`border-*`)

## 설계
1. **토큰 합치기**
   - 의미 이름 하나로 맞춘다: `bg`, `surface`, `well`, `raised`, `border-subtle`, `border-strong`, `text`, `text-muted`, `accent`, `positive`, `warning`, `danger`, `disabled`, `live`.
   - 값은 런처 색에서 가져온다. 관전 화면 `#5ec8ff`를 `#70ccff`로 바꿀지는 프로젝터에서 대비를 보고 정하고, 결과를 ui-guide에 남긴다.
   - 글자 크기는 화면 종류별로 묶는다. 관제(가까운 모니터), 관전(멀리 있는 프로젝터), 데스크톱 메뉴, VR 판(거리 기준, 아래 3).
2. **글꼴**: Unity 쪽은 Pretendard로 정해져 있다. 런처·웹을 Pretendard로 맞출지 사용자에게 묻는다. 런처는 WinForms라 글꼴을 같이 넣어야 하고 학교 PC 배율도 다시 확인해야 한다.
3. **VR UI 기준 (`vr.md`)**
   - Meta 공식 가이드(Meta Horizon OS / Quest 디자인 가이드라인 등)에서 **출처가 있는 값만** 넣는다. 출처 URL을 같이 적고, 출처를 못 찾은 값은 `[경험칙]`으로 표시한다.
   - 항목: 판까지의 거리, 거리에 따른 최소 글자 크기(각도 기준), 시야 안 배치 범위(앉은 자세·회전 의자), 머리에 붙는 UI를 피하는 원칙, 레이 대상 최소 크기, 누름 피드백(소리·진동·눌림), 판 뒤쪽 배경 대비, Quest 성능(uGUI 캔버스 수, 반투명 겹침).
   - 이 프로젝트 사례도 확인해 넣는다: 설정 창 0.7 m, HUD는 총을 들지 않은 손 위, 공지 1.2 m.
4. **VR 판 스타일 방향**: 사용자에게 묻는다. 세 안을 같은 판(예: 설정 창) 한 장 목업으로 비교해 보여 준다.
   - 런처 스타일 그대로: 어두운 남색 패널
   - 월드 스타일: 나무 판·양피지 같은 판타지 마을 재질 + 런처 색의 의미 체계
   - 혼합: 위치에 따라 다르게. 예: 손 위 HUD는 런처 스타일, 월드에 서 있는 판은 월드 스타일
5. **현황표 확정**: 위 현황표의 VR 판을 하나씩 열어 화면 목록(이름·파일·만드는 빌더 메서드·보이는 상황·정보 층)을 `ui-guide.md`에 적는다. 055가 이 목록으로 작업한다.

## 완료 조건
- [x] `Tokens.uss` 색 묶음이 하나이고, 관제·관전·데스크톱 메뉴가 그 토큰으로 정상 표시됨 (캡처로 전후 비교)
- [x] `UiPalette` 값과 `Tokens.uss` 값이 같음 (EditMode 테스트 통과)
- [x] `vr.md`의 수치마다 출처 또는 `[경험칙]` 표시가 있음
- [x] 글꼴과 VR 판 스타일에 대한 사용자 결정이 `ui-guide.md`에 기록됨
- [x] 컴파일·콘솔 오류 없음

## 확인 절차
- 관제 창과 관전 화면: 에디터 "게임 서버로 Play"에서 Tab 전환 캡처를 바꾸기 전후로 비교한다.
- 관전 화면은 1920×1080 캡처를 흑백으로도 확인한다. 색만으로 뜻이 전달되면 안 된다.
- 쓸 스킬: `game-ui` (VR은 이번에 만드는 `vr.md`), `unity-mcp-skill`

## 진행 기록
- 2026-12-15 Claude: 사용자 결정 — VR 판 스타일 = C 혼합([목업](https://claude.ai/artifact/KSfYecTfkyPS7Q76tzGK5R)), 글꼴 = 웹만 Pretendard(055). `Tokens.uss` 색 묶음 하나로 합침, USS 3종 이름 따라가기, `Scripts/UI/UiPalette.cs`·`Assets/Editor/Tests/UiPaletteTests.cs`, `docs/design/ui-guide.md`, 개인 스킬 `game-ui/references/vr.md`(+ SKILL.md 연결) 작성. 남음: Unity 컴파일·EditMode 테스트·관제/관전/데스크톱 메뉴 전후 캡처(이 PC Claude에 Unity MCP 미등록).
- 2026-12-15 Claude: Unity 확인 완료. 컴파일 오류 0, EditMode `UiPaletteTests` 2/2 통과. 바꾸기 전 USS(HEAD)와 바꾼 뒤 USS로 각각 Play해 1920×1080 캡처 비교(`Library/Captures051/compare_*.png`, git 무시): 관제 창(Server) = 차이 없음(원래 런처 색), 관전 화면(Server, Tab, 0명이라 카드·점수를 예시 값으로 채움) = 배치 같고 판 바탕이 남색 계열, 데스크톱 Esc 메뉴(Host) = "광장으로 돌아가기" 버튼이 회색 → `raised` 남색. 관전 흑백 캡처: 색 이름·HP 글자·%·순위가 글자로 있어 색 없이도 뜻이 전해짐(HP 막대 채움과 바탕은 흑백에서 대비가 약함 → 055 참고). Play 경고는 캐릭터 서버 꺼짐(8081) 2건뿐. Play 중 바뀐 `Title_Fade.mat`(큐 3000)·`Pretendard-*-SDF.asset`은 되돌림.
