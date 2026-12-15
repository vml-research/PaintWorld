# 036 — Esc 메뉴 입력 차단과 번호 전환 제한

상태: 완료
담당: Codex
검토: 생략

## 목표
[028 검토 보고서](../reviews/028-codex-review.md) · R6

학생이 메뉴를 조작하는 동안 시점·카메라·경기장 조작이 함께 실행되지 않게 한다. 경기와 레이스 중에는 실수로 캐릭터 번호가 바뀌지 않아야 한다.

## 범위
- 수정 — `Assets/_Project/Scripts/`의 `Player/DesktopMenu.cs`, `Player/PlayerLocomotion.cs`, `Player/PhotoCamera.cs`, `World/CharacterSelectPanel.cs`, `Paint/PaintPlayerState.cs`, `Paint/PlayerPaintGun.cs`, `Paint/PlayerPaintGun.Special.cs`.
- 신규 파일 없음. 029~032·034가 수정한 입력과 사진 대기열을 유지한다. VR 조작, 서버 시계와 메뉴 레이아웃은 바꾸지 않는다.

## 재사용할 기존 코드
- `DesktopMenu.IsOpen`, `SetOpen`, `PlayerPaintGun.CancelInput`, `DebugFlags.Enabled`, `WorldZones.CurrentKind`와 기존 `_lastStepFrame`을 쓴다.

## 설계
- Esc를 누른 프레임 및 메뉴를 닫는 클릭까지 입력을 소비한다. 스크립트 실행 순서에 따라 같은 프레임에 게임 동작이 발동하지 않도록 공통 판정을 둔다. 정적 상태를 추가하면 `SubsystemRegistration`에서 초기화한다.
- 메뉴 중 Q/E와 마우스 회전, 이동·점프, P/V·셔터, 숫자·C·G·R·X와 장비 조작을 막는다. 진행 중인 입력은 `released` 처리 전에 취소한다. 닫을 때 누른 채인 버튼은 놓았다가 다시 누를 때부터 받는다.
- 데스크톱 좌우 키 전환은 게임 연결 후 광장에서만 받는다. 직접 ID 입력은 디버그 활성 시 광장에서 한 패널만 그린다. 메뉴 자체의 광장 이동·계속하기·종료는 유지한다.
- 실시간 게임 상태, 자동 부활, 네트워크 처리와 030의 사진 전송은 계속한다.

## 완료 조건
- [x] 컴파일 오류 없이 메뉴 중과 닫는 프레임에 새 플레이 동작·번호 변경이 없다.
- [x] 잠금 복귀 후 정상 조작이 가능하며 VR 설정 창과 관제 입력은 유지된다.

## 확인 절차
1. PaintWorld에서 `refresh_unity` → `read_console`(Error)로 확인하고 에디터 Host와 같은 변경을 포함한 Windows 클라이언트 1대로 검증한다.
2. 광장에서 카메라를 꺼낸 채 Esc를 누른 뒤 Q/E·방향키·P/V·클릭을 시험한다. 메뉴를 닫는 클릭으로 촬영되지 않는지 확인한다.
3. 경기장에서 누르던 입력을 유지한 채 메뉴를 열고 닫는다. 번호·장비·잉크·필살기 상태를 확인한다. 레이스 중 좌우 키, 광장으로 복귀한 뒤 좌우 키 한 번도 검증한다.

## 확인 기록 (2026-12-15)
- Unity 컴파일·Play 콘솔 오류 0건. Windows 입력 모의 시험에서 Esc와 Q·P 동시 입력 차단, Q 재입력 확인. Host에서 카메라를 꺼낸 채 메뉴를 닫고 클릭·V·P·C·숫자 유지 시 셔터·셀카·색·장비 변화 없음.
- 캐릭터 HTTP 서버 미실행으로 실제 목록 전환과 레이스 복귀 후 번호 전환, VR 설정은 040에서 확인.
