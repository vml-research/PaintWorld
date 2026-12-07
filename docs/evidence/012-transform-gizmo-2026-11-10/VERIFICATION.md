# 012 장식 트랜스폼 기즈모 검증

최종 상태: **완료 (2026-11-11)**. 사용자 확인: **토끼가 보이고 머리를 따라감**.

## 구현
- 색칠 앱: 캐릭터 기준 X/Y/Z 이동, 축 회전 고리, 균일 크기 핸들. W/E/R과 모드 버튼, 선택/호버 강조.
- 본 유지·로컬 pos/rot/scale 저장은 `AccessoryRig.TrySetTransform` → 기존 `CharacterContract.Capture`를 사용.
- 정상 드래그당 Undo 1회. 변경 없는 클릭은 기록하지 않음. Esc/입력 차단 취소는 선택 장식의 원래 로컬 자세를 직접 복원해 선택과 인스턴스를 보존.
- 카메라 입력/보간은 기즈모 드래그 동안 차단. 런타임 머티리얼은 소유 컴포넌트가 Destroy.
- VR/서버/공유 규약 변경 없음. 자체 코드 점검으로 본·좌표·자원 수명·입력 우선순위를 확인. 사용자 저장소 규칙에 따라 별도 에이전트 호출·커밋 없음.

## 자동 검증
- 기존 기준선: EditMode 18/18 통과.
- 신규 테스트 먼저 실행: 12개가 미구현 API 때문에 실패하는 것을 확인한 뒤 구현.
- 최종 통합 후 EditMode **30/30 통과** (기존 18 + 신규 12, 실패/건너뜀 0).
  - job: `295cfd9df16f4af788bcb71de23b0d42`, 1.19초.
  - 평행 광선/중심 클릭/NaN/Infinity 거부, 축 매개변수, ±90도 회전, 스케일 경계, 실제 Rig 적용 및 공유 규약 왕복.
- `refresh_unity` 후 색칠 프로젝트 Error 콘솔 0개.
- Windows 검증 빌드: `Builds/PaintApp_TransformTest/PaintApp.exe`, job `build-cc3793d0a1`, 9.11초, 112.96MB, 오류/경고 0.

## 런타임 검증
- PaintApp 씬 Play에서 서버의 실제 `scan_d938e53c`(실물 토끼) 로드, 리소스 셰이더 지원 확인.
- 실제 기즈모의 화면 좌표 선택/Drag API로 X/Y/Z 각각 0.16m 이동. 다른 축 변화 없음, 부모 본 유지.
- 회전/스케일 변화 및 중심 유지, 컨트롤러 Continue/Release를 통한 Undo 한 단계와 Undo/Redo 복원 확인.
- 취소 후 자세·선택·기록 유지와 카메라 해제 확인. 변경 없는 클릭은 Undo 추가 없음. InputEnabled=false면 드래그 취소·기즈모 숨김·카메라 해제.
- 초기 이동 검사의 ‘본 로컬 Y가 증가해야 함’ 조건은 손 본 회전 때문에 부정확했다. 모델 축의 월드 이동으로 다시 측정해 세 축 모두 통과. 구현 수정은 필요 없었음.
- 기본 모자 선택·선 표시·하단 모드 버튼과 실제 Windows 창 실행 확인.
- 사용자 확인: **세 조작·취소·되돌리기 정상** (새 Windows 앱에서 W/E/R·드래그·Esc·Ctrl+Z).
- 사용자 기존 작업은 저장 완료 답변을 받은 뒤 교체 실행. 기존 배포 폴더와 분리한 빌드를 먼저 사용.

## 남은 확인
- 012 범위 내 남은 확인 없음. 아래 본 선택 보완 및 Quest 구버전 APK 교체 후 최종 표시·머리 추종까지 사용자 확인 완료.

## 2026-11-11 재개 확인
- 마지막 빌드 리포트 재확인: `Builds/PaintApp_TransformTest/PaintApp.exe`, 112.96MB, 2.97초, **오류 0·경고 0**. 이전 미컴파일 변경 경고는 안정화 후 재빌드에서 재현되지 않음.
- 배포본과 검증본의 `PaintApp_Data/Managed/Wonju.PaintApp.dll` SHA256 일치: `B90F2948EC6A00123B3691A852C230C311607AF07D10ECD192A04DCCF6ADC12E`.
- 로컬 검증 서버의 최종 업로드 v4(2026-11-10T08:41:18Z)는 토끼 `bone: Head`, pos `[0.1835, 0.2654, -0.0057]`, scale `0.3`. `character-7-head-v4.json` 보존. 부위 버튼을 통한 내보내기까지 실제 앱에서 완료됨.
- 중단됐던 HTTP 서버(기존 임시 데이터)·최신 색칠 앱·게임 서버 Play 재개. 생성 작업기는 재시작하지 않음.
- Claude의 2026-11-11 월드/멀미 개선 변경은 보존. 기존 Quest APK를 덮어쓰거나 월드를 재생성하지 않음.
- USB 디바이스 미검출로 Quest 재연결 안내. 머리 본 보완 뒤 실제 Quest에서 팔 움직임과 독립되는 최종 확인은 아직 대기.

## 2026-11-11 Quest 재연결 진단
- Quest 재연결 및 앱 실행 후 7번 선택이 서버에 전달되는 것을 확인했으나 사용자는 토끼 미표시를 보고.
- 설치된 APK를 읽어 비교: SHA256 `7A9D8AE15940E1A20C426C389D4F3903BD13AFFF00F3778E3F9363DA06DB3A10`, 76,142,602B. IL2CPP 메타데이터에 `AcquireScan`/`ReleaseScan` 메서드가 없음.
- 저장소의 기존 011 APK(`Builds/Quest/app.apk`)는 SHA256 `4D550F53F6D82DD220414AB0EDD12CE330D1FEA00F369149A1011B3AB49ADC19`, 105,272,990B이며 같은 메서드가 모두 포함됨. 현재 연결 Quest가 스캔 다운로드 API가 없는 구버전 APK를 실행 중인 것을 확인.
- Quest에 기존 persistent config가 없어 현재 LAN 서버 주소를 설정 파일로 복원. 소스 IP 하드코딩 없음.
- 현재 월드·멀미 개선을 보존하기 위해 예전 APK를 설치하는 대신, 현재 `World.unity`로 `Builds/Quest/app-transform-012-20261111.apk` 새 빌드 시작(job `build-3dac850d43`). VR 소스·씬을 추가 수정하지 않음. 빌드 동안 게임 서버 Play는 중지, HTTP 검증 서버는 유지.
- Android 빌드 완료: **256.25초, 오류 0, 경고 19**. 실제 APK 103,110,314B(빌드 리포트에는 1534.7MB로 표시되므로 실제 설치 파일 크기와 구분). 새 APK 메타데이터에 `AcquireScan`·`ReleaseScan`·`GlbLoader` 모두 포함. SHA256 `31B56F4E41381CEE8FB241F011A38E18170BE4F2C8BD6ED2B7723410AC56286E`.
- 경고는 미사용 에디터/디버그 필드 5개, Polytope 셰이더 deprecated 키워드/헤더, WorldGround 셰이더 SampleNoTile 경고, Meta 성능/진단 설정 권고. 이번 기능의 컴파일 오류는 없음. 장치 성능·셰이더 경고 정리는 이 작업에서 변경하지 않음.
- 기존 `app.apk`를 `app-before-012-20261111.apk`로 보존하고 표준 `app.apk`도 최신 산출물로 갱신. Quest `adb install -r` **Success**, 앱 데이터 유지.
- 빌드 전후 `World.unity`, `WorldBuilder.cs`, `PlayerLocomotion.cs` SHA256 동일. `StreamingAssets/config.json`도 빌드 후 원래 설정으로 복원 확인. 씬 재생성·VR 소스 추가 수정 없음.
- 새 앱 실제 기기 로그: `역할 Client, 품질 Mobile` → `192.168.0.19:7777 접속` → `서버 접속 완료 (clientId 1)` → `스캔 'scan_d938e53c' 다운로드 완료`. 서버에도 캐릭터 7 선택 확인. 사용자에게서 **‘토끼가 보이고 머리를 따라감’** 최종 응답을 받음.
- 사용자의 별도 질문: 머리를 좌우로 기울이는 roll은 현재 `AvatarAnimator.PoseHead`(199~214행)가 forward의 y로 계산한 pitch만 반영해 미지원. `AvatarBody`는 yaw만 적용하고 `AvatarPoseCopy`는 원본 본 회전을 복사하므로 거울도 동일. 012에서 변경하지 않았으며 설명만 제공.

## 실기기 피드백에 따른 보완
- 업로드 JSON에서 `scan_d938e53c.bone = Right_Hand_Socket` 확인. 축 이동이 기존 본을 유지하므로 위치만 머리 위에 옮겨도 팔 추적이 남았다.
- `붙일 부위` 버튼(머리/몸통/허리/왼손/오른손), 현재 부위 강조, 허용하지 않는 부위 비활성화 추가.
- `TrySetBone`은 월드 위치·회전을 보존하며 본 변경, 균일 스케일 유지, 기존 Capture로 bone/로컬 좌표 동기화. 컨트롤러에서 Undo 한 단계.
- 회귀 테스트 먼저 확장해 미구현 API 실패 확인(job `9806bd9a96e54bb7af8babd419216754`). 이후 **30/30 통과**, job `cdadd4c4aad84c7da012d6d88e517f0c`, 1.19초. 머리 본 변경 전후 월드 자세·JSON 왕복·머리 이동 추종·팔 이동 독립·금지/없는 본 거부 검증.
- 표준 배포 경로 `Builds/PaintApp/PaintApp.exe` 재빌드 성공, job `build-8a39d8d6de`, 7.60초, 112.96MB, 오류 0·경고 1. 경고는 빌드 시 미컴파일 변경 알림(후처리/임포터 반영 관련). 런타임 코드·UI가 포함된 것은 최신 앱에서 실제 버튼 표시 및 머리 선택으로 확인했다. 후처리/임포터 소스는 변경하지 않았다.
- 새 Windows 앱에서 토끼 추가 → 머리 버튼 선택 시 오른손 강조가 머리로 바뀌고 월드 위치가 유지되는 것을 직접 확인.
- Play 컨트롤러 경유 추가 확인: 본 변경은 Undo 한 단계, Undo=오른손·Redo=머리, 중복 머리 선택은 기록 추가 없음, 내보낸 bone=Head 모두 통과. 최종 Play Error 콘솔 0개. `head-attachment.png` 저장.
- 기존 전송 결과 `character-7-before-bone-fix.json`·`character-7-saved.png` 보존. 구버전 프로세스 종료 뒤 표준 경로 최신 앱 실행.

## 참고
- 기존 구버전 앱의 기본 창 닫기는 키오스크 설정 때문에 즉시 종료되지 않아, 저장 확인 뒤 경로를 검증하고 프로세스를 종료했다. 현재는 표준 경로 최신 앱만 실행 중.
- 다른 프로젝트의 Unity Play가 실행 중이므로 도메인 리로드 뒤마다 색칠 인스턴스를 다시 지정. 한 번의 테스트 시작 요청은 다른 프로젝트의 Play 상태로 거절되어 실행되지 않았고, 색칠 프로젝트에서 다시 실행해 위 30/30 결과 확인.
- GPU 사진 생성 작업기는 이번 012에 필요 없어 재시작하지 않음. 기존 GLB 다운로드는 사용 가능.
- 전역 Unity 인스턴스 선택이 외부 호출로 바뀔 수 있는 것을 확인. 이후 모든 Unity 호출에 `unity_instance`를 직접 전달했다. 이름으로 필터한 테스트 요청 1회가 다른 프로젝트에서 0개 실행된 것은 검증 결과로 취급하지 않았고, 정확한 인스턴스에서 위 실패/통과를 다시 확인했다.

## 변경 파일
아래 런타임/테스트/README 경로는 `D:/Unity/3D_Paninting` 기준이며 신규 파일의 `.meta`도 Unity가 생성했다.

| 파일 | 변경 |
|---|---|
| `Assets/_Project/Scripts/Decorate/AccessoryTransformGizmo.cs` | 축/고리/크기 핸들 표시·선택·드래그·취소·리소스 해제 |
| `Assets/_Project/Scripts/Decorate/TransformGizmoMath.cs` | 축·평면 교차, 부호 회전, 균일 크기·유한 값 계산 |
| `Assets/_Project/Scripts/Decorate/AccessoryRig.cs` | 유효한 로컬 변환 적용, 허용 본 변경과 자세 보존 |
| `Assets/_Project/Scripts/Decorate/DecorateController.cs` | 입력 우선순위·W/E/R·Esc·Undo·본 선택 연결 |
| `Assets/_Project/Scripts/Camera/OrbitCamera.cs` | 기즈모 드래그 동안 카메라 입력·보간 정지 |
| `Assets/_Project/Scripts/UI/PaintUI.cs` | 모드·붙일 부위 버튼과 현재 선택 강조 |
| `Assets/_Project/Resources/TransformGizmo.shader` | 캐릭터에 가려지지 않는 URP 핸들 표시 |
| `Assets/_Project/Tests/Editor/TransformGizmoTests.cs` | 계산·규약 왕복·본 추종/부위 제한 회귀 테스트 |
| `README.md` | 장식 조작·본 선택 사용법 |
| `JobExperienceWorld/docs/specs/012-accessory-transform-gizmo.md` | 승인 범위·피드백 보완·검증 상태 |
| `JobExperienceWorld/docs/BOARD.md` | 진행 상태·인계 |
| `JobExperienceWorld/docs/evidence/012-transform-gizmo-2026-11-10/` | 결과·전송 JSON·보존 PNG·스크린샷 |
