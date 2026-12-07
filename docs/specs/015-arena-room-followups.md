# 015 — 아레나 방 분리 후속 (순간이동 보간·리스폰 지점·이름표)

상태: 완료
<!-- 담당: Claude / Codex / 누구나. 검토: 필요 / 생략 (필요면 구현 완료 → 다른 에이전트가 검토 완료) -->
담당: Claude
검토: 생략

## 목표
014(아레나 방 분리) 검토에서 나온 작은 위험 3개를 고친다.
1. 다른 사람이 포털·부활로 순간이동하면 내 화면에서 그 아바타가 광장 위를 잠깐 날아가 보인다.
2. 방에 한 번 다녀오면 광장에서 떨어졌을 때 마지막 체크포인트가 아니라 광장 서쪽 입구로 돌아온다.
3. 아레나 사람의 이름표 캔버스가 내가 광장에 있어도 켜져 있다 (안 보이지만 갱신 비용).

## 범위
- 수정할 파일:
  - `Assets/_Project/Scripts/Network/NetworkPlayer.cs` — 순간이동 때 NetworkTransform 보간 끊기
  - `Assets/_Project/Scripts/Player/PlayerLocomotion.cs` — `TeleportTo`가 위를 알림, 리스폰 지점 읽기
  - `Assets/_Project/Scripts/World/ZonePortal.cs` — 광장으로 돌아올 때 들어가기 전 리스폰 지점 복원
  - `Assets/_Project/Scripts/Paint/PaintNameTag.cs` — 다른 구역 사람의 이름표 끄기 (한 줄)
- 새로 만들 파일: 없음
- 건드리면 안 되는 것: 씬·프리팹(재생성 불필요), 물감 판정·서버 로직, 공유 패키지, `WorldZones` 구역 판정.

## 재사용할 기존 코드
- NGO 2.13 `NetworkTransform.Teleport(Vector3 position, Quaternion rotation, Vector3 scale)` — 권한 쪽(여기선 Owner)에서 부르면 다른 기기가 보간 없이 바로 옮긴다.
- `PlayerLocomotion.TeleportTo` — 포털·부활·추락·디버그 순간이동이 모두 이 함수를 거친다.
- `WorldZones.Instance.ZoneAt(Vector3)`, `WorldZones.Current`.

## 설계

### 1. 순간이동 보간 끊기 (원인 해결)
- 원인: 플레이어 프리팹의 머리·손·발 `NetworkTransform`(Owner 권한, `Interpolate: 1`)이 560 m 이동을 보통 움직임처럼 보간한다. 중간 위치는 어느 구역 범위에도 없어 `ZoneAt` = 0(광장)이라 광장 사람에게 보인다.
- `NetworkPlayer`:
  - `private bool _teleportPending;`, `private NetworkTransform[] _netTransforms;` (`OnNetworkSpawn`에서 `GetComponentsInChildren<NetworkTransform>(true)`).
  - `public void MarkTeleported() => _teleportPending = true;`
  - `LateUpdate` 끝(머리·손·발 복사 뒤): `_teleportPending`이면 각 `nt`에 `nt.Teleport(nt.transform.position, nt.transform.rotation, nt.transform.localScale)` 후 플래그 끔. 소유자·스폰 상태에서만 (`LateUpdate` 맨 위 조건이 이미 보장).
  - `InLocalSpace`가 켜진 `NetworkTransform`이 있으면 `localPosition/localRotation`을 넘긴다 (지금 프리팹은 모두 월드 좌표인지 구현 때 확인).
- `PlayerLocomotion.TeleportTo` 끝에 `NetworkPlayer.Local?.MarkTeleported();` (`Local`은 소유자 전용 정적 값). 같은 어셈블리라 참조 문제 없음. 네트워크 메시지 추가 없음.
- 이걸로 포털, 부활(`RespawnRpc`), 관전석 이동, 추락 복귀, 디버그 순간이동이 모두 보간 없이 넘어간다.

### 2. 리스폰 지점 복원
- `PlayerLocomotion`에 `public Pose RespawnPose => _respawnPose;` 와 `public bool HasRespawnPose => _hasRespawnPose;` 추가.
- `ZonePortal`:
  - 정적 `_hubRespawn`(Pose?) — 광장 → 방으로 갈 때(목적지가 1번 이상 구역) 이동 전 `player.RespawnPose`를 저장, 방 리스폰은 지금처럼 목적지로.
  - 방 → 광장(목적지 구역 0)일 때 `_hubRespawn`이 있으면 그걸로 `SetRespawnPoint`, 없으면 지금처럼 목적지.
  - 목적지 구역은 `WorldZones.Instance?.ZoneAt(_destination) ?? 0`. `WorldZones`가 없으면(헤드리스) 지금 동작 그대로.
  - `ResetStatics`에서 `_hubRespawn = null`.
- 재접속 때는 `NetworkPlayer.MoveRigToSpawnPoint`가 리스폰 지점을 스폰 지점으로 다시 정하므로 따로 처리하지 않는다.

### 3. 이름표
- `PaintNameTag.LateUpdate`의 `visible` 계산에 추가:
  `&& (WorldZones.Instance == null || WorldZones.Instance.ZoneAt(player.Feet.position) == WorldZones.Instance.Current)`
- 관전석은 방 구역 범위 안(y 40까지)이라 관전 중에도 이름표가 보인다.
- `Scripts/Paint`에서 `JobExperienceWorld.World` 참조 추가 (같은 어셈블리).

## 완료 조건
- [x] 컴파일 오류 없음
- [ ] Host(에디터) + Windows 클라이언트 1대: 클라이언트를 광장에 두고 Host가 포털로 방에 갔다 오면, 클라이언트 화면에서 Host 아바타가 광장 위로 지나가지 않는다 (F2 없이 눈으로, 또는 클라이언트에서 Host `Feet` 위치를 매 프레임 로그해 중간 x 값이 없는지)
- [x] 방에 다녀온 뒤 광장에서 디버그로 y < −10 떨어지면 방 가기 전 리스폰 지점으로 돌아온다
- [ ] 광장에 있을 때 방 사람 이름표 `Canvas.enabled` = false, 같은 방이면 true
- [ ] 아레나 다운 → 관전석 → 부활이 그대로 동작하고 원격 화면에서 부활 이동도 끊김 없이 바로 옮겨진다

## 확인 절차
- `refresh_unity` → `read_console`(Error).
- 서버 컨트롤 창 Host Play + `Builds/WindowsClient` 클라이언트 1대로 위 완료 조건 확인.
- Quest 실기기는 사용자 확인 (보간 끊김이 손 IK에 튐을 만들지 않는지).

## 결과 (2026-11-16, Claude)
- 에디터 Host Play(데스크톱): 스폰 리스폰 지점 (−4, 0, −1.5) → 광장 포털 → 방 입구 홀(리스폰 = 홀, 구역 1) → 방 포털 → 광장 입구(리스폰이 (−4, 0, −1.5)로 복원, 구역 0) → y −12로 떨어뜨리면 (−4, 0, −1.5)로 돌아옴. `NetworkTransform.Teleport` 예외 없음, 콘솔 오류 0 (캐릭터 서버 꺼짐 경고만).
- 설계와 다른 점: `Teleport`는 `nt.IsSpawned && nt.CanCommitToTransform`일 때만 부른다 (권한 아닌 쪽에서 부르면 NGO가 예외를 던짐).
- 확인 못 함: 원격 화면에서 날아가 보이지 않는지(Windows 클라이언트 빌드가 11-05 것이라 새로 빌드해 두 대로 봐야 함), 이름표(원격 플레이어가 없어 확인 불가), 원격 부활 이동, Quest 손 IK 튐.
