# 003 — 물감 아레나: 관전석 · 부활 전 준비 · 손맛(진동·효과음) · 다운 기록

상태: 검토 완료

## 목표
다운되면 아레나 위에 떠 있는 유리 관전석으로 옮겨져 아래 경기를 구경한다. 관전석에서 색·무기·부활 위치를 고른 뒤 "부활하기"로 아레나에 돌아가거나 "아레나 나가기"로 로비로 나간다 (지금은 3초 뒤 자동 부활). 아무것도 안 누르면 다운 10초 뒤 고른 위치에서 자동 부활한다.
맞히기·맞기·다운에 진동과 효과음을 붙이고, 누가 누구를 다운시켰는지 알림(킬 알림)과 사람별 다운시킨 수를 점수판에 보인다.
팀전·라운드제는 이번 범위가 아니다 (보류).

## 범위
- 수정할 파일:
  - `Assets/_Project/Scripts/Paint/PaintPlayerState.cs`
  - `Assets/_Project/Scripts/Paint/PlayerPaintGun.cs`
  - `Assets/_Project/Scripts/Paint/PaintArena.cs`
  - `Assets/_Project/Scripts/Paint/PaintHud.cs`
  - `Assets/_Project/Scripts/Paint/PaintScoreboard.cs`
  - `Assets/_Project/Scripts/Paint/InkPackSpawner.cs` (먹을 때 소리만)
  - `Assets/Editor/WorldBuilder.cs` (`BuildPaintArena`, `BuildPaintLobby`의 규칙 안내 문구)
- 새로 만들 파일:
  - `Assets/_Project/Scripts/Paint/PaintSpectatorPanel.cs`
  - `Assets/_Project/Scripts/Paint/PaintSfx.cs`
- 건드리면 안 되는 것: `.unity`/`.prefab`/`.asset`/`.meta`(Build 실행 때 코드가 만드는 에셋은 괜찮음), `Packages/`, 공유 패키지, 무기 수치(`PaintWeapons`), 칠하기·판정 로직(`TurfManager`, `PaintBallistics`, `AvatarHitboxes`), 아레나 바닥·벽·장애물 배치, 다른 구역.

## 재사용할 기존 코드
- `PaintPlayerState`: `_down`, `_downUntil`, `ServerRespawn()`, `RespawnRpc(position, rotation)`(소유자 `PlayerLocomotion.TeleportTo`), `RequestColor`/`RequestWeapon`(서버 Rpc, 보낸 사람 = 소유자 확인), `OnDownChanged`(이미 다운 진동 있음), 데스크톱 키 처리(`Update`).
- `PaintArena.TryGetRespawnPoint` (다른 사람에게서 먼 3곳 중 하나), `Contains` (y −1 ~ `_size.y` = 10), `Instance`.
- `PaintLobbyPanel`, `PaintWeaponPanel`: 그대로 관전석에 한 벌 더 놓는다 (`LocalState()`로 내 상태를 찾으니 코드 수정 없이 동작).
- `PlayerPaintGun.Vibrate(amplitude, duration)`, `HitRpc`(이미 맞은 사람 진동 있음), `ServerApplyHit`(→ `target._state.ServerDamage`).
- `PaintScoreboard`: 0.5초마다 글 갱신, `NamesFor(color)`.
- `PaintHud`: 다운 회색 판 `_downCanvas`, `_inArena`.
- `WorldBuilder`: `Block`, `Decor`, `GlassMat`, `Mat`, `Sign`, `ChoicePanel`(+ 그 안의 `QuickActionsAPI.AddRayCanvasInteraction`), `SettingsButton`(버튼 하나 만들기 방식), 점수판 만드는 코드(`BuildPaintArena` 끝).

## 설계

### 1. 관전석 (WorldBuilder, `PaintArena/Spectator`)
- 아레나 가운데 위(중심 x −40, z 0)에 떠 있는 12 × 8 m 방. 바닥 윗면 y 10.5 → `PaintArena.Contains`(y ≤ 10) 밖이라 총·HUD가 나오지 않고 판정·부활 지점 계산에서도 빠진다.
- 바닥: 가운데 8 × 4 m는 유리(`GlassMat("World_SpectatorGlass", …)` 충돌 있는 `Block`, 두께 0.1)로 아래가 보이고, 둘레는 나무색 `Block`(`World_Deck` 재사용). 높은 곳이 무섭지 않게 유리는 가운데만.
- 둘레 벽: 유리 `Block` 높이 2.4 m(점프로 못 넘음), 두께 0.1. 지붕 없음.
- 관전 위치 4곳(`_spectatorPoints`, 바닥 나무 부분 위 y 10.55, 가운데를 바라봄)을 `PaintArena`에 넣는다.
- 북쪽 벽 안쪽(남쪽을 보게)에 판 3개, 눈높이 y 10.5 + 1.3:
  - 색 고르기 판 (`ChoicePanel` + `PaintLobbyPanel`, 로비와 같은 설정)
  - 무기 판 (`ChoicePanel` + `PaintWeaponPanel`)
  - 관전 판 (`PaintSpectatorPanel`, 아래 2)
- 남쪽 벽 안쪽(북쪽을 보게) 위에 점수판 사본 하나 (`Sign` + `PaintScoreboard`, 4 × 2.6 m, 글자 160) — 위에서는 원래 점수판이 잘 안 보이므로.
- 아레나 나가기 위치 `_exitPoint`: 로비 가운데 (x −20.25, y 0.05, z 0), 동쪽(광장 쪽)을 바라봄 — `PaintArena`에 넣는다.
- 로비 규칙 안내 문구 "0이 되면 다운 → 3초 뒤 부활" → "0이 되면 다운 → 위 관전석에서 준비하고 부활".
- 이 오브젝트들은 Static 정적 배칭 대상이어도 된다. 실시간 라이트 추가 금지.

### 2. 다운 → 관전 → 부활 흐름 (서버 권한)
`PaintPlayerState` 상수: `DownDuration` 3 → 의미를 "부활 가능까지 최소 시간"으로, 새 `SpectateDelay = 1f`(다운 회색 판을 보여 준 뒤 관전석으로).
1. `ServerDamage`에서 다운 → 지금처럼 `_down = true`, `_downUntil = Time.time + DownDuration`, 물감 터짐. 새로 `_spectateAt = Time.time + SpectateDelay`.
2. `ServerTick`: 다운 중 `_spectateAt`이 지나면 한 번만 `arena.TryGetSpectatorPoint(out pos, out rot)` → `RespawnRpc(pos, rot)`(이름은 그대로 써도 되고 `TeleportRpc`로 바꿔도 됨). 다운 후 `AutoRespawnDelay = 10f`(새 상수, `_downUntil`과 별개로 `_autoRespawnAt = 다운 시각 + 10`)가 지나면 `ServerRespawn(_respawnArea)`로 자동 부활 (관전석에 아직 안 갔어도).
3. 소유자가 관전 판에서 누른다:
   - 부활 위치 버튼 → `RequestRespawnArea(byte area)` → `RequestRespawnAreaRpc`: 보낸 사람 = 소유자, area ≤ 2 → 서버 필드 `_respawnArea`에 저장 (자동 부활도 이 값을 쓴다, 접속 때 0).
   - `RequestRespawn()` → `[Rpc(SendTo.Server)] RequestRespawnRpc(RpcParams)`: 보낸 사람 = 소유자, `_down` 참, `Time.time >= _downUntil`일 때만 → `ServerRespawn(_respawnArea)`.
   - `RequestLeave()` → `RequestLeaveRpc`: 보낸 사람 = 소유자, `_down` 참일 때만 → HP·잉크 가득, `_down = false`, 무적 없음, `arena.ExitPoint`로 `RespawnRpc`.
4. `ServerRespawn(byte area)`: `arena.TryGetRespawnPoint(area, out …)`로 바꾼다. area 0 = 자동(지금 방식), 1 = 북쪽(z > 아레나 중심), 2 = 남쪽(z < 중심). 그쪽 지점만 두고 같은 규칙(다른 사람에게서 먼 3곳 중 하나). 그쪽에 지점이 없으면 자동.
5. 다운된 채로 관전석 안에 있는 동안 HP 회복·잉크 회복 없음 (지금처럼 `ServerTick`이 다운이면 return).
6. 데스크톱: 다운 중 R = 부활(자동 위치), X = 나가기 (C·숫자키 색·무기는 지금처럼).
- `PaintArena` 추가: `[SerializeField] Vector3[] _spectatorPoints`, `[SerializeField] Vector3 _exitPoint`, `[SerializeField] float _exitYaw`, `TryGetSpectatorPoint(out Vector3, out Quaternion)`(랜덤, 관전석 가운데를 봄), `ExitPoint`/`ExitRotation`, `TryGetRespawnPoint(int area, out …)` (기존 시그니처는 area 0으로 남기거나 바꿔도 됨).
- 관전석에 있는 사람(다운)은 `Contains` 밖이라 공 판정·충전팩·부활 지점 거리에서 이미 빠진다 — 따로 처리하지 않는다.

### 3. `PaintSpectatorPanel` (관전 판, MonoBehaviour, `JobExperienceWorld.Paint`)
```csharp
[SerializeField] private Text _statusText;
[SerializeField] private Button[] _areaButtons;   // 0 자동 / 1 북쪽 / 2 남쪽
[SerializeField] private Button _respawnButton;
[SerializeField] private Button _leaveButton;
```
- `LocalState()`는 `PaintLobbyPanel`과 같은 방식.
- 고른 부활 위치는 `RequestRespawnArea`로 서버에 보내고 이 판에도 기억 (기본 0), 고른 버튼 강조(`Outline`, 로비 판과 같은 색 방식).
- 상태 글: 다운 아님 → "관전석 — 아래 경기를 구경해요"; 다운이고 부활까지 남은 시간 > 0 → "다운! {n}초 뒤 부활할 수 있어요"(남은 시간은 클라이언트가 다운된 순간부터 `DownDuration`을 센다 — `PaintPlayerState`에 `DownSince`(소유자 기기에서 `_down`이 참이 된 `Time.time`) 공개 프로퍼티와 `public const float DownDuration`); 그 뒤 → "색·무기를 고르고 부활하기를 누르세요
{m}초 뒤 자동 부활" (m = `AutoRespawnDelay` − 경과, `public const float AutoRespawnDelay`).
- 부활 버튼은 다운이고 시간이 지났을 때만 `interactable`. 나가기 버튼은 다운일 때만.
- WorldBuilder: `ChoicePanel` 위치 하나 + 버튼 5개(`SettingsButton` 방식, 위 줄 위치 3개, 아래 줄 부활·나가기 크게). Ray Canvas 연결은 `ChoicePanel`과 같게.

### 4. HUD (`PaintHud`)
- 다운 회색 판은 `IsDown && _inArena`일 때만 (관전석으로 가면 사라진다). 문구 "다운!\n잠시 뒤 관전석으로 가요".
- 킬 알림 한 줄(아래 6)을 받으면 손목 판 아래에 3초 동안 보인다 (데스크톱은 OnGUI에 같은 글). 손목 판이 꺼져 있어도(관전석) 데스크톱 OnGUI·VR은 눈앞 아래쪽 작은 글(0.6 m 앞, 아래 0.25 m)로 3초.
  - 내가 다운시킴: "{상대 이름} 다운!" (내 색)
  - 내가 다운됨: "{상대 이름}에게 다운됐어요"

### 5. 진동 (이미 있는 것 + 추가)
- 있음: 쏠 때(`Vibrate`), 맞았을 때(`HitRpc`, 다른 손), 다운(`OnDownChanged`).
- 추가 (소유자 기기, 데스크톱이면 안 함):
  - 내가 맞혔을 때: `HitRpc`에서 `IsOwner`(= 쏜 사람 기기) → `Vibrate(0.25f, 0.05f)`. 같은 프레임 여러 발이면 한 번만.
  - 내가 다운시켰을 때: 킬 알림을 받으면 `Vibrate(0.8f, 0.2f)`.
  - 부활할 때 다른 손 짧게 0.3 / 0.1 s.

### 6. 다운 기록 + 킬 알림
- `PaintPlayerState`: `NetworkVariable<ushort> _downs`(서버 쓰기, 내가 다운시킨 수), `public int Downs`. 아레나 초기화(서버 컨트롤 창 / F9로 `TurfManager` 초기화하는 곳)에서 모두 0으로 — 초기화 코드 위치를 찾아 함께 지운다.
- `ServerDamage(int amount, PlayerPaintGun attacker)`로 바꾼다 (색은 `attacker.ColorIndex`). 다운되면 `attacker.State._downs.Value++` 후 `DownFeedRpc(attacker.NetworkObjectId, (byte)attacker.Weapon)`를 **맞은 사람의** `PaintPlayerState`에서 `SendTo.Everyone`.
- 모든 기기: `DownFeedRpc`가 정적 이벤트 `public static event Action<PaintPlayerState attacker, PaintPlayerState victim, PaintWeaponType weapon> Downed`를 부른다. 정적 이벤트는 `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]`에서 null로.
- `PaintScoreboard`:
  - 이름 옆에 다운시킨 수: "민수 3" 형식 대신 "민수(3)" — 0이면 숫자 없이.
  - 아래에 최근 킬 알림 4줄 "<color=A색>A</color> → <color=B색>B</color> ({무기 이름})", 20초 지나면 지운다. `Downed`를 구독/해제(OnEnable/OnDisable).
  - 관전석 점수판 사본도 같은 컴포넌트라 자동으로 같다.

### 7. 효과음 `PaintSfx` (오디오 파일 없음, 코드로 만든 소리)
- 프로젝트에 효과음 파일이 없다. `AudioClip.Create`(모노, 22050 Hz)로 Awake에 한 번 만든다:
  - `Fire`: 0.08 s 짧은 "퐁" (사인 600→300 Hz 스윕 + 약한 노이즈, 빠른 감쇠)
  - `Splat`: 0.15 s 물감 철퍽 (저역 노이즈, 감쇠)
  - `HitConfirm`: 0.1 s "띵" (사인 1200 Hz + 2400 Hz 배음, 감쇠)
  - `Hurt`: 0.15 s 낮은 "퍽" (사인 180 Hz + 노이즈)
  - `Down`: 0.5 s 내려가는 음 (사인 700→200 Hz)
  - `Respawn`: 0.35 s 올라가는 두 음 (523 → 784 Hz)
  - `InkPack`: 0.2 s 올라가는 꿀렁 (사인 300→900 Hz)
  - 클리핑 없게 최대 진폭 0.6, 시작·끝 5 ms 페이드.
- `PaintArena`가 화면 있는 기기(`SystemInfo.graphicsDeviceType != Null`)에서 Awake 때 `PaintSfx`를 자기 오브젝트에 붙인다. `PaintSfx.Instance`(정적, SubsystemRegistration에서 null), OnDestroy에서 만든 클립 `Destroy`.
- `Play(Clip clip, Vector3 position, float volume)` 3D: AudioSource 풀 12개(자식 오브젝트, `spatialBlend` 1, Linear rolloff, min 1 m, max 20 m, `dopplerLevel` 0, `playOnAwake` false). 다 쓰고 있으면 가장 오래된 것을 다시 쓴다. `Play2D(Clip, volume)`: 2D 전용 AudioSource 1개 `PlayOneShot`.
- 같은 소리는 0.05 s 안에 다시 안 냄(개틀링·호스가 많아도 소리 폭주 없게). 소리 종류별 마지막 시각만 기억.
- 부르는 곳:
  - 쏘기: 쏜 기기 `Play2D(Fire, 0.35)`, 다른 기기 `ShotRpc`에서 총구 위치 3D `Play(Fire, 0.5)`.
  - 벽·바닥 자국 생길 때(`PaintArena`의 자국 만드는 곳) 3D `Splat 0.4`.
  - 맞힘: 쏜 사람 기기 `Play2D(HitConfirm, 0.6)`. 맞음: 맞은 사람 기기 `Play2D(Hurt, 0.7)`.
  - 다운: 모든 기기 3D 맞은 사람 발 위치 `Down 0.8`. 부활: 소유자 `Play2D(Respawn, 0.6)`.
  - 충전팩 먹음: 먹은 소유자 기기 `Play2D(InkPack, 0.6)` (`InkPackSpawner`에서 먹은 사람을 알 수 있는 클라이언트 쪽 지점에 — 없으면 서버가 소유자에게 Rpc 하나 추가).
- `AudioListener`는 OVRCameraRig 눈 카메라에 있다고 가정 (Claude가 확인).

## 완료 조건
- [ ] 컴파일 오류 없음 (에디터·런타임 모두)
- [ ] `WorldBuilder.Build(false)`로 관전석(유리 바닥·벽, 판 3개, 점수판 사본)이 생기고, `PaintArena`에 관전 위치 4곳·나가기 위치가 들어간다
- [ ] 다운 → 1초 뒤 관전석으로, 3초 전에는 부활 불가, 10초 뒤 고른 위치로 자동 부활, 부활 위치 자동/북/남, 나가기는 로비로 (모두 서버가 검증)
- [ ] 정적 상태(`PaintSfx.Instance`, `Downed`) SubsystemRegistration 초기화, 만든 AudioClip Destroy
- [ ] 헤드리스 서버에서 `PaintSfx`가 생기지 않는다
- [ ] CLAUDE.md는 고치지 않는다 (Claude Code가 갱신)

## Claude Code가 할 확인
- `refresh_unity` → `read_console`(Error) → `WorldBuilder.Build(false)` → 콘솔
- 씬 카메라로 관전석 위치·유리 바닥 아래가 보이는지 스크린샷
- Host + 데스크톱 클라이언트로: 다운 → 관전석, 색·무기 바꾸기, R 부활/북·남, X 나가기, 킬 알림·점수판 숫자, 소리 나는지
- `AudioListener` 위치 확인, Quest 실기기에서 진동·소리 크기
- CLAUDE.md "물감총" 절 갱신

## 검토 기록 (Claude, 2026-11-11)
- 코드 검토 통과. 이미 `9d609dc`로 커밋·AGENTS.md에 반영되어 있음.
- 서버 검증 확인: `RequestRespawnAreaRpc`(소유자·area ≤ 2), `RequestRespawnRpc`(소유자·다운·`_downUntil` 경과), `RequestLeaveRpc`(소유자·다운).
- 관전석 1초·자동 부활 10초(`_spectateAt`/`_autoRespawnAt`), `_downs` 초기화(`TurfManager` → `ServerResetDowns`).
- 정적 상태 `PaintSfx.Instance`·`Downed` SubsystemRegistration 초기화, 클립 `Destroy`, 헤드리스(`GraphicsDeviceType.Null`)에서 `PaintSfx` 안 붙음.
- 이번 검토에서 Play 재확인은 하지 않음 (이후 005~007에서 아레나를 계속 Play로 사용함). Quest 진동·소리 크기는 실기기 확인 필요.
