# 005 — 물감 무기 고도화: 호스 물줄기 · 레일건 · 대걸레 근접 · 폭탄 궤적

상태: 검토 완료

## 목표
무기마다 손맛과 칠하는 모양을 뚜렷하게 나눈다.
- 호스: 공 여러 개가 아니라 이어진 **물줄기**로 보인다.
- 차저 → **레일건**: 느리지만 강력하다. 2초 모으는 동안 천천히 걷고, 코일이 하나씩 빛나며 윙 소리가 올라간다. 놓으면 사람을 **관통**하는 화려한 빔(흰 심 + 색 외피 + 나선)이 나가고 지나간 길에 물감을 뿌린다. 가득 모으면 한 방(120). **반동이 크다**: 총이 튀어 오르고 몸이 뒤로 밀리고 강한 진동.
- 롤러 → **대걸레**: 두 기능 — **휘둘러 때리는 근접 공격**(휘두른 자리 칠하기) + 걸레를 바닥에 대고 **닦기**(지나간 바닥 칠하기).
- 물감 폭탄: 누르고 있으면 **날아갈 궤적 점선**이 보인다. 멀어질수록 옅어지고 앞쪽 일부만 보인다(떨어질 곳을 정확히 알려주지 않음). 놓으면 던진다.
- 무기마다 칠하는 범위가 다르다 (아래 표).

## 범위
- 수정할 파일:
  - `Assets/_Project/Scripts/Paint/PaintWeapons.cs`
  - `Assets/_Project/Scripts/Paint/PlayerPaintGun.cs`
  - `Assets/_Project/Scripts/Paint/PaintBallistics.cs`
  - `Assets/_Project/Scripts/Paint/PaintArena.cs`
  - `Assets/_Project/Scripts/Paint/PaintWeaponPanel.cs` (롤러 모델 → 대걸레 모델)
  - `Assets/_Project/Scripts/Paint/PaintSfx.cs` (레일건 소리 2종 합성 추가)
  - `Assets/_Project/Scripts/Player/PlayerLocomotion.cs` (레일건: 모으는 동안 걷기 속도 배율, 반동 밀림 — 이 두 가지만)
  - `Assets/_Project/Scripts/Paint/PaintHud.cs` (무기 이름만 쓰고 있으면 그대로, 롤러 전용 표시가 있으면 대걸레로)
  - `Assets/Editor/WorldBuilder.cs` (`BuildPaintArena`: 새 머티리얼 연결, 로비 규칙 안내판에 롤러 문구가 있으면 대걸레로)
- 새로 만들 파일:
  - `Assets/_Project/Art/Shaders/TrajectoryDot.shader` (`JobExperience/TrajectoryDot`)
- 건드리면 안 되는 것: `.unity`/`.prefab`/`.meta`(Build가 만드는 에셋은 괜찮음), `Packages/`, 공유 패키지, `TurfManager`의 칸 계산·네트워크, `AvatarHitboxes`, `PaintPlayerState`의 HP·잉크·다운 규칙, 다른 무기(슈터·개틀링)의 동작.

## 재사용할 기존 코드
- `PaintWeapons.Get`, `PelletDirection`, `BuildModel`/`Part` — 모양·수치.
- `PlayerPaintGun`의 차저 코드(`_charge`, 충전 구슬 `_extra`, 조준선 `_aimLine`/`UpdateAimLine`) — 레일건으로 이어 쓴다.
- `PaintSfx`의 기존 소리 합성 방식, `PlayerLocomotion`의 이동·비네트.
- `PaintBallistics.PositionAt`, `RaycastWorldOrBody`, `WorldMask`, `IsBody` — 경로·판정.
- `PlayerPaintGun.FireLocal`, `FireRpc`, `ShotRpc`, `HitRpc`, `ServerApplyHit`, `IsValidTarget`, `Trace`, `Vibrate`, `ServerPaintPath`, `_rollerHitTimes`(이름만 `_meleeHitTimes`로).
- `PaintArena.SpawnProjectile`, `CutProjectile`, `StepProjectile`, `_ballMaterials`, 공 풀 — 공 표시.
- `TurfManager.ServerPaint(point, normal, radius, color, delay)` — 바닥 칠하기.
- `AvatarHitboxes.Mask`, `Owns`, `IndexOf`, `NearestPart` — 근접 판정.
- `WorldBuilder.GetOrCreateShaderMaterial(name, shader)` — 새 머티리얼 (`_footprintMaterial` 연결과 같은 방식).

## 설계

### 칠하는 범위 (무기 특성)
| 무기 | 칠하는 모양 | 반지름 (m) |
|---|---|---|
| 슈터 | 맞은 곳 원 | 1.0 (그대로) |
| 개틀링 | 맞은 곳 작은 원 | 0.4 (그대로) |
| 호스 | 이어진 띠 (방울마다 작은 원) | 0.35 |
| 레일건 | 끝점 큰 원 + 지나간 길 굵은 줄 | 끝점 `Lerp(0.8, 1.6, charge)`, 길 `Lerp(0.35, 0.7, charge)` 0.8 m 간격 |
| 대걸레 | 휘두른 호 아래 + 끝에 뿌린 3방울 / 닦은 길 | 호 0.7, 방울 0.5, 닦기 0.6 (0.3 m마다) |
| 물감 폭탄 | 큰 원 | 2.0 (그대로) |

### `PaintWeapons`
- `PaintWeaponType.Roller` → `Mop` (값 4 그대로, 동기화 바이트 호환).
- `PaintWeaponType.Charger` → `Railgun` (값 3 그대로). `ChargeTime`, `MinCharge`, `ChargerPathStep`, `ChargerPathRadius`, `ChargerDamage` 삭제 → 아래 `Rail*`로.
- `PaintWeaponSpec`에 `public bool Pierce;` 추가 (레일건 true).
- 롤러 상수(`RollerTapTime`, `RollerStep`, `RollerRadius`, `RollerInk`, `RollerDamage`, `RollerHitRange`, `RollerReach`), `RollerPoint`, `BuildRoller` 삭제 (닦기 상수는 아래 대걸레 절).
- 새 상수:
  ```csharp
  public const float RailChargeTime = 2f;             // 가득 모으는 시간
  public const float RailMinCharge = 0.35f;           // 이보다 덜 모으고 놓으면 안 나간다 (잉크도 안 듦)
  public const float RailMinRange = 20f, RailMaxRange = 40f;
  public const int RailMinDamage = 45, RailMaxDamage = 120; // 가득 모으면 한 방
  public const float RailPathStep = 0.8f;
  public const float RailChargingMoveScale = 0.5f;    // 모으는 동안 걷기 속도
  public const float RailRecoilPush = 0.7f;           // 쏜 사람이 뒤로 밀리는 거리 (m, 0.15초)
  public const float MopLength = 1.2f;                // 손 → 걸레 머리
  public const float MopHitRadius = 0.3f;
  public const float MopSwingSpeed = 2.5f;            // 걸레 머리 속도가 이보다 빠르면 휘두르는 중 (m/s)
  public const float MopSwingEndSpeed = 1.5f;
  public const float MopSegmentInterval = 0.05f;      // 휘두르는 동안 서버로 보내는 간격
  public const int MopMaxSegments = 8;                // 한 번 휘두를 때 최대 구간 수
  public const float MopSwingCooldown = 0.4f;
  public const float MopSegmentInk = 1.5f;
  public const int MopDamage = 50;
  public const float MopPaintRadius = 0.7f;
  public const float MopFlingMinTravel = 0.6f;         // 이만큼 휘두르면 끝에 3방울을 뿌린다
  public const float BombPreviewStep = 0.05f;          // 궤적 점 간격 (초)
  public const int BombPreviewDots = 14;
  public const float BombPreviewShown = 0.55f;         // 경로 앞쪽 55%만 보인다
  ```
- 수치 변경:
  - 호스: `Speed 15, Gravity 7, Spread 2, PaintRadius 0.35, BallRadius 0.035` (데미지·간격·잉크 그대로). 설명 "물줄기를\n쭉 뿌린다".
  - 레일건(인덱스 3): `Name "레일건"`, 설명 "2초 모아 쏘는\n강력한 관통 빔", Controls "마우스 왼쪽 누르고 2초 모으기 → 놓기", `Interval 1.5, Speed 150, Gravity 0, MaxFlight 40/150, Damage 120, Ink 18, Pierce true, BallRadius 0.1`. 실제 비행 시간은 `RailRange(charge) / Speed`. 쏜 뒤 `Interval` 동안은 모으기도 시작하지 않는다(식는 중).
  - 대걸레(인덱스 4): `Name "대걸레"`, 설명 "휘둘러서 때리기\n바닥에 대면 닦기", Controls "마우스 왼쪽 짧게: 휘두르기 / 누르고 걷기: 닦기", `Speed 9, Gravity 9, MaxFlight 1.0, PaintRadius 0.5, Damage 15, Ink 0, Pellets 3, FanAngle 40, BallRadius 0.06` (이 Spec은 끝에 뿌리는 3방울용. 뿌리기 잉크는 구간 잉크에 포함되어 0).
  - 폭탄: 설명 "누르면 궤적 보기\n놓으면 던지기", Controls "마우스 왼쪽 누르기: 조준 → 놓기: 던지기".
- 새 함수:
  ```csharp
  public static float RailRange(float charge) => Mathf.Lerp(RailMinRange, RailMaxRange, Mathf.Clamp01(charge));
  public static int RailDamage(float charge) => Mathf.RoundToInt(Mathf.Lerp(RailMinDamage, RailMaxDamage, Mathf.Clamp01(charge)));
  public static float RailEndRadius(float charge) => Mathf.Lerp(0.8f, 1.6f, Mathf.Clamp01(charge));
  public static float RailPathRadius(float charge) => Mathf.Lerp(0.35f, 0.7f, Mathf.Clamp01(charge));
  public static GameObject BuildRailgun(Material color, Material dark, out Transform muzzle, out Transform orb, out Transform[] coils);
  // 몸통 0.42 m(dark) + 위아래 평행 레일 2개(color, 간격 0.05) + 레일을 감싼 코일 고리 3개(얇은 원통, dark) + 레일 사이 충전 구슬(orb) + 개머리
  // BuildModel(Railgun)은 이것을 쓰고 extra = orb. coils는 PlayerPaintGun이 따로 받는다.
  public static GameObject BuildMop(Material color, Material dark, out Transform head); // 손잡이 원점, +z로 MopLength 막대(dark) + 끝에 걸레(color 납작 상자 1 + 가는 술 6개, 아래로 처짐). head = 걸레 가운데
  ```
  `BuildModel(Mop)`는 `BuildMop`을 쓰고 `muzzle` = head, `extra` = null.

### `PaintBallistics`
- 관통 직선 판정 추가:
  ```csharp
  /// 직선 origin→direction*maxDistance: 처음 닿는 월드 면까지의 거리(없으면 maxDistance)와, 그 앞의 몸 판정 콜라이더들(사람마다 가장 가까운 것 하나, 가까운 순)
  public static float TracePierce(Vector3 origin, Vector3 direction, float maxDistance, AvatarHitboxes ignore,
      List<RaycastHit> bodies, out RaycastHit worldHit, out bool hasWorldHit)
  ```
  `Physics.RaycastNonAlloc`(버퍼 32)로 월드·몸을 한 번에 받고, `CharacterController`와 `ignore.Owns`는 건너뛴다. 사람 구분은 `collider.GetComponentInParent<AvatarHitboxes>()`.

### 레일건 (느림 · 강력 · 관통 · 화려 · 큰 반동)
- **모으기 (소유자)**: 누르고 있으면 `_charge += dt / RailChargeTime` (쏜 뒤 `Interval` 1.5초 안에는 시작 안 함). 놓을 때 `_charge >= RailMinCharge`이고 잉크가 있으면 `FireLocal(arena, spec, _charge)`, 아니면 그냥 꺼진다(잉크 안 듦). 가득 찬 채로 계속 누르고 있어도 된다.
  - 모으는 동안 `PlayerLocomotion.Local.MoveSpeedScale = RailChargingMoveScale` (다른 때 1). `PlayerLocomotion`에 `public float MoveSpeedScale { get; set; } = 1f;`를 걷기 속도에 곱하는 것만 추가.
- **모으는 모습 (모든 기기)**: `PlayerPaintGun`에 `NetworkVariable<byte> _railCharge`(0~20, **소유자 쓰기**, 값이 바뀔 때만 씀). 원격 기기는 이 값으로 그린다(소유자는 `_charge` 그대로).
  - 코일 3개: 충전이 1/3, 2/3, 3/3을 넘을 때마다 하나씩 색 머티리얼로 바뀌고(넘을 때 소유자 진동 0.3/0.05초), 레일 축으로 회전 — 속도 `Lerp(90, 1080, charge)` °/s.
  - 충전 구슬: 크기 `0.02 + 0.06 × charge`. 가득 차면 12 Hz로 맥박(±15%) + 구슬 둘레에 작은 불꽃 6개(3 cm 큐브, 색 머티리얼, 매 프레임 구슬 둘레 4~8 cm 무작위 위치).
  - 조준선: 소유자는 모으는 동안 항상(기존 차저 조준선, 길이 `RailRange(charge)`). **다른 사람에게는 충전 60% 이상일 때만** 가는 조준선이 보인다 → 노려지는 사람이 피할 수 있다.
  - 소리: `PaintSfx`에 `RailCharge`(2초 동안 음높이가 오르는 웅 소리, 가득 차면 높은 음 유지 반복), `RailFire`(짧은 찢어지는 소리 + 낮은 쿵) 2종을 기존 합성 방식으로 추가. 모으는 소리는 총구 3D, 모든 기기, 쏘거나 취소하면 멈춘다.
- **판정 (서버 `FireRpc` 레일건 분기)**:
  1. `charge >= RailMinCharge` 검증(덜 모은 건 무시). 연사 검증은 기존 `Interval × 0.6`.
  2. `TracePierce(origin, dir, RailRange(charge), _hitboxes, bodies, out worldHit, out hasWorld)`.
  3. `bodies`마다 `ServerHitBody(..., RailDamage(charge), flightTime = distance / Speed, shotId, NoPellet)` — 공이 잘리지 않는다.
  4. 월드에 닿았고 `PaintableSurface`면 `ServerPaint(worldHit.point, normal, RailEndRadius(charge), ...)`.
  5. `ServerPaintPath(origin, velocity, endTime, RailPathRadius(charge))` (반지름 인자 추가, 간격 `RailPathStep`).
  6. `BeamRpc(origin, endPoint, charge)` (`SendTo.Everyone`).
- **쏜 모습 (모든 기기, `PaintArena.ShowRailBeam(from, to, color, charge)`)**:
  - 흰 심 빔(굵기 0.03) + 색 외피 빔(굵기 `Lerp(0.06, 0.14, charge)`): 0.6초 동안 굵기 0으로 줄어든다 (외피가 심보다 천천히).
  - 나선: 빔을 따라 작은 구 30개가 반지름 0.12 m 나선으로 놓이고, 빔 축으로 돌며 0.5초 동안 작아진다.
  - 총구 섬광: 구 0.25 m → 0 (0.15초). 끝점: 기존 `ShowBurst(끝점, normal, color, RailEndRadius(charge), 비행시간)`.
  - 흰 머티리얼은 `PaintArena`가 공 머티리얼 만드는 방식(`CreateColored`)으로 흰색 하나 더 만든다. 빔 4개 동시분 풀(빔 큐브 8 + 나선 구 120 + 섬광 4), 충돌 없음, 그림자 끔.
  - 공 자체(`SpawnProjectile`, `pierce = true`, `maxFlight = RailRange(charge)/Speed`)는 그대로 날려 끝점 자국 타이밍에 쓴다.
- **반동**:
  - 총 모양(모든 기기, 쏜 순간 `ShotRpc`/로컬): 총이 손 기준 뒤로 0.15 m + 위로 30° 튀었다가 0.4초에 돌아온다 (ease-out). VR은 손을 못 움직이니 모델만 튄다.
  - 소유자 진동: 주로 쓰는 손 1.0 / 0.3초, 다른 손 0.5 / 0.2초.
  - 몸 밀림(소유자): `PlayerLocomotion.Push(Vector3 displacement, float duration)` 추가 — 조준 반대 수평 방향으로 `RailRecoilPush` m를 0.15초에 나눠 `CharacterController.Move`로 옮긴다(벽은 막힘). 밀리는 동안 기존 멀미 방지 비네트가 켜지게 이동으로 취급.
  - 데스크톱만: 시선이 위로 5° 튀었다 0.35초에 돌아온다. **VR에서는 카메라를 돌리지 않는다**(멀미).
- `ShotRpc(origin, direction, shotId)`에 `float charge` 인자 추가 → 다른 기기도 같은 사거리·빔 굵기·반동.
- `PaintArena`:
  - `Projectile`에 `bool Pierce`. `SpawnProjectile(..., float maxFlight = -1f, bool pierce = false)` (음수면 `spec.MaxFlight`).
  - `StepProjectile`: `Pierce`면 `Physics.Raycast(from, to-from, ..., PaintBallistics.WorldMask)`로 월드만 본다(몸은 통과).
- HUD·데스크톱 OnGUI: "충전 N%" 그대로, 식는 중이면 "식는 중".

### 호스 (물줄기)
- 네트워크·서버 판정은 지금 그대로(초당 12방울 `FireRpc`/`ShotRpc`). 겉모습만 바꾼다.
- `PaintArena`에 `public int CollectStream(ulong shooter, ushort fromShotId, List<Vector3> points)`: 그 사람의 살아 있는 호스 공 위치를 최근 것(총구 쪽)부터 넣는다. 끊긴 공(`Cut`/끝남)이나 샷 번호가 2 넘게 건너뛴 곳에서 멈춘다. 최대 16개.
- 호스 공(`Projectile`에 `bool Stream`)은 공 렌더러를 끈다 (공 대신 줄로 그린다). 닿을 때 자국·소리는 그대로.
- `PlayerPaintGun`(모든 기기): 호스를 들고 있으면 `LineRenderer` 하나(`_stream`, `BuildGun`에서 만들고 `DestroyGun`에서 지움, 공 머티리얼, `alignment = View`, 그림자 끔). 매 프레임: 마지막 발사가 0.12초 안이면 첫 점 = 총구, 이어서 `CollectStream` 점들. 점이 2개 미만이면 끈다. 굵기 커브 총구 0.03 → 끝 0.07.
- 소유자 진동: 누르고 있는 동안 약하게 계속 (`Vibrate(0.15f, 0.1f)`를 발사마다).

### 대걸레 (근접)
- 소유자 입력 (`UpdateOwnerInput`의 `Mop` 분기, `UpdateMop`):
  - 걸레 머리 위치 = `_muzzle.position`(손에 붙은 모델 끝). 매 프레임 속도 = 이동거리 / dt.
  - VR: 트리거를 누른 채 머리 속도 ≥ `MopSwingSpeed`이고 쿨다운이 지났으면 휘두르기 시작 (닦는 중이었어도 휘두르기로 바뀜). 데스크톱: `MopTapTime` 안에 떼면 0.3초 동안 손 위치를 눈 앞에서 오른쪽 60° → 왼쪽 −60°(반지름 0.5 m, 눈 아래 0.35 m)로 옮기는 자동 휘두르기 (그동안 `_gun` 위치·회전을 코드로 정함, 걸레가 앞을 쓸도록 yaw를 따라 돌림).
  - 휘두르는 동안 `MopSegmentInterval`마다 직전 머리 위치 → 지금 위치를 `SwingRpc(from, to)`로 보낸다 (최대 `MopMaxSegments`). VR은 속도 < `MopSwingEndSpeed`가 0.1초 이어지거나 트리거를 놓으면 끝, 데스크톱은 0.3초 뒤 끝.
  - 끝날 때 휘두른 총 거리 ≥ `MopFlingMinTravel`이면 걸레 머리에서 휘두른 방향(수평) + 위 0.25로 3방울 뿌리기: 기존 `FireLocal(arena, spec, 0f, origin, direction)` 재사용 (Spec Pellets 3).
  - 진동: 구간마다 `Vibrate(0.35f, 0.05f)`, 맞히면 기존 `HitRpc` 진동.
- 서버 `SwingRpc(Vector3 from, Vector3 to)`:
  - 검증: `ServerCanAct`, `Weapon == Mop`, 직전 구간과 0.03초 이상, `from`/`to`가 머리에서 2.4 m 안, `|to - from| ≤ 1.5`, `ServerTrySpendInk(MopSegmentInk)`.
  - 판정: `Physics.OverlapCapsuleNonAlloc(from, to, MopHitRadius, buffer, AvatarHitboxes.Mask)` → 자기 몸 제외, 사람마다 하나. `IsValidTarget` + `_meleeHitTimes`로 같은 사람 0.5초에 한 번. 맞은 점 = `collider.ClosestPoint(to)`, 법선 = `(to - point)` 방향. `ServerApplyHit(target, part, point, normal, MopDamage, 0f, 0, NoPellet)`.
  - 칠하기: `to`에서 아래로 2.5 m 레이 → `PaintableSurface`면 `ServerPaint(hit.point, hit.normal, MopPaintRadius, color, 0f)`.
  - `SwipeRpc(from, to)` (`SendTo.NotOwner`) → `PaintArena.ShowSwipe` (휘두른 자리에 납작한 띠가 0.2초 동안 옅어짐, 풀 8개, 공 머티리얼 + 스케일 줄이기). 원격 데스크톱 사용자는 걸레가 움직이지 않으므로 이 띠로 휘두른 걸 본다.
- **바닥 닦기** (두 번째 기능, 기존 롤러 칠하기를 옮긴 것):
  - VR: 트리거를 누른 채 휘두르지 않고(속도 < `MopSwingSpeed`) 걸레 머리가 바닥에서 `MopWipeHeight`(0.35 m) 안이면 닦는 중. 머리가 `MopWipeStep`(0.3 m) 움직일 때마다 `WipeRpc(groundPoint)` (groundPoint = 머리 아래 바닥 레이 지점). 앉아 있어도 손을 내려 1.2 m 걸레를 바닥에 대면 닿는다.
  - 데스크톱: 누른 지 `MopTapTime`(0.25초)이 지나면 닦기 — 걸레 머리를 발 앞 0.9 m 바닥에 대고(손에서 그 점을 향하게 `_gun` 회전) 걸으면 칠한다. 0.25초 안에 떼면 휘두르기.
  - 진동 `Vibrate(0.25f, 0.04f)` 구간마다. 닦는 중에는 걸레 머리 아래에 작은 물감 고임(기존 `AddWorldSplat` 쓰지 말고 칠하기 결과로 충분).
  - 서버 `WipeRpc(Vector3 point)` = 기존 `RollRpc` 로직 재사용: `Weapon == Mop`, 0.05초 간격, `point`가 머리에서 2.4 m 안이고 발 높이 ±1.2 m, `ServerTrySpendInk(MopWipeInk)`, 아래 `PaintableSurface`면 `ServerPaint(..., MopWipeRadius, ...)`. 발이 `MopWipeHitRange` 안인 사람에게 `MopWipeDamage`(같은 사람 0.5초에 한 번, `_meleeHitTimes` 공유).
  - 상수 추가: `MopWipeHeight 0.35f, MopWipeStep 0.3f, MopTapTime 0.25f, MopWipeInk 0.7f, MopWipeRadius 0.6f, MopWipeDamage 25, MopWipeHitRange 0.7f`.
- 걸레 모양: 손에 붙은 모델(`BuildModel(Mop)`)만. 바닥 롤러·막대 늘리기(`_roller`, `_rollerHead`, `_rollerPole`, `UpdateRollerVisual`, `BuildRoller`, `RollerPoint`) 삭제. `RollRpc`는 `WipeRpc`로, `RollerGroundPoint`는 데스크톱 닦기 지점 계산용으로 이름만 바꿔 남긴다.
- `PaintWeaponPanel`: 대걸레는 다른 무기처럼 `BuildModel` + 스케일 0.45, 막대가 위를 향하게 돌린다 (롤러 특례 삭제).

### 물감 폭탄 (궤적 표시)
- 입력: 누르는 동안 조준, 놓을 때 잉크가 있고 `ready`면 던진다 (`FireLocal(arena, spec, 0f)`). 누른 채로 아레나를 나가거나 다운되면 취소.
- 조준 중(소유자만) 궤적 점:
  - 방향은 `FireLocal`과 같은 계산(데스크톱 눈앞 + 위 0.3, VR 총구 앞)으로 `ThrowDirection()` 하나로 뽑아 둘이 같이 쓴다.
  - `PositionAt`으로 `BombPreviewStep`마다 점을 찍으며 `RaycastWorldOrBody`로 닿는 곳까지(없으면 `MaxFlight`) 경로 길이를 구한다. 그 길이의 앞쪽 `BombPreviewShown`(55%)까지만 점을 놓는다 (최대 `BombPreviewDots`). 떨어질 곳 표시는 하지 않는다.
  - i번째 점(0 = 손): 알파 `Lerp(0.9, 0, i / (shownCount))`, 크기 `Lerp(0.05, 0.025, 같은 비율)`.
  - 점 = 쿼드 14개 풀 (`PlayerPaintGun` 소유자, 카메라를 바라봄), 머티리얼 `PaintArena.TrajectoryDotMaterial` + `MaterialPropertyBlock`으로 `_BaseColor`(내 색, 알파).
- `TrajectoryDot.shader`: URP Unlit, Transparent 큐, `Blend SrcAlpha OneMinusSrcAlpha`, `ZWrite Off`, `Cull Off`, 텍스처 없이 UV 원형 부드러운 가장자리(`smoothstep`), `_BaseColor` 프로퍼티. 싱글 패스 인스턴싱(스테레오) 매크로 포함 — `PaintFootprint.shader`와 같은 구조.
- `PaintArena`에 `[SerializeField] private Material _trajectoryDotMaterial;` + `public Material TrajectoryDotMaterial => _trajectoryDotMaterial;`. `WorldBuilder.BuildPaintArena`에서 `GetOrCreateShaderMaterial("Paint_TrajectoryDot", "JobExperience/TrajectoryDot")`로 연결.

### 네트워크 메시지 정리
| RPC | 방향 | 변경 |
|---|---|---|
| `FireRpc` | 소유자→서버 | 레일건 관통 분기 |
| `_railCharge`(byte 0~20) | 소유자 쓰기 | 새로 (원격 충전 모습·조준선·소리) |
| `ShotRpc` | 서버→NotOwner | `charge` 인자 추가 |
| `BeamRpc(origin, end, charge)` | 서버→Everyone | 새로 |
| `SwingRpc(from, to)` | 소유자→서버 | 새로 (최대 초당 20, 한 번 휘두를 때 8개) |
| `SwipeRpc(from, to)` | 서버→NotOwner | 새로 |
| `RollRpc` → `WipeRpc(point)` | 소유자→서버 | 이름·검증 변경 (닦기) |

### Claude Code가 할 에디터 작업 (Codex는 하지 않음)
- `WorldBuilder.Build(false)`로 다시 만들어 `Paint_TrajectoryDot` 머티리얼 연결 확인.
- 새 셰이더가 Quest 빌드에 들어가는지 확인 (머티리얼이 씬에서 참조되므로 자동 포함).

## 완료 조건
- [ ] 컴파일 오류 없음, `Roller`/`롤러` 참조 없음 (`grep`).
- [ ] 호스: 누르고 있으면 총구에서 이어진 물줄기 줄이 보이고, 다른 기기에서도 보인다. 바닥에 이어진 띠로 칠해진다.
- [ ] 레일건: 가득 모으는 데 2초, 그동안 걷기 절반. 35% 미만에서 놓으면 안 나가고 잉크도 안 든다. 사거리 20~40 m, 데미지 45~120(가득이면 한 방). 일렬로 선 두 사람이 모두 맞고 벽에서는 멈춘다. 지나간 바닥에 굵은 줄.
- [ ] 레일건 모습: 코일 3개가 차례로 빛나며 빨라지고, 가득 차면 구슬 맥박·불꽃. 다른 기기에서도 보이고, 60% 이상이면 다른 사람에게 조준선이 보인다. 쏘면 흰 심 + 색 외피 + 나선 빔이 0.6초 남고 끝에서 터진다. 모으는 소리·쏘는 소리.
- [ ] 레일건 반동: 총이 튀었다 돌아오고(원격도), 쏜 사람이 0.7 m 뒤로 밀리며(벽 통과 안 함) 강한 진동. VR 카메라는 돌지 않는다. 쏜 뒤 1.5초 식는 중.
- [ ] 대걸레: VR에서 트리거 누른 채 휘두르면 1.2 m 안 사람이 50 데미지(같은 사람 0.5초에 한 번), 휘두른 자리 바닥이 칠해지고 끝에 3방울이 날아간다. 데스크톱 짧은 클릭으로 자동 휘두르기. 공중에서 가만히 트리거만 누르면 아무 일 없다.
- [ ] 대걸레 닦기: VR에서 트리거 누른 채 걸레를 바닥에 대고 움직이면 지나간 바닥이 칠해지고 발이 닿은 사람이 25 데미지. 데스크톱은 길게 누르고 걷기.
- [ ] 폭탄: 누르는 동안 손에서 앞쪽 55%까지 점선, 멀수록 옅고 작다. 놓으면 그 궤적대로 날아간다.
- [ ] 무기 판에 대걸레 모양·설명이 보인다.
- [ ] 슈터·개틀링 동작은 바뀌지 않았다.

## Claude Code가 할 확인
- 콘솔 오류 없음. Host + 데스크톱 클라이언트 1개로 각 무기를 쏘고 서로 맞혀 본다 (관통은 디버그 순간이동으로 두 클라이언트를 일렬로).
- 원격 기기에서 호스 줄·레일건 충전·빔·대걸레 띠가 보이는지.
- Meta XR Simulator에서 레일건 밀림이 멀미 없이 느껴지는지 (`RailRecoilPush` 조정), 빔 4개 동시 때 프레임.
- Meta XR Simulator에서 대걸레 휘두르기 속도 판정이 너무 빡빡하거나 헐겁지 않은지 (`MopSwingSpeed` 조정).
- F2 성능 줄로 호스 여러 명 동시 사용 시 프레임 확인.

---

## 재작업 1 (2026-10-30, 사용자 플레이 피드백)

위 본문은 이미 구현·검토됐다. **이 절만 구현한다.** 범위·금지 사항은 본문과 같고, 아래 파일이 더해진다:
- 새 파일: `Assets/_Project/Art/Shaders/PaintStream.shader` (`JobExperience/PaintStream`)
- `Assets/Editor/WorldBuilder.cs`: `BuildPaintArena`에 `_streamMaterial` 연결 한 줄 (`_trajectoryDotMaterial` 바로 아래, `GetOrCreateShaderMaterial("Paint_Stream", "JobExperience/PaintStream")`).

### R1. 레일건: 사거리 끝에서는 작게 터지고 사라진다
지금은 벽에 안 닿아도 사거리 끝 허공에서 `ShowBurst(…, RailEndRadius(charge))`(최대 지름 약 2.9 m)가 터져서, 물감이 데미지 사거리보다 멀리 가는 것처럼 보인다.
- `BeamRpc(Vector3 origin, Vector3 end, Vector3 normal, float charge, bool hitWorld)`로 바꾼다. 서버 `FireRpc` 레일건 분기가 `hasWorld`·`worldHit.normal`을 넘긴다. 클라이언트에서 `TracePierce`를 다시 부르는 코드는 지운다.
- `hitWorld`면 지금처럼 `ShowBurst(end, normal, color, RailEndRadius(charge), 비행시간)`.
- 아니면 `PaintArena.ShowFizzle(end, color, delay)`: 끝점에서 반지름 0.25 m짜리 작은 덩어리가 0.12초 커졌다가 0.1초에 사라지고(`BurstLater`와 같은 공 풀·머티리얼, 납작하게 하지 말고 구), 물방울 6개가 사방으로 살짝 흩어지며 떨어진다(R3의 물방울 파티클 `EmitDroplets` 재사용, 속도 1.5 m/s, 수명 0.35초). 소리는 Splat 0.15 볼륨. 바닥 칠하기 없음(서버도 지금처럼 월드에 닿았을 때만 끝점 칠하기).
- 빔(`ShowRailBeam`)·관통 공은 그대로 `end`에서 끝난다.

### R2. 대걸레 기본 공격: 한 번 빠르게, 연타해도 반복 안 됨
- 상수 변경/추가 (`PaintWeapons`):
  ```csharp
  public const float MopDesktopSwingTime = 0.15f;  // 데스크톱 자동 휘두르기 (지금 0.3)
  public const float MopSwingMaxTime = 0.25f;      // VR 한 번 휘두르기 최대 시간
  public const int MopMaxSegments = 5;             // 지금 8
  public const float MopSwingCooldown = 0.45f;     // 휘두르기 끝난 뒤 다음 휘두르기까지
  ```
- **데스크톱**: 누르는 순간(`pressedNow`) 바로 휘두르기 시작(지금은 뗄 때 시작해서 탭 판정 0.25초 + 휘두르기 0.3초가 걸림). 0.15초 동안 오른쪽 60° → 왼쪽 −60°. 휘두르기가 끝난 뒤에도 계속 누르고 있고 누른 지 `MopTapTime`이 지났으면 닦기로 넘어간다. 떼었다 누르는 것과 상관없이 쿨다운 중의 누름은 **무시하고 쌓아 두지 않는다**.
- **VR**: 트리거를 누른 채 머리 속도 ≥ `MopSwingSpeed`면 시작(그대로). 끝 = 속도 < `MopSwingEndSpeed` 0.1초, 트리거 놓음, `MopSwingMaxTime` 지남, 구간 `MopMaxSegments` 중 먼저. **트리거 한 번 누름에 휘두르기 한 번**: 휘두른 뒤 다시 휘두르려면 트리거를 놓았다 다시 눌러야 한다(누른 채 계속 흔들어도 반복되지 않음). 누른 채 걸레를 바닥에 대면 닦기는 된다.
- **한 번 휘두르기에 같은 사람은 한 번만 맞는다**: `SwingRpc(Vector3 from, Vector3 to, byte swingId)`. 소유자는 휘두를 때마다 `swingId++`. 서버는 `swingId`가 바뀌면 새 휘두르기로 보고 구간 수·거리·맞은 사람 집합(`HashSet<ulong> _swingTargets`)을 비운다. 새 `swingId`는 직전 휘두르기 시작에서 `MopSwingCooldown × 0.6` 지나야 인정(아니면 그 구간 무시). 같은 `swingId`의 구간은 `MopMaxSegments`까지. 맞은 사람은 `_swingTargets`로 막는다 (닦기의 `_meleeHitTimes` 0.5초 규칙은 닦기에만 남긴다). 지금 시간 간격(0.15초)으로 휘두르기를 나누는 코드는 지운다.
- 끝 3방울 뿌리기(`FireRpc` 대걸레 검증)는 "그 `swingId`에서 아직 안 뿌렸고 거리 ≥ `MopFlingMinTravel`"로 바꾼다.

### R3. 호스 물줄기 품질
지금: 불투명 공 머티리얼 `LineRenderer`가 공 위치(최대 16개)를 꺾은선으로 잇는다 → 각지고 밋밋하다.
- **곡선 다듬기**: `CollectStream`으로 받은 점(총구 포함)을 Catmull-Rom으로 구간마다 3등분해 이은 점을 `LineRenderer`에 넣는다(최대 48점, 리스트 재사용, 할당 없음). 끝 두 점은 양끝 반복으로 처리.
- **셰이더 `JobExperience/PaintStream`** (URP, 텍스처 없음, `TrajectoryDot.shader`와 같은 SPI 매크로 구조, Transparent 큐, `Blend SrcAlpha OneMinusSrcAlpha`, `ZWrite Off`, `Cull Off`):
  - 색 = 정점 색(LineRenderer 색) × `_BaseColor`(흰색 기본). 플레이어마다 머티리얼을 만들지 않고 `LineRenderer.startColor/endColor`에 팔레트 색을 넣는다(공유 머티리얼 하나).
  - UV.y(가로)로 원통처럼 보이게: `n = sqrt(1 - (2v-1)²)`로 가운데 밝고 가장자리 어둡게(×0.65), 가장자리 알파 부드럽게(`smoothstep(0, 0.25, n)`), 가운데에서 살짝 위(v 0.35) 흰 하이라이트 줄 1개(폭 0.08, 세기 0.5).
  - UV.x(길이, `textureMode = Tile`, `textureScale.x = 4` → 1 m에 4번)로 흐르는 물결: 값 노이즈(해시 기반 1D) 2겹을 `_Time.y × _FlowSpeed(6)`로 흘려 밝기 ±12%·두께(가장자리 알파 경계) ±15% 흔들림.
  - 끝쪽이 끊어지며 흩어지게: 정점 알파(LineRenderer 색 끝 알파 0.35)를 그대로 쓰고, 정점 알파 < 0.7인 구간에서는 노이즈로 알파를 깎아 군데군데 끊긴 모양.
- **굵기**: `widthCurve` 총구 0.03 → 30% 지점 0.055 → 끝 0.075.
- **물방울 파티클** (`PaintArena`, 화면 있는 기기만, 공유 1개): `ParticleSystem` 하나를 코드로 만든다 — `renderMode = Mesh`(구 메시), 머티리얼 = `_ballMaterial` 사본 1개(흰색, 정점 색 사용 안 되면 `startColor`로 색), 시뮬레이션 공간 World, 중력 1, `maxParticles 160`, 자동 방출 0, 충돌 없음, 그림자 끔. `public void EmitDroplets(Vector3 point, Vector3 velocity, float spread, int count, int color, float size, float life)`가 `ParticleSystem.Emit(EmitParams, 1)`로 하나씩 뿌린다(속도 = velocity + `Random.insideUnitSphere × spread`).
  - 물줄기 따라 떨어지는 방울: 호스를 쏘고 있는 동안(`UpdateStream`이 줄을 그리는 프레임) 초당 18개, 줄 위 무작위 지점(뒤쪽 절반 가중)에서 그 지점의 진행 방향 속도 × 0.6, spread 0.6, 크기 0.015~0.03, 수명 0.4초. 소유자·원격 모두(화면 있는 기기).
  - 닿는 곳 튀김: `StepProjectile`에서 `Stream` 공이 무언가에 닿으면(자국을 남기든 아니든) 법선 방향 2 m/s + spread 1.2로 4방울, 크기 0.02~0.035, 수명 0.3초.
  - 호스 공 하나가 닿을 때마다 내는 `Splat` 소리는 그대로(이미 0.05초 제한 있음).
- 머티리얼: `PaintArena`에 `[SerializeField] private Material _streamMaterial;` + `public Material StreamMaterial => _streamMaterial;`. `BuildGun`에서 `_stream.sharedMaterial = arena.StreamMaterial`(null이면 지금처럼 공 머티리얼).

### R4. 맞았을 때 화면 물감: 곳곳에, 머리는 가운데
지금은 `ShowHitOverlay`가 0.3 m 앞 판을 가운데에서 0.05~0.11 m만 비켜 놓아 늘 화면 가운데에 몰린다.
- `ShowHitOverlay(Transform eye, int colorIndex, bool head)`로 바꾸고 `HitRpc`(내가 맞았을 때)에서 `head = part == HeadPart`로 넘긴다. `PlayerPaintGun`에 `private const byte HeadPart = 0; // AvatarHitboxes가 Head를 첫 번째로 만든다`.
- 위치는 화면 비율로 정한다: 거리 `z = 0.3 - order × 0.004`, 화면 반높이 `h = tan(fov/2) × z`, 반너비 `w = h × aspect` (`Camera` = eye의 카메라, 없으면 fov 90·aspect 1).
  - **머리**: 가운데 `(±0.08w, ±0.08h)`, 크기 `0.9h~1.1h` (판 한 변 길이).
  - **몸**: 화면 가장자리 고리 아무 데나 — 각도 무작위, 반경 비율 0.45~0.85 (x = cos × r × w, y = sin × r × h), 위쪽 절반에 60% 확률(흘러내리는 게 보이게). 크기 `0.45h~0.65h`. 직전 2개와 각도가 50° 안이면 한 번 다시 뽑는다(겹쳐 쌓이지 않게).
- 셰이더(`ScreenPaintSplat`)·지속 시간·최대 8장·흘러내림은 그대로.

### 재작업 완료 조건
- [ ] 컴파일 오류 없음.
- [ ] 레일건을 허공에 쏘면 사거리 끝에서 작은 덩어리 + 방울만 보이고 사라진다. 벽에 맞으면 지금처럼 크게 터진다.
- [ ] 데스크톱 대걸레: 클릭하는 순간 0.15초에 한 번 휘두른다. 연타해도 0.6초(0.15 + 0.45)에 한 번보다 자주 휘두르지 않고, 눌러 둔 클릭이 나중에 나가지 않는다. 길게 누르면 휘두른 뒤 닦기.
- [ ] VR 대걸레: 트리거 누른 채 계속 흔들어도 한 번만 휘두른다. 한 번 휘두르기에 같은 사람 데미지 한 번(50).
- [ ] 호스: 부드러운 곡선 물줄기, 흐르는 물결·하이라이트, 끝이 끊기며 흩어짐, 떨어지는 방울과 닿는 곳 튀김이 소유자·원격에서 보인다.
- [ ] 몸에 맞으면 화면 가장자리 여기저기에 물감, 머리에 맞으면 가운데 크게.
