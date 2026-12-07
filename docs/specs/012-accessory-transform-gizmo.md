# 012 — 색칠 앱 장식 트랜스폼 기즈모

상태: 완료
담당: Codex
검토: 생략

## 목표
색칠 앱 꾸미기에서 선택한 기본/스캔 장식을 Unity처럼 화면의 기즈모로 이동·회전·크기 조절한다. 손에 놓인 스캔을 머리 위로 올리는 등의 배치를 눈으로 보며 정확하게 할 수 있게 한다.
사용자가 이동 화살표·회전 고리·크기 기즈모 방식임을 확인했다. 아래 세부 범위를 검토한 뒤 구현한다.

## 접근 비교
- 기존 회전/크기 버튼을 세분화: 수정은 작지만 선택한 장식 위에서 직접 축을 끌 수 없다.
- 선택 장식에 축 기즈모 추가: 화면에서 이동·회전·크기를 직접 조절할 수 있다. 사용자가 확인한 방향이며 이 방식으로 설계했다.

## 범위
이 지시서는 `D:/Unity/3D_Paninting`의 색칠 앱을 수정한다. 경로는 해당 저장소 기준이다.
- 수정: `Assets/_Project/Scripts/Decorate/DecorateController.cs` — 기즈모 입력 우선순위·모드·취소·되돌리기.
- 수정: `Assets/_Project/Scripts/Decorate/AccessoryRig.cs` — 변환 적용·규약 값 동기화·기존 크기 제한 재사용.
- 수정: `Assets/_Project/Scripts/UI/PaintUI.cs` — 선택 장식의 이동/회전/크기 모드 버튼과 안내.
- 수정: `Assets/_Project/Scripts/Camera/OrbitCamera.cs` — 기즈모 드래그 중 카메라 입력/보간 정지.
- 추가: `Assets/_Project/Scripts/Decorate/AccessoryTransformGizmo.cs` — 런타임 핸들 표시·선택·드래그.
- 추가: `Assets/_Project/Scripts/Decorate/TransformGizmoMath.cs` — 축/평면/회전 계산.
- 추가: 필요 시 `Assets/_Project/Resources/TransformGizmo.shader` — URP에서 가려지지 않는 핸들 표시 (Resources 참조로 빌드 포함).
- 추가: `Assets/_Project/Tests/Editor/TransformGizmoTests.cs` — 변환·안정성·내보내기·되돌리기 핵심 검증.
- 수정: 운영 문서·이 지시서·`docs/BOARD.md`, 필요 시 구조 요약 `AGENTS.md`.
- 건드리지 않음: VR 구현, 서버, 공유 패키지·캐릭터 JSON 규약, 씬/프리팹의 대규모 재생성.

## 사용자 동작
- 꾸미기에서 장식을 선택하면 장식 중심에 기즈모가 보인다. 미선택·색칠·완료 창에서는 숨기고 입력도 받지 않는다.
- 하단 선택 도구에 `이동 (W)`·`회전 (E)`·`크기 (R)` 버튼, 현재 모드 강조. 처음에는 이동.
- 이동: 빨강 X·초록 Y·파랑 Z 화살표를 끌어 해당 축으로 이동한다. 본은 유지하고 본 기준 pos로 저장한다. 기존 표면 드래그는 다른 부위/본으로 옮길 때 계속 사용한다.
- 회전: 세 축 고리를 끌어 회전한다. 장식 중심을 기준으로 돌고 본 기준 rot로 저장한다.
- 크기: 중심 핸들을 끌어 균일하게 크기를 조절한다. 현재 규약 `scale: float`와 기존 크기 범위(처음 크기의 0.5~2배)를 유지한다.
- 기즈모 크기는 줌에 따라 지나치게 작아지지 않도록 화면 크기를 일정하게 유지한다. 마우스가 가리키는 축과 드래그 중인 축을 강조한다.
- 핸들을 끄는 동안 선택/캐릭터 표면 드래그/카메라 회전이 동시에 작동하지 않는다.
- Esc는 진행 중인 기즈모 드래그를 취소하고 끌기 전 상태로 돌린다. 정상 드래그 한 번은 Undo 한 단계이며 기존 Ctrl+Z/Y와 연결한다. 이동하지 않은 클릭은 기록하지 않는다.
- 기존 `처음 자리`·빼기·기본/스캔 장식 제한은 그대로 적용한다.
- 실기기 피드백 반영: 축으로 머리 위에 옮긴 스캔도 기존 손 본을 따라가는 혼동이 확인됐다. 선택 도구에 `붙일 부위`(머리/몸통/허리/왼손/오른손)와 현재 부위 강조를 추가한다. 허용된 본만 선택 가능하며 부위 변경은 보이는 월드 위치·회전을 유지하고 JSON bone/local pose를 함께 바꾼다. 이 변경도 Undo 한 단계다.

## 구현 결정
- 새 외부 플러그인 없이 Unity 런타임 렌더러와 Input System을 사용한다. 씬을 다시 만들지 않고 기존 컨트롤러에서 초기화한다.
- 축은 캐릭터 모델 공간의 X/Y/Z를 기준으로 표시해 카메라를 돌려도 축 의미가 일정하다. 장식을 회전해도 이동 축은 바뀌지 않는다.
- 시선과 축이 거의 평행한 경우 등 계산이 불안정하면 이동을 보류하고 NaN/Infinity가 상태에 들어가지 않게 한다.
- `CharacterContract.Capture`와 `AccessoryRig`의 Snapshot/Restore를 재사용한다. 내보내기 결과는 기존 pos/rot/scale 필드뿐이다.
- 런타임에 만든 메시·머티리얼은 소유 컴포넌트가 종료 시 해제한다. 새 정적 가변 상태를 만들지 않는다.

## 완료 조건
- [x] 색칠 앱 컴파일 오류 없음.
- [x] 축 이동·회전·균일 스케일 계산과 평행 시선·값 유효성 핵심 테스트 통과.
- [x] 세 모드 버튼·W/E/R·선택 강조·Esc 취소·Undo/Redo 확인.
- [x] 색칠·완료 창·미선택에서는 기즈모가 숨고 카메라/기존 드래그와 충돌하지 않음.
- [x] 기본 장식과 실제 스캔 모두 조작되고 저장한 pos/rot/scale을 다시 적용해 같은 배치 복원.
- [x] 최신 Windows 색칠 앱 빌드 및 실제 조작 확인.
- [x] 장식을 머리 위로 옮겨 보낸 뒤 Quest에서 같은 위치 확인.

## 확인 절차
1. 기존 Editor 테스트와 새 핵심 테스트를 실행한다.
2. 기본 장식·실제 스캔을 선택해 각 축 이동/회전·크기·취소·되돌리기·처음 자리를 확인한다.
3. 카메라 회전·줌·장식 재선택·완료 창을 확인한다.
4. JSON 변환 왕복을 확인하고, 색칠 앱에서 전송한 장식을 Quest 거울에서 확인한다.

## 설계 상태
사용자가 "이대로 구현"으로 범위를 승인했다. Codex가 직접 구현한다. 별도 에이전트 실행·커밋/푸시는 하지 않는다.

## 구현 계획

**Goal:** 선택 장식의 3종 기즈모와 기존 상태/규약/Undo를 통합한다.
**Architecture:** 순수 계산은 `TransformGizmoMath`, 화면 표시·드래그는 `AccessoryTransformGizmo`, 입력과 히스토리는 기존 `DecorateController`가 맡는다. `AccessoryRig`를 통해 변환을 동기화한다.
**Tech Stack:** Unity 6000.3.23f1, C#, URP, Input System, uGUI, NUnit Editor tests.
**Spec:** 이 지시서의 사용자 동작과 구현 결정.

### Task 1: 축·회전·크기 계산
- [x] `TransformGizmoTests`에 실제 계산을 호출하는 테스트를 먼저 추가하고 실패를 확인한다. 기존 테스트도 기준선 실행.
- [x] `TransformGizmoMath.TryAxisParameter(Ray, Vector3 origin, Vector3 axis, out float)` — 광선/축 최근접점. 평행 시 false.
- [x] `TryPlaneVector(Ray, Vector3 origin, Vector3 normal, out Vector3)` — 회전 평면 교점 방향. 평행/중심 클릭은 false.
- [x] `SignedAngle(Vector3 from, Vector3 to, Vector3 axis)` — 부호 있는 회전각, `TryUniformScale(float start, float origin, float pixels, out float)` — 기존 0.5~2배 제한.
- [x] 리터럴 기대값으로 축 이동, 평행 거부, 90도 회전 부호, 크기 경계·NaN 거부를 검증한다.

### Task 2: 기즈모와 변환 상태
- [x] `AccessoryRig.TrySetTransform(Placed, Vector3 localPosition, Quaternion localRotation, float scale, bool notify)`로 유한 값·균일 스케일을 검사하고 `Capture` 재사용.
- [x] `AccessoryTransformGizmo.Initialize(AccessoryRig, Camera)`, `TryBegin(Vector2)`, `Drag(Vector2)`, `End(bool cancel)`, `Mode`, `IsDragging` 구현.
- [x] 컨트롤러가 드래그 전 Snapshot, 정상 변경 시 Record 1번을 처리한다. 기즈모 취소는 원래 로컬 자세를 직접 적용해 선택과 인스턴스를 유지한다(동일한 복원 결과, 불필요한 재생성 방지).
- [x] `OrbitCamera.InputBlocked`로 드래그 동안 입력과 보간을 막는다.
- [x] 장식 축 이동의 본 유지·JSON 왕복을 기존 공유 규약과 함께 검증한다.

### Task 3: 표시와 입력 UI
- [x] 런타임 선·고리·핸들, 모델 축·화면 크기 유지·강조, 종료 시 자원 해제.
- [x] `PaintUI`에 3개 모드 버튼·현재 선택 강조·안내 추가, W/E/R 연결.
- [x] 미선택/색칠/완료 창 입력 차단·Esc 취소·카메라 충돌을 실제 앱에서 확인한다.

### Task 4: 전체 확인·배포
- [x] Unity Editor 테스트 전체 통과, refresh → Error 콘솔 확인.
- [x] 변경 diff를 별도 순서로 자체 확인한다. 기존 사용자 변경은 보존한다.
- [x] Windows 빌드 및 기본/실제 스캔 조작, Undo/Redo, 처음 자리, JSON 전송과 Quest 같은 배치 확인.
- [x] 기존 실행 앱의 미전송 작업을 닫거나 덮어쓰지 않는다. 검증용 새 빌드 경로를 사용한다.

### 작업 환경·검증 기록
- 두 저장소의 기존 작업 경로와 Unity 참조를 유지한다. 변경 파일은 임시 폴더에서 준비하고 원본 해시를 검사해 반영한다. 새 worktree/브랜치/커밋을 만들지 않는다.
- 테스트 실행: 이미 열려 있는 색칠 프로젝트 Unity의 MCP `run_tests`(EditMode) 사용. Windows 빌드는 기존 PlayerSettings·씬으로 검증용 별도 경로에 먼저 출력한 뒤 표준 배포 경로도 갱신했다.
- 중점 확인: 평행 시선, 카메라 줌, 드래그 중 Esc/모드 전환, 완료 창 입력, 스캔·기본 장식 공통 Undo 및 본 기준 값 보존.

## 현재 결과 (2026-11-11)
- 기즈모, 본 선택, Undo/Redo 구현 및 사용자 PC 조작 확인 완료. 테스트 30/30 통과, 최종 검증 빌드 오류·경고 0.
- 실제 색칠 앱의 마지막 전송(v4)에서 `scan_d938e53c.bone=Head` 확인. VR/서버/공유 규약 변경 없음.
- 표준 빌드 `D:/Unity/3D_Paninting/Builds/PaintApp/PaintApp.exe` 실행, HTTP·NGO 검증 서버 재개.
- Quest 재연결 후 현재 설치 APK가 스캔 다운로드 API 없는 구버전임을 확인했다. 현재 월드로 APK를 새로 빌드·설치했고, 사용자에게서 **토끼가 보이고 머리를 따라감** 최종 확인을 받았다. 012 완료.
- Android 빌드는 256.25초, 오류 0·경고 19(기존 미사용 필드·셰이더·Meta 설정 권고). 이전 APK를 보존했고, 표준 `Builds/Quest/app.apk`를 갱신했다. VR 소스·씬 추가 수정 없음.
- 상세 검증과 변경 파일은 `docs/evidence/012-transform-gizmo-2026-11-10/VERIFICATION.md` 참조. 커밋·푸시 없음.
