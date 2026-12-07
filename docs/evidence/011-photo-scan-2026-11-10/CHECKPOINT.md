# 011 실기기 검증 중간 저장

2026-11-10 사용자 요청으로 여기서 중단했다. 구현 추가·커밋·푸시는 하지 않았다.

이후 재개해 표시 문제와 색칠 앱 목록을 확인했다. 최종 결과는 `RESUMED.md`·`verification.json`을 따른다. 아래는 중단 당시 기록이다.

## 확인한 것

- WSL `Ubuntu-24.04`, Python 3.12.3, torch 2.6.0+cu124, CUDA 12.4, RTX 4070 Ti SUPER와 기존 모델 캐시로 실제 작업기를 실행했다. Windows localhost:8090 인증 health에서 loaded=true 확인. 인증 없는 요청·잘못된 토큰은 401.
- `D:/ScanLab/in/test_5_A.jpg` → 시드 3개 → 실제 Blender 변환 → 후보 3개 통과, 선택 대기까지 410.26초. 다른 Unity 작업이 함께 실행되던 환경의 측정치다.
- 후보 1을 선택해 `실물 토끼` (`scan_d938e53c`) 등록: 1,410삼각형, 512², 60,456B. 중복 선택 409·작업 폴더 제거 확인. `result.json`, `selected.glb`, `candidate-1~3.png` 보존.
- 사용자 폰에서 `http://192.168.0.19:8081/scan` 접속·사진 전송 확인. `테스트` (`scan_06254173`, 1,450삼각형)도 실제 등록되어 체크포인트에 저장됐다.
- `Tools/Build/Build Quest` 성공: 9분 4초, Unity 콘솔 Error 0. `Builds/Quest/app.apk`를 Quest 3에 `adb install -r`로 설치 성공. 기존 APK는 `Builds/Quest/app-before-011-20261110.apk`에 백업했다.
- 최신 APK SHA256: `4D550F53F6D82DD220414AB0EDD12CE330D1FEA00F369149A1011B3AB49ADC19`.
- Quest에서 `192.168.0.19:7777` 서버 접속, 캐릭터 7 선택 전달, 거울 이름 `7.토끼검증`, `scan_d938e53c` 다운로드 완료 로그 확인.
- 색칠 앱은 기존 `PaintAppBuilder.Build`로 다시 빌드했고 로그의 `Build Finished, Result: Success.` 확인. 테스트 서버 실행 인수로 실행했다. `ProjectSettings.asset`은 빌드 전후 SHA256 동일했다. 실제 스캔 탭 화면은 확인하지 못했다.

## 미해결·재개 지점

- 사용자가 Quest 거울에서 토끼 장식이 보이지 않는다고 두 번 확인했다. 캐릭터 다운로드·이름·GLB 완료 로그는 정상이다. **표시 문제는 미해결**이다.
- 검증 데이터의 Head 오프셋 y=0.15는 머리와 겹칠 가능성이 있다. 거울 모델의 Head 높이 약 1.121m, 몸 렌더러 상단 약 1.572m를 측정했다. y=0.45로 올려 캐릭터 7의 v2를 보낸 직후 중단 요청이 왔다. 새 위치에서 보이는지 아직 확인하지 않았다. 위치가 원인이라고 확정하지 말 것.
- Editor에서 수동 거울 재현을 시도한 요청은 `192.168.0.10`으로 가서 실패했다. 이것은 Quest 요청 주소(`192.168.0.19`)와 다르므로 Quest 원인 증거로 사용하지 말 것. 다음 로컬 재현 시 설정을 먼저 확인해야 한다.
- Quest를 벗은 동안 NGO 타임아웃·재접속 로그가 있었고 다시 접속한 플레이어는 선택 ID가 초기화될 수 있다. 재개 시 연결·선택을 확인한다. 테스트 중 서버에서 7번을 한 번 다시 적용했으며 소스 코드를 바꾼 것은 아니다.
- Tailscale 경유, Quest 색·방향·성능, 폰 화면 레이아웃 및 색칠 앱 스캔 탭 시각 확인은 남아 있다.
- 기본 Android screencap은 빈 파일을 반환해 Quest 화면 캡처 증거로 사용하지 않았다.

## 저장 내용과 재개 시 주의

- `checkpoint/server-data/`: 별도 검증 서버의 등록 스캔 2개·썸네일·색인·캐릭터 7 v2·기기 로그. 운영 데이터에 덮어쓰지 않는다.
- `checkpoint/state.json`: 저장 시각·미선택 작업 상태(0개). 폰 작업은 이미 선택·등록된 상태였다.
- `checkpoint/quest-filtered.log`: 앱 네트워크·캐릭터·GLB 관련 필터 로그.
- `character-7.json`: 마지막으로 보낸 검증 JSON (Head y=0.45, scale=0.35).
- 작업기 공유 토큰은 저장소·체크포인트에 넣지 않았다. 임시 실행 자료는 `C:/Users/user/AppData/Local/Temp/codex-scan-011-live/`에 남아 있다.
- 중단 시 WSL 작업기·HTTP 검증 서버·색칠 앱·Quest 앱과 Unity Play를 종료했다. Unity 에디터 자체는 열어 두었다.
- `docs/specs/011-photo-to-3d-scan.md`와 `docs/BOARD.md`는 재개용 `대기`로 기록했다.
