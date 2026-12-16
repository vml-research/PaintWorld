# 058 — 관제 앱 업데이트 버튼 (개발 PC → A PC)

상태: 완료
담당: Claude
검토: 생략

## 목표
2026-12-16 사용자 결정 "버튼으로 적용". 개발 PC에서 스크립트 하나로 서버 업데이트 zip을 만들어 Taildrop으로 A PC에 보내면, A PC 관제 앱 [서버 관리]에 "새 업데이트"가 뜨고 운영자가 [업데이트 적용]을 누를 때만 적용한다. 적용하는 동안 서버가 재시작되므로 자동 적용은 하지 않는다.

## 설계
- 개발 PC `tools/push_server_update.ps1`: `docs/release.md` 2단계와 같은 구성(게임 서버·Windows 클라이언트·서버 코드·Contract·색칠 앱·런처, `data/`·`.venv`·로그·키 제외)에 `PaintWorldServer/update-info.json`(만든 시각·두 저장소 커밋)을 넣어 `Builds/Dist/PaintWorldServer_update_{yyyyMMdd-HHmm}.zip`을 만들고 `tailscale file cp`.
- A PC 관제 앱 `ServerConsoleUpdate.cs`: 30초마다 `tailscale file get`으로 받은 파일을 내려받기 폴더로 꺼내고, `PaintWorldServer_update_*.zip` 중 `update-info.json`의 `createdAt`이 설치본(`PaintWorldServer/update-info.json`)보다 새로운 가장 최신 것을 보인다. [업데이트 적용] → 확인 창 → `GameServer/server_update.ps1`을 임시 폴더로 복사해 실행 → 관제 앱 종료.
- `server_update.ps1`(빌드 때 `Builds/Server`에 복사): 관제 앱 종료 대기 → 임시 폴더에 풀기·검사(맨 위 `PaintWorldServer/`, `data/` 없음) → 바뀌는 폴더 백업(`PaintWorldServer/Updates/backup-*`, 최근 2개) → robocopy로 덮어쓰기(`data/`·`.venv`·`Logs`는 그대로) → 실패하면 백업으로 되돌림 → `uv sync` → `서버_관제.bat` 다시 실행 → zip은 `Updates/applied/`로. 기록 `Updates/update-*.log`.
- 에디터 Play에서는 버튼을 숨긴다.

## 범위
`tools/push_server_update.ps1`, `tools/server_update.ps1`, `Assets/Editor/BuildScript.cs`, `Assets/_Project/Scripts/Server/ServerConsole.cs`·`ServerConsoleUpdate.cs`(새), `Assets/_Project/UI/Resources/ServerConsole/ServerConsole.uxml`, 문서 `docs/release.md`·`docs/server-pc-setup.md`·`AGENTS.md`.

## 완료 조건
- [x] Unity 컴파일 오류 없음.
- [x] A PC와 같은 폴더 구조의 임시 폴더에서 `server_update.ps1` 적용·되돌리기 확인 (`data/`·`.venv`·`Logs` 보존, 잠긴 파일로 중간 실패 → 먼저 덮어쓴 폴더 복원). 260자 경로 문제로 풀기 위치를 TEMP로 바꿈.
- [x] `push_server_update.ps1 -NoSend`로 zip 생성·검사 (785개 파일).
- [ ] 관제 앱 화면의 업데이트 칸·버튼은 실제 빌드에서 아직 못 봄 (에디터에서는 숨김).
- 처음 한 번은 이 기능이 든 게임 서버를 손으로 덮어써야 한다.
