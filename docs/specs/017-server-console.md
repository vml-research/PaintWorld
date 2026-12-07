# 017 — 서버 관제 앱 (창 모드 게임 서버 + 운영 패널)

상태: 완료
<!-- 담당: Claude / Codex / 누구나. 검토: 필요 / 생략 (필요면 구현 완료 → 다른 에이전트가 검토 완료) -->
담당: Claude
검토: 필요 → 생략 (2026-11-20 사용자 결정으로 완료 처리, Codex 검토 기록 없음)

## 목표
서버 PC를 다른 컴퓨터로 옮기면 그 PC에는 Unity 에디터가 없다. 지금 서버를 켜고 끄고 지켜보는 기능은 에디터 창(`Tools/Server/Server Control`)에만 있어서, 빌드된 게임 서버 exe만으로도 운영할 수 있게 한다.
게임 서버 exe를 **창 모드**로 실행하면 월드를 관찰 카메라로 보여 주고, 그 위에 운영 패널(캐릭터 서버 켜기·끄기, 접속자, 경기장, 공지, 강제 퇴장, 로그)을 띄운다. 운영자는 **서버 PC 앞에서** 본다 (원격 접속·웹 관제 아님).

사용자 결정 (2026-11-18):
- 방식 A: 게임 서버 exe 자체를 관제 앱으로 (웹 관제 페이지·별도 관전 클라이언트는 하지 않음).
- 공지·강제 퇴장 포함 (Quest 앱도 어차피 다시 빌드·설치하므로).

## 범위
- 수정할 파일:
  - `Assets/_Project/Scripts/Network/NetworkBootstrap.cs` — 창 모드 Server면 관제 붙이기, `CreateObserverCamera` 대체, 클라이언트에 공지·퇴장 메시지 처리기 등록, 퇴장당하면 자동 재접속 안 함
  - `Assets/_Project/Scripts/Network/NetworkPlayer.cs` — 화면 있는 서버도 캐릭터를 받아 입힘, `MoveRigToSpawnPoint` internal로
  - `Assets/_Project/Scripts/World/WorldZones.cs` — 로컬 플레이어가 없으면 관찰 카메라 위치로 구역 판단
  - `Assets/_Project/Scripts/World/CharacterGallery.cs` — 화면 있는 서버에서는 관찰 카메라 거리로 켜기
  - `Assets/Editor/BuildScript.cs` — `BuildServer`가 관제용 bat도 만듦
  - `AGENTS.md` — 서버 PC 운영 절 갱신
- 새로 만들 파일 (`Assets/_Project/Scripts/Server/`, 네임스페이스 `JobExperienceWorld.Server`):
  - `ServerConsole.cs` — 운영 패널 (OnGUI)
  - `ServerObserverCamera.cs` — 자유 비행·따라가기·구역 바로가기 카메라
  - `CharacterServerProcess.cs` — 캐릭터 서버(Python) 프로세스 켜기·끄기·자동 재시작·상태 확인·로그 읽기
  - `ServerMessages.cs` — NGO named message 이름·보내기·받기 (공지, 광장으로 보내기) + 퇴장 사유 상수
  - `AnnouncementDisplay.cs` — 클라이언트 화면에 공지·퇴장 안내 표시 (VR 눈앞 판 / 데스크톱 OnGUI)
- 건드리면 안 되는 것: 씬·프리팹(이번 작업은 런타임 `AddComponent`로만 붙인다), 공유 패키지, `3D_Paninting/Server` 코드, 에디터 `ServerControlWindow`(그대로 둔다), 헤드리스 실행(`서버_실행.bat`, `-batchmode -nographics`) 동작.

## 재사용할 기존 코드
- `Assets/Editor/ServerControlWindow.cs` — `StartCharacterServer`(cmd로 venv python 실행 + 로그 리다이렉트), `StopCharacterServer`(`taskkill /T /F`), `RunSetup`(uv sync / venv+pip), `PollHttp`(`/api/health`), `RefreshLog`: 런타임용으로 옮겨 쓴다(복사 후 런타임 API로 바꿈. 에디터 창 리팩터는 하지 않는다).
- `NetworkBootstrap.IsServerLaunch()`, `RoleFromCommandLine()`, `CreateObserverCamera()`(대체 대상).
- `Debug/DebugTeleports.All` — 구역 바로가기 위치·방향 8곳을 카메라 프리셋으로 그대로 쓴다.
- `World/WorldZones.ZoneAt(Vector3)` — 접속자 구역 표시.
- `Network/NetworkPlayer` — `CharacterId`, `DisplayName`, `Feet`.
- `Paint/PaintPlayerState` — HP, 다운, 색, 다운시킨 수. `Paint/TurfManager` — 색별 칸 수, `ServerReset()`. `Paint/PaintPalette` — 색 이름·색.
- `UnityTransport.GetCurrentRtt(clientId)` — 핑.
- `Player/PlayerLocomotion.TeleportTo/SetRespawnPoint`, `World/SpawnPoints` — 광장으로 보내기.
- `Paint/PaintSpecialPrompt` — VR 눈앞 배너 + 데스크톱 OnGUI 공지 패턴(레거시 UI `Text` + OS 폰트로 한글 표시). `AnnouncementDisplay`는 이 방식을 따른다.
- `Config/AppConfigLoader` — `httpPort`.

## 설계

### 실행 방식
- `BuildScript.BuildServer`가 bat 두 개를 만든다:
  - `서버_실행.bat` (기존 그대로): `-batchmode -nographics -server -logFile server.log` — 관제 없음.
  - `서버_관제.bat` (새로 추가): `-server -serverIp 127.0.0.1 -screen-fullscreen 0 -screen-width 1600 -screen-height 900 -logFile server.log`.
- 관제가 켜지는 조건: 역할이 Server이고 `SystemInfo.graphicsDeviceType != Null`이며 `!Application.isBatchMode`. 에디터에서 "게임 서버로 Play"(Server)를 해도 켜진다(테스트용). 단 에디터에서는 캐릭터 서버 프로세스 제어를 끄고 상태만 보인다(에디터 창이 이미 프로세스를 관리하므로 8081 충돌 방지).
- 창 모드 서버는 `Application.targetFrameRate = 60`.
- 실행 인수 `-noCharacterServer`면 캐릭터 서버를 자동으로 켜지 않는다(이미 따로 실행 중일 때).

### 캐릭터 서버 프로세스 (`CharacterServerProcess`, 순수 C# 클래스, `ServerConsole`이 소유)
- 서버 폴더 찾기 순서: 실행 인수 `-characterServerDir <경로>` → `PlayerPrefs`(`ServerConsole.CharacterServerDir`) → exe 기준 후보 `../../../3D_Paninting/Server`(저장소 안 `Builds/Server/`에서 실행), `../3D_Paninting/Server`, `./3D_Paninting/Server` 중 `main.py`가 있는 첫 곳. 패널에서 경로를 직접 입력·저장할 수 있다.
- 실행: `.venv/Scripts/python.exe`가 있으면 그것으로 `-u main.py --port {httpPort}`, 없고 `uv`가 있으면 `uv run main.py --port {httpPort}`. 둘 다 없으면 "최초 설치" 버튼(`uv sync`, 없으면 venv + pip — `ServerControlWindow.RunSetup`과 같은 명령).
- 로그: `cmd /c ... > "{로그}" 2>&1`, 로그 파일은 exe 폴더 `Logs/character-server.log`. `PYTHONUTF8=1`.
- 상태: 1초마다 `GET http://127.0.0.1:{httpPort}/api/health` (`UnityWebRequest`, 타임아웃 2초) → 실행 중 / 응답 없음, 캐릭터 수.
- 자동 재시작(체크박스, 기본 켬): 운영자가 중지하지 않았는데 프로세스가 끝나면 5초 뒤 다시 켠다. 1분 안에 3번 연속 죽으면 멈추고 패널에 빨간 경고.
- 앱 종료(`OnApplicationQuit`) 때 자신이 켠 프로세스를 `taskkill /PID {pid} /T /F`로 끈다. 자신이 켜지 않은 8081 서버(이미 실행 중)는 끄지 않고 "외부에서 실행 중"으로 표시.

### 화면 구성 (`ServerConsole`, OnGUI, 1600×900 기준, 창 크기에 맞춰 늘어남)
```
┌ 캐릭터서버 ●실행(5명)  게임서버 ●접속 12명  FPS 60  메모리 1.2GB  가동 01:23:45  주소 192.168.0.10 ┐
├─ 접속자 ──────────────────────────┬────────────────────────────────┤
│ id 캐릭터  별명  구역   핑   HP  │                                │
│ 1  7번    민수  광장   45ms  -  [보기][광장으로][퇴장] │   월드 (관찰 카메라)            │
├─ 경기장 ──────────────────────────┤                                │
│ 빨강 34% 민수(3) / 파랑 21% …      │                                │
│ [물감 초기화]                       │                                │
├─ 공지 ────────────────────────────┤                                │
│ [______________________] [보내기]   │                                │
├─ 캐릭터 서버 ──────────────────────┤                                │
│ 폴더 D:\…\Server [변경]  [시작][중지] ☑자동 재시작 │                    │
│ [데이터][기기 로그][사진] 폴더 [캐릭터 목록][스캔 페이지][다운로드 페이지] │  │
├────────────────────────────────────┴────────────────────────────────┤
│ 로그 (이 서버 + 캐릭터 서버, 경고 노랑 / 오류 빨강, 최근 200줄)  [캐릭터 서버 로그 ↔ 게임 서버 로그] │
└─────────────────────────────────────────────────────────────────────┘
```
- 왼쪽 패널 폭 약 560 px, 오른쪽은 비워서 월드가 보이게. `Tab` 키로 패널 숨기기/보이기.
- 맨 위 줄: 캐릭터 서버 상태(색 점), 게임 서버 접속 수(`ConnectedClientsIds.Count`), FPS(0.5초 평균), 메모리(`Profiler.GetTotalAllocatedMemoryLong`), 가동 시간, 이 PC LAN IP(`ServerControlWindow.GetLanIps`와 같은 방식).
- 접속자 표(0.5초마다 갱신): clientId, 캐릭터 번호(0이면 "-"), 별명(`DisplayName`), 구역(`WorldZones.ZoneAt(Feet)` → 0 광장 / 1 경기장), 핑(`GetCurrentRtt`), 경기장 안이면 HP·다운 여부와 그 사람 색 점.
  - [보기]: 관찰 카메라가 그 사람을 따라간다.
  - [광장으로]: 그 사람 기기에 "광장으로 보내기" 메시지 → 그 기기가 스폰 지점으로 `TeleportTo` + `SetRespawnPoint` (끼어서 못 움직이는 사람 구하기).
  - [퇴장]: 확인 창 → `DisconnectClient(clientId, ServerMessages.KickReason)`.
- 경기장: `TurfManager`의 색별 %와 그 색 쓰는 사람 별명(다운시킨 수), [물감 초기화](확인 창 → `ServerReset()`).
- 공지: 한 줄 입력(최대 60자) → [보내기] 또는 Enter → 모든 클라이언트. 최근 보낸 공지 3개 표시.
- 확인 창: OnGUI 모달(가운데 상자 + "예/아니요"), 퇴장·초기화·캐릭터 서버 중지에 쓴다.
- 폴더·페이지 버튼: `Application.OpenURL`(폴더는 `file:///` 경로, 페이지는 `http://127.0.0.1:{httpPort}/…`). 데이터 = `{서버 폴더}/data`, 기기 로그 = `data/logs`, 사진 = `data/photos`.
- 로그: `Application.logMessageReceivedThreaded`를 링 버퍼(200줄)에 모아 표시 + 탭으로 캐릭터 서버 로그 파일 끝 200줄. 메인 스레드에서만 그리기(스레드 콜백은 잠금 후 큐에만 넣음).

### 관찰 카메라 (`ServerObserverCamera`)
- `NetworkBootstrap.CreateObserverCamera`를 대체. 카메라 + `AudioListener`(서버 화면에서 효과음 들리게, 없으면 경고 스팸).
- 자유 비행: 마우스 오른쪽 누른 채 시선, WASD 이동, Q/E 아래/위, Shift ×3, 휠로 속도 조절. 패널 위에서 클릭할 때는 움직이지 않음(`GUIUtility.hotControl` 또는 패널 Rect 검사).
- 따라가기: 대상 `Feet` 뒤 4 m·위 2.5 m에서 바라봄, 부드럽게 따라감. 대상이 나가거나 WASD를 누르면 자유 비행으로.
- 바로가기: 숫자 1~8 = `DebugTeleports.All` 위치 + 위 4 m·뒤 6 m에서 그 방향을 봄, 0 = 광장 위에서 내려다보기(지금 `CreateObserverCamera` 자세).
- 경기장 방은 광장에서 560 m 떨어져 있으므로 바로가기는 순간 이동(보간 없음).

### 서버 화면에서 월드 보이게
- `NetworkPlayer.OnNetworkSpawn`: `if (IsClient)` → `if (IsClient || SystemInfo.graphicsDeviceType != Null)` 로 화면 있는 서버도 캐릭터를 받아 입힌다(헤드리스는 그대로 안 받음).
- `WorldZones`: 기준 위치 = `NetworkPlayer.Local?.Feet` 없으면 `Camera.main`(관찰 카메라에 `MainCamera` 태그) 위치. 다른 플레이어 숨김 규칙도 같은 기준 구역 사용.
- `CharacterGallery`: `IsServer && !IsClient`일 때 끄는 조건을 "헤드리스일 때만"으로 바꾸고, 거리 기준을 위와 같게.
- `CharacterSelectPanel`: 서버에서는 지금처럼 끈다(조작용 패널).
- 물감 자국·몸 물감은 클라이언트 RPC로만 찍히므로 서버 화면에 안 보일 수 있다. 이번 범위에서 고치지 않는다(완료 조건 아님, 확인만 하고 끝 보고에 적기).

### 공지·퇴장·광장으로 (`ServerMessages`, NGO named message — 씬 NetworkObject 추가 없이)
- 메시지 이름: `JE.Announce`(string), `JE.ToPlaza`(내용 없음).
- 퇴장은 메시지 없이 NGO 연결 끊기 사유로 알린다: 서버 `DisconnectClient(id, KickReason)` → 클라이언트 `NetworkManager.DisconnectReason == KickReason` (별도 메시지는 끊기 직전에 보내면 유실될 수 있어 쓰지 않음). `KickReason = "운영자가 연결을 끊었어요"`.
- 서버: `CustomMessagingManager.SendNamedMessageToAll` / `SendNamedMessage(name, clientId, writer, NetworkDelivery.Reliable)`. 쓰기는 `FastBufferWriter`(`WriteValueSafe(string)`, `Allocator.Temp`, 용량 = 바이트 수 + 여유) + `using`.
- 클라이언트: `NetworkBootstrap`이 `OnClientStarted`에서 처리기 등록, `OnClientStopped`에서 해제(도메인 리로드 꺼짐 → 정적 상태는 `SubsystemRegistration`에서 초기화).
  - `JE.Announce` → `AnnouncementDisplay.Show(text, 6초)`.
  - 퇴장: `NetworkBootstrap.HandleClientDisconnected`/`HandleClientStopped`에서 `DisconnectReason == KickReason`이면 `_kicked = true` → `ScheduleReconnect` 안 함, `AnnouncementDisplay.ShowPersistent("운영자가 연결을 끊었어요. 앱을 다시 켜면 들어올 수 있어요.")`.
  - `JE.ToPlaza` → `NetworkPlayer.Local`의 기존 `MoveRigToSpawnPoint()`(private → internal로)를 부른다 = `SpawnPoints.GetPoint(OwnerClientId)`로 `TeleportTo` + `SetRespawnPoint`. 경기장 안이었다면 총·HUD 정리는 `PaintArena`의 기존 영역 판정에 맡김.
- `AnnouncementDisplay`: 클라이언트에서 `NetworkBootstrap`이 붙임. VR = 메인 카메라 앞 1.2 m, 아래 10° 월드 공간 캔버스(레거시 `Text`, 노란 글자 + 반투명 검은 판), 머리를 부드럽게 따라옴. 데스크톱 = 화면 위 가운데 OnGUI 배너. 공지가 겹치면 새 것으로 교체.

## 완료 조건
- [x] 컴파일 오류 없음 (`refresh_unity` → `read_console` Error 0)
- [x] 에디터에서 "게임 서버로 Play"(Server) → 관제 패널·관찰 카메라가 보이고, 캐릭터 서버 제어 버튼은 꺼져 있음(상태만)
- [x] Windows 클라이언트 1대 접속 → 접속자 표에 캐릭터·별명·구역·핑이 나옴, 서버 화면에 그 아바타가 캐릭터 텍스처로 보임
- [ ] [보기] 따라가기, 숫자 키 바로가기(경기장 방 포함), 자유 비행 동작, 패널 클릭 때 카메라 안 움직임
- [x] 공지 → 클라이언트 화면에 6초 표시
- [x] [광장으로] → 클라이언트가 광장 스폰으로 옮겨짐
- [x] [퇴장] → 클라이언트에 안내가 남고 자동 재접속하지 않음, 서버 접속자 표에서 사라짐
- [ ] [물감 초기화] → 클라이언트 화면의 물감·점수 초기화
- [x] `Build Server (Windows)` → `서버_관제.bat`로 실행 시 캐릭터 서버가 자동으로 켜지고(health OK), 창을 닫으면 Python 프로세스도 꺼짐
- [x] 캐릭터 서버 프로세스를 작업 관리자에서 강제로 끄면 5초 뒤 다시 켜짐
- [x] `서버_실행.bat`(헤드리스)는 예전과 같게 동작 (관제 없음, 캐릭터 안 받음)
- [x] `git status`: 씬·프리팹 변경 없음

## 확인 절차
1. 에디터: World 씬 → Server Control 창에서 캐릭터 서버 시작 → "Server (전용)" → 게임 서버로 Play. 패널·카메라 확인.
2. `Tools/Build/Build Windows Client` → `클라이언트_이PC서버.bat`로 접속 → 위 완료 조건의 공지·광장으로·퇴장·초기화 확인.
3. 에디터 Play 중지 → Server Control 창에서 캐릭터 서버 중지 → `Tools/Build/Build Server (Windows)` → `Builds/Server/서버_관제.bat` 실행 → 캐릭터 서버 자동 시작·자동 재시작·종료 시 정리 확인 → 다시 클라이언트로 접속 확인.
4. Quest 실기기: 새 APK 설치 후 공지·광장으로·퇴장 표시 확인 (VR 판 위치·글자 크기).

## 남은 판단 (구현자 몫)
- OnGUI 스타일(글자 크기·색), 표 열 폭, 정확한 카메라 속도 값.
- `CharacterServerProcess`를 에디터 `ServerControlWindow`와 합칠지는 이번에 하지 않는다(복사). 필요하면 다음 작업.

## 구현 기록 (2026-11-18 Claude)
- `WorldZones`는 고치지 않음: 이미 `PlayerLocomotion.Local`이 없으면 `Camera.main` 위치를 쓰므로, 관찰 카메라에 `MainCamera` 태그만 붙였다.
- "광장으로"는 확인 창 없이 바로 보낸다(끼인 사람 구하기용, 되돌릴 일 없음). 퇴장·물감 초기화·캐릭터 서버 중지만 확인 창.
- 캐릭터 서버 로그는 이어 쓰기(`>>`)로 바꿨다(자동 재시작 때 죽은 이유가 지워지지 않게). 설치 로그도 같은 파일(`chcp 65001`).
- 바로가기 카메라는 `DebugTeleports` 자리 위 2.2 m(뒤로 빼면 로비 벽에 묻힘).
- 키 입력은 Input System(`Keyboard.current`/`Mouse.current`) — 프로젝트가 새 입력 시스템만 켜 둠.
- 확인한 것: 에디터 Server Play + Windows 클라이언트(공지 배너·광장으로·퇴장 후 재접속 없음·접속자 표에서 사라짐·캐릭터 텍스처와 스캔 장식이 서버 화면에 보임·따라가기·경기장 바로가기 구역 전환), 빌드 `서버_관제.bat`(캐릭터 서버 자동 시작·Python 강제 종료 후 재시작·창 닫으면 Python 종료), 헤드리스는 관제 없음.
- 확인 못 한 것: [물감 초기화]는 칠한 게 없는 상태에서만 눌러 봄, 패널 마우스 클릭·숫자 키·자유 비행은 코드로만 호출(실제 키·마우스 입력 미확인), Quest 실기기(VR 공지 판 위치·글자 크기), 서버 화면 물감 자국.
