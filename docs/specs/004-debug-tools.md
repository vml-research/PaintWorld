# 004 — 디버그 도구: 순간이동 · 치트 · 성능 표시 · 로그 서버 전송

상태: 검토 완료

## 목표
개발 중 빠르게 테스트하도록 구역 순간이동, 물감총 치트(무적·무한 잉크·스스로 다운·즉시 부활), 이동 치트(날기·속도 배수), 성능 표시(FPS·프레임 시간·드로우콜·메모리·RTT)를 넣는다. 데스크톱은 F키 + OnGUI 창, Quest는 왼손 메뉴 설정 창의 "디버그" 버튼으로 연다.
모든 기기의 경고·오류 로그를 캐릭터 서버(`3D_Paninting/Server`)로 모아 서버 PC 한 곳에서 기기별로 본다.
행사 빌드에서 로그 전송은 항상 켜지고, 치트·디버그 창은 `config.json`의 `"debug": true`일 때만 켜진다 (서버도 같은 플래그로 치트를 거절).

## 범위
- 수정할 파일 (VR 앱, 이 저장소):
  - `Assets/_Project/Scripts/Config/AppConfig.cs` (`debug` 필드, `-debug` 실행 인수)
  - `Assets/_Project/Scripts/Paint/PaintPlayerState.cs` (치트 연결, 다운 처리 분리)
  - `Assets/_Project/Scripts/Player/PlayerLocomotion.cs` (날기·속도 배수 프로퍼티)
  - `Assets/_Project/Scripts/Player/SettingsMenu.cs` ("디버그" 버튼)
  - `Assets/_Project/Scripts/World/FallZone.cs` (날기 중 무시 한 줄)
  - `Assets/Editor/WorldBuilder.cs` (`BuildSettingsMenu`에 디버그 버튼 + VR 디버그 판)
  - `Assets/Editor/ServerControlWindow.cs` ("기기 로그 폴더 열기" 버튼)
- 새로 만들 파일 (VR 앱, `Assets/_Project/Scripts/Debug/`, 네임스페이스 `JobExperienceWorld.DebugTools`):
  - `DebugFlags.cs`, `DebugCheats.cs`, `DebugTeleports.cs`, `DebugStats.cs`, `DebugPanel.cs`(데스크톱 OnGUI + F키), `DebugVrPanel.cs`(VR 판), `LogShipper.cs`
- 수정·새 파일 (서버, 저장소 `D:/Unity/3D_Paninting`):
  - 새 `Server/logs.py`, 새 `Server/tests/test_logs.py`
  - `Server/main.py` (라우트 2개 + 맨 위 API 목록 주석), `Server/README.md` (API 표)
- 건드리면 안 되는 것: `.unity`/`.prefab`/`.asset`/`.meta` 직접 편집(프리팹에 컴포넌트 붙이기는 Claude가 함), `Packages/`, 공유 패키지 `com.wonju.character-shared`, `Contract/`, 기존 서버 API 동작, 물감 무기 수치·판정(`PaintWeapons`, `PaintBallistics`, `TurfManager`), 다른 구역 배치.

## 재사용할 기존 코드
- `AppConfig`/`AppConfigLoader.Current`, `ApplyCommandLine` — `-debug`는 값 없는 인수라 반복문(`args.Length - 1`) 밖에서 `Array.IndexOf(args, "-debug") >= 0`로 따로 본다. `HttpBaseUrl`로 서버 주소.
- `PlayerLocomotion.Local`, `TeleportTo(position, rotation)`, `IsDesktopMode`, `_moveSpeed`, 비네트 계산(463행 근처 `horizontalSpeed / _moveSpeed`).
- `NetworkPlayer.Local`, `Feet`, `CharacterId`.
- `PaintPlayerState`: `ServerDamage`, `ServerTrySpendInk`, `ServerRespawn(byte)`, `_respawnArea`, `_down`, 소유자 Rpc 검사 방식(`rpcParams.Receive.SenderClientId == OwnerClientId`).
- `PaintArena.Instance`, `Contains(Vector3)`.
- `SettingsMenu` 버튼 패턴(`_leftHandedButton.onClick.AddListener`), `WorldBuilder.SettingsButton(rect, name, label, fontSize, anchorMin, anchorMax)`.
- `NetworkBootstrap.OnGUI` 상태 줄 (y 10에 있음 → 디버그 창과 겹치지 않게 y 40부터).
- `TurfManager`의 F9 처리 방식 (`Keyboard.current.f9Key.wasPressedThisFrame`) — 같은 Input System 사용.
- 서버: `main.py`의 `create_app(data_dir, …)`, `HTTPException`, 기존 테스트(`tests/test_api_v2.py`)의 `TestClient` + 임시 `data_dir` 만드는 방식.

## 설계

### 1. debug 플래그 (`DebugFlags`)
- `AppConfig`에 `public bool debug = false;` 추가. `-debug` 실행 인수면 true.
- `public static class DebugFlags`
  - `public static bool Enabled => Application.isEditor || (AppConfigLoader.Current?.debug ?? false);` — 이 기기의 디버그 UI·이동 치트·F키.
  - `public static bool ServerAllowsCheats(NetworkManager nm) => Application.isEditor || nm.IsHost || (AppConfigLoader.Current?.debug ?? false);` — 서버에서 호출, 서버 PC의 config 기준.
- 헤드리스 서버(`Application.isBatchMode` 또는 `SystemInfo.graphicsDeviceType == Null`)에서는 `DebugPanel`을 만들지 않는다.

### 2. 치트 (`DebugCheats`, 플레이어 프리팹의 NetworkBehaviour, 서버 권한)
- `NetworkVariable<bool> _god`, `_infiniteInk` (읽기 Everyone, 쓰기 Server). `public bool God`, `InfiniteInk`.
- 소유자 공개 메서드 → `[Rpc(SendTo.Server)]`:
  - `RequestGod(bool on)` → `SetGodRpc(bool, RpcParams)`
  - `RequestInfiniteInk(bool on)` → `SetInfiniteInkRpc(bool, RpcParams)`
  - `RequestSelfDown()` → `SelfDownRpc(RpcParams)`
  - `RequestInstantRespawn()` → `InstantRespawnRpc(RpcParams)`
- 서버 Rpc 공통 검사: 보낸 사람 == `OwnerClientId` && `DebugFlags.ServerAllowsCheats(NetworkManager)`. 실패하면 `Debug.LogWarning("[DebugCheats] 거절: client {id} {이름}")`만 남기고 무시.
- `SelfDownRpc`: 아레나 안(`PaintArena.Instance.Contains(NetworkPlayer.Feet.position)`)이고 다운 아님 → `_state.ServerDebugDown()`.
- `InstantRespawnRpc`: 다운 중일 때만 → `_state.ServerDebugRespawn()`.
- 무적·무한 잉크는 아레나 밖에서도 켜고 끌 수 있다. 아레나 초기화 때 유지, 퇴장하면 NetworkVariable과 함께 사라진다.

### 3. `PaintPlayerState` 수정 (최소)
- `OnNetworkSpawn`에서 `_cheats = GetComponent<DebugCheats>()` (없어도 동작, null 검사).
- `ServerDamage`: 첫 검사에 `|| (_cheats != null && _cheats.God)` 추가.
- `ServerTrySpendInk`: `_down` 검사 뒤 `if (_cheats != null && _cheats.InfiniteInk) return true;`.
- `ServerDamage`의 다운 처리 블록(`_down.Value = true` ~ `DownFeedRpc`)을 `private void ServerGoDown(PlayerPaintGun attacker)`로 옮긴다:
  - 바닥 물감 색: `attacker != null ? attacker.ColorIndex : ColorIndex`(내 색, 실제 이름 맞춰 사용).
  - `attacker != null`일 때만 `_downs++`, `DownFeedRpc`.
  - `ServerDamage`는 `ServerGoDown(attacker); return true;` — 동작 변화 없음.
- `public void ServerDebugDown()` → `_serverHp = 0; SyncHp(); ServerGoDown(null);`
- `public void ServerDebugRespawn()` → `if (_down.Value) ServerRespawn(_respawnArea);` (`_downUntil` 3초 대기 무시).

### 4. 이동 치트 (`DebugMovement` + `PlayerLocomotion`)
- `PlayerLocomotion`에 `public bool DebugFly { get; set; }`, `public float DebugSpeedMultiplier { get; set; } = 1f;` 추가.
  - 이동 속도: `_moveSpeed * DebugSpeedMultiplier`. 비네트는 원래 `_moveSpeed` 기준 그대로(4×에서 비네트가 과하지 않게, `Clamp01`이 이미 있음).
  - `DebugFly`면: 중력·점프·`JumpPad`/`MovingPlatform` 처리·y < −10 복귀를 건너뛰고, 세로 속도 = 위아래 입력 × `_moveSpeed * DebugSpeedMultiplier`. 충돌(`CharacterController.Move`)은 유지.
  - 위아래 입력: 데스크톱 Space = 위, LeftCtrl = 아래. VR은 회전 스틱(주로 쓰는 손, `ControlSettings`)의 y값, 데드존 0.5 — 날기 중에만 읽는다.
  - 날기를 끄면 그 자리에서 떨어진다(특별 처리 없음).
- `FallZone`: 날기 중이면 무시 (`PlayerLocomotion.Local.DebugFly` 검사 한 줄).
- 이동 치트용 컴포넌트는 따로 없다. `DebugPanel`(F3·F4)과 `DebugVrPanel`이 위 프로퍼티를 직접 바꾼다. 속도 배수 순환: 1 → 2 → 4 → 1.

### 5. 순간이동 (`DebugTeleports`)
- `public static class DebugTeleports` + `public readonly struct Destination { string Name; Vector3 Position; float Yaw; }`, `public static readonly Destination[] All`.
- 처음 좌표 (WorldBuilder 상수 기준, Claude가 Play에서 확인 후 조정):

| 이름 | 위치 | yaw |
|---|---|---|
| 광장 | (0, 0, 0) | 0 |
| 트램폴린 | (30, 0, 0) | 90 |
| 하늘 탑 입구 | (0, 0, 14) | 0 |
| 하늘 정원 | (0, 8, 60) | 0 |
| 아레나 로비 | (−20.25, 0, 0) | 270 |
| 점프맵 | (−24, 0, −30) | 180 |
| 전시관 | (0, 0, −30) | 180 |
| 포토존 | (24, 0, −30) | 180 |
| 숲속 마을 | (−40, 0, 52) | 0 |
| 호수 다리 | (40, 0.16, 34) | 0 |

- `public static bool TryTeleport(int index)`: `PlayerLocomotion.Local`이 있고, 내 `PaintPlayerState`가 다운이 아니면 `TeleportTo(Position + Vector3.up, Quaternion.Euler(0, Yaw, 0))` 후 true. 다운 중(관전석 포함)이면 false + 로그.

### 6. 성능 (`DebugStats`, MonoBehaviour, `DebugPanel`이 같은 오브젝트에 붙임)
- FPS: 0.5초 구간 평균, 같은 구간 최악 프레임 ms.
- `ProfilerRecorder` (`Unity.Profiling`): `ProfilerCategory.Render` "Draw Calls Count", "Triangles Count" — 릴리스 빌드에서 값이 없으면(`Valid` false) "-" 표시. `OnDisable`에서 `Dispose`.
- 메모리: `Profiler.GetTotalAllocatedMemoryLong() / 1MB` (MB).
- RTT: 클라이언트면 `UnityTransport.GetCurrentRtt(NetworkManager.ServerClientId)` ms, 서버/호스트면 "-".
- `public string Line` → `"72 fps · 최악 18.2 ms · DC 143 · 120k tri · 512 MB · RTT 12 ms"`.

### 7. UI (`DebugPanel`)
- `[RuntimeInitializeOnLoadMethod(AfterSceneLoad)]`에서 `DebugFlags.Enabled`이고 헤드리스가 아니면 `DontDestroyOnLoad` 오브젝트 `DebugPanel` 생성 (+ `DebugStats`). 정적 상태는 `SubsystemRegistration`에서 초기화.
- 데스크톱 창 탭 4개: 이동(순간이동 버튼 10개 + 날기 토글 + 속도 배수), 치트(무적·무한 잉크 토글 = `DebugCheats` NetworkVariable 표시, 스스로 다운, 즉시 부활), 성능(`DebugStats.Line` + 연결 상태), 로그(`LogShipper` 최근 50줄, 레벨 필터 All/Warning/Error, 전송 상태 "보냄 N · 실패 N · 버림 N").
- 내 `DebugCheats`는 `NetworkPlayer.Local.GetComponent<DebugCheats>()`. 아직 없으면 치트 버튼 비활성.
- 데스크톱 (`OnGUI`, `#if UNITY_EDITOR || UNITY_STANDALONE`): F1 창 열기/닫기(`GUI.Window`, 왼쪽 위 x 10, y 40, 420×480), F2 오른쪽 위 성능 한 줄, F3 날기, F4 속도 배수 순환, F5 무적, F6 무한 잉크, F7 스스로 다운, F8 즉시 부활. 키는 `Keyboard.current`. (F9 아레나 초기화는 기존 그대로)
- VR 판 (`DebugVrPanel`): 레이 상호작용 `QuickActionsAPI.AddRayCanvasInteraction`이 에디터 전용이라 **`WorldBuilder.BuildSettingsMenu`가 미리 만든다** (설정 창과 같은 방식, `try/catch` 경고도 같게).
  - `SettingsMenu` 루트 아래 두 번째 캔버스 `DebugPanelVr`, 설정 판 오른쪽 0.85 m, 크기 0.9 × 0.7 m, 처음엔 꺼짐. `Sign` + `SettingsButton`으로 만든다.
  - 탭 없이 한 판: 위쪽 버튼 격자(순간이동 10 + 날기 + 속도 ×N + 무적 + 무한 잉크 + 스스로 다운 + 즉시 부활 + 손목 성능 = 17개, 글자 22), 아래쪽 `Text` 하나에 성능 한 줄 + 로그 최근 8줄(Warning 이상, Error 빨강 rich text) + 전송 상태.
  - `DebugVrPanel` (MonoBehaviour, `SettingsMenu` 오브젝트에 붙음): `[SerializeField] Button[] _teleportButtons`, 나머지 버튼·라벨 `[SerializeField]`, `[SerializeField] Text _info`. 열려 있는 동안 0.25초마다 라벨(토글 켜짐 색)·`_info` 갱신. `DebugStats`는 `DebugPanel` 오브젝트의 것을 쓴다.
  - 손목 성능 토글: HUD 쪽 손(걷기 스틱 손) 위 작은 월드 텍스트를 `DebugVrPanel`이 런타임에 만든다(버튼 없는 표시용이라 레이 불필요, `PaintHud` 손목 판과 같은 위치 계산, 그 위 5 cm).
- `SettingsMenu`: `[SerializeField] private Button _debugButton;`, `[SerializeField] private GameObject _debugPanel;` — `Start`에서 `DebugFlags.Enabled`가 아니면 버튼 `SetActive(false)`, 누르면 `_debugPanel` 켜고 끄기, 설정 창을 닫으면(`Close`) 같이 끈다. `WorldBuilder.BuildSettingsMenu`에서 `SettingsButton(rect, "DebugButton", "디버그", 28, new Vector2(0.70f, 0.04f), new Vector2(0.95f, 0.2f))` 만들고 연결.

### 8. 로그 전송 (`LogShipper`, 항상 켜짐 — debug 무관)
- 정적 클래스 + 숨은 `DontDestroyOnLoad` MonoBehaviour. `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]`에서 정적 초기화(큐 비우기, 이벤트 해제), `AfterSceneLoad`에서 `Application.logMessageReceivedThreaded += OnLog` + 오브젝트 생성. 헤드리스 서버에서도 동작.
- `OnLog`(아무 스레드): `ConcurrentQueue<Raw>`에 (UTC 시각, LogType, 메시지, 스택) 넣기만.
- 메인 스레드 `Update`: 큐를 꺼내
  - 화면 링버퍼(모든 레벨, 50줄)에 추가. Error/Exception 개수 카운트.
  - Warning·Error·Exception·Assert는 전송 버퍼(`List<Entry>`)에 추가. 같은 (level, msg)가 버퍼에 이미 있으면 `count++`(시각은 처음 것). 메시지 2000자, 스택은 Error·Exception만 4000자로 자른다. 버퍼 500개 넘으면 앞에서 버리고 `_dropped += 버린 수`.
- 5초마다(그리고 `OnApplicationPause(true)`, `Application.quitting`에서 즉시) `AppConfigLoader.Current`가 있고 전송 중이 아니면 버퍼에서 최대 200개를 떼어 `POST {HttpBaseUrl}/api/logs` (JSON, `UnityWebRequest` + `UploadHandlerRaw`, `Content-Type: application/json`, timeout 5초).
  - 성공(2xx): `_sent += n`, `_dropped = 0`.
  - 실패: 떼어 낸 항목을 버퍼 앞으로 되돌림, `_failures++`. **`Debug.Log*` 호출 금지** (자기 로그가 다시 쌓이는 루프). 상태만 로그 탭에 표시.
  - `quitting` 때는 보내기만 하고 기다리지 않는다.
- 시작 시 Info 항목 1개를 전송 버퍼에 직접 넣는다: `"start {Application.version} {Application.platform} {역할} {SystemInfo.deviceModel}"`. 역할: 서버면 Server/Host, 아니면 Client (처음엔 아직 모르면 "?").
- 기기 이름 `device`: 접두사(`Application.isEditor` → `editor`, Android → `quest`, 그 외 → `win`) + `-` + `SystemInfo.deviceUniqueIdentifier`를 소문자로 바꿔 16진수 문자만 남긴 앞 8자. 남는 게 없으면 `deviceUniqueIdentifier.GetHashCode()`의 `x8`.
- 보낼 때마다 그 시점 `clientId`(NetworkManager 없거나 미연결이면 −1), `characterId`(`NetworkPlayer.Local?.CharacterId ?? -1`)를 함께.
- JSON은 `JsonUtility`용 `[Serializable]` 클래스(`LogBatch`, `LogEntry`)로 만든다. 필드 이름 = 아래 JSON 키.
- 공개: `public static IReadOnlyList<string> Recent`(또는 레벨 포함 구조체), `Sent`, `Failures`, `Dropped`, `ErrorCount`.

### 9. 서버 API (`3D_Paninting/Server`)
`POST /api/logs` (JSON):
```json
{ "device": "quest-1a2b3c4d", "platform": "Android", "role": "Client",
  "appVersion": "0.1.0", "clientId": 3, "characterId": 7, "dropped": 0,
  "entries": [ { "t": "2026-10-28T14:03:11Z", "level": "Error",
                 "msg": "...", "stack": "...", "count": 4 } ] }
```
- `logs.py`: `class DeviceLogs(logs_dir: Path)`, `append(batch: dict) -> None`, `list() -> list[dict]`, 상수 `MAX_BODY = 256 * 1024`, `MAX_ENTRIES = 200`, `MAX_FILE = 5 * 1024 * 1024`, `LEVELS = {"Log","Warning","Error","Exception","Assert"}`, `DEVICE_RE = r"^[a-z]+-[0-9a-f]{1,16}$"`.
- 검증 (pydantic 모델 또는 수동):
  - 본문 크기 > 256 KB → 413 (`request.body()` 길이로 먼저 확인).
  - `device` 정규식 불일치 → 400 (파일 이름으로 쓰므로 경로 조작 방지).
  - `entries` 리스트 아님 / 200개 초과 → 400. `level`이 목록 밖이면 그 항목을 `Log`로. `msg`·`stack`은 서버에서도 각각 2000·4000자로 자름, `count`는 1 이상 정수(아니면 1).
- 저장: `data_dir / "logs" / f"{device}.log"`에 UTF-8로 이어 쓰기, 스레드 락 1개(`threading.Lock`). 줄 형식:
  - `2026-10-28T14:03:11Z [Error] (client 3, char 7, Client 0.1.0) msg ×4` (`count` 1이면 `×` 생략)
  - 스택은 다음 줄부터 4칸 들여쓰기.
  - `dropped > 0`이면 `... [Warning] (dropped N)` 한 줄 추가.
  - 쓰기 전 파일이 5 MB 이상이면 `{device}.log.1`로 바꾼다(기존 `.1` 덮어씀).
- 응답 `{"ok": true, "written": n}`.
- `GET /api/logs` → `{"devices": [{"device", "size", "updatedAt"}]}` (`.log` 파일만, `updatedAt` ISO UTC).
- `main.py` 맨 위 API 주석과 `README.md` API 표에 두 줄 추가.
- `tests/test_logs.py`: 정상 저장(파일 내용에 `×4`·스택 들여쓰기), 잘못된 device(`../x`, `Quest-1`) 400, 256 KB 초과 413, 201개 400, 5 MB 넘으면 `.1` 회전, `GET /api/logs` 목록.

### 10. 서버 컨트롤 창
- `ServerControlWindow`의 "데이터 폴더 열기" 옆에 "기기 로그 폴더 열기" 버튼: `{서버 폴더}/data/logs` (없으면 만들고) `EditorUtility.RevealInFinder`.

### 11. Claude Code가 할 연결 작업 (Codex는 하지 않음)
- `NetworkPlayer.prefab`에 `DebugCheats` 컴포넌트 추가 (프리팹 직접 수정, MCP).
- `WorldBuilder.Build(false)`로 World 씬 다시 생성 → 설정 창 디버그 버튼·VR 디버그 판·레이 확인.
- 순간이동 좌표를 Play에서 하나씩 확인하고 조정.

## 완료 조건
- [ ] VR 앱 컴파일 오류 없음 (에디터, Android, Windows 정의 모두 — `OnGUI` 부분은 `#if`)
- [ ] `uv run pytest`(Server) 통과, 새 `test_logs.py` 포함
- [ ] debug false인 클라이언트: 설정 창에 디버그 버튼 없음, F1~F8 무반응, 서버로 보낸 치트 Rpc 거절 + 서버 경고 로그
- [ ] 무적 중 맞아도 HP 그대로, 무한 잉크 중 잉크 그대로, 스스로 다운은 킬 수·킬 알림 없음, 즉시 부활은 3초 대기 없음
- [ ] 날기: 위아래 이동, 충돌 유지, 끄면 떨어짐, 물·낙하 복귀 안 걸림
- [ ] 로그: 서버 없을 때 쌓였다가 서버 켜면 전송, 같은 오류 반복은 `×N` 한 줄, 실패해도 콘솔에 전송 오류 로그 없음
- [ ] 기존 동작 변화 없음 (일반 다운·부활·킬 알림·점수판)

## Claude Code가 할 확인
1. 콘솔 컴파일 확인 → 11번 연결 작업 → World 씬 재생성.
2. 서버 컨트롤 창으로 캐릭터 서버 시작, 에디터 Host Play: F1 창 4탭, F2~F8 하나씩, 순간이동 10곳 좌표 확인.
3. 콘솔에서 `Debug.LogError` 몇 번(같은 메시지 반복 포함) → `3D_Paninting/Server/data/logs/editor-*.log`에 `×N`과 스택 확인. 서버 중지 → 오류 → 서버 시작 → 밀린 로그 도착 확인.
4. Windows 클라이언트(debug 없음)를 Host에 붙여 F키 무반응, 디버그 버튼 없음 확인. `-debug`로 다시 켜서 치트가 Host에서 허용되는지 확인.
5. Meta XR Simulator로 설정 창 → 디버그 판 레이 조작 확인. Quest 실기기는 사용자.
6. CLAUDE.md에 디버그 도구·로그 API 요약 추가.
