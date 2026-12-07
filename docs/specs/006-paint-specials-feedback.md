# 006 — 물감 아레나: 무기별 필살기 · 내 색 위 잉크 회복 · 데미지 숫자 · 폭탄 튕김

상태: 검토 완료

**005(무기 고도화)가 구현된 뒤에 한다** — 레일건(`Railgun`, `RailChargeTime`), 폭탄 조준(`ThrowDirection`), 대걸레(`Mop`)를 쓴다.

## 목표
- 바닥을 칠하면 **필살기 게이지**가 차고, 가득 차면 무기마다 다른 필살기를 쓴다 (VR 주로 쓰는 손 A/X, 데스크톱 G).
- **내 색 바닥 위에 서 있으면 잉크가 2배 빨리 찬다** → 칠하기가 곧 보급.
- 내가 맞히면 맞은 곳에 **데미지 숫자**가 뜬다 (쏜 사람 화면에만).
- **물감 폭탄이 벽에 맞으면 한 번 튕긴 뒤** 바닥·사람·두 번째 벽에서 터진다.

## 범위
- 수정할 파일:
  - `Assets/_Project/Scripts/Paint/PlayerPaintGun.cs` (`partial`로 바꾸고 필살기 코드는 새 파일로)
  - `Assets/_Project/Scripts/Paint/PaintPlayerState.cs`
  - `Assets/_Project/Scripts/Paint/PaintWeapons.cs`
  - `Assets/_Project/Scripts/Paint/PaintBallistics.cs`
  - `Assets/_Project/Scripts/Paint/PaintArena.cs`
  - `Assets/_Project/Scripts/Paint/TurfManager.cs` (`ServerPaint`가 바뀐 칸 수를 돌려주게만)
  - `Assets/_Project/Scripts/Paint/PaintHud.cs`
  - `Assets/_Project/Scripts/Player/ControlSettings.cs` (`SpecialButton`)
  - `Assets/Editor/WorldBuilder.cs` (로비 규칙 안내판 문구에 필살기·잉크 회복 한 줄씩)
- 새로 만들 파일:
  - `Assets/_Project/Scripts/Paint/PlayerPaintGun.Special.cs`
  - `Assets/_Project/Scripts/Paint/PaintDamageNumbers.cs`
- 건드리면 안 되는 것: `.unity`/`.prefab`/`.meta`, `Packages/`, 공유 패키지, `TurfManager`의 칸 판정·동기화 방식, `AvatarHitboxes`, HP·다운·부활 규칙, 005에서 정한 일반 무기 수치.

## 재사용할 기존 코드
- `TurfManager.ServerPaint`, `ColorAt(point)` — 칠하기, 발밑 색.
- `PlayerPaintGun.ServerApplyHit`, `IsValidTarget`, `ServerExplode`, `Trace`, `SpawnPellets`, `FireLocal`, `HitRpc`, `BurstRpc`, `Vibrate`, `_meleeHitTimes`.
- `PaintArena.SpawnProjectile`, `ShowBurst`, `ShowRailBeam`(005), 공 풀·`_ballMaterials`.
- `PaintPlayerState.ServerTrySpendInk`, `ServerAddInk`, 서버 `Update`의 잉크 회복 부분(236행 근처), `Downed` 이벤트, 아레나 초기화 때 `_downs`를 0으로 하는 곳.
- `PaintSfx.Instance.Play/Play2D` — 기존 7종 소리만 쓴다 (새 소리 합성 없음).
- `PaintHud` — VR 손 판·데스크톱 OnGUI에 줄 하나 추가.

## 설계

### 1. 내 색 위 잉크 회복
- `PaintPlayerState` 서버: 0.25초마다 `TurfManager.Instance.ColorAt(feet)`(발 아래 0.3 m 안 칸, 없으면 −1)이 내 색이면 `_onOwnColor = true`.
- `_onOwnColor`면 회복 대기 `InkRegenDelay` 1초 → 0.5초, 회복 속도 ×2 (`OwnColorInkMultiplier = 2f`).
- HUD: 내 색 위면 잉크 바 옆에 작은 "▲" (VR 판·데스크톱 둘 다). 동기화는 `NetworkVariable<bool> _onOwnColorNet`(서버 쓰기) — 바뀔 때만 쓴다.

### 2. 필살기 게이지
- `PaintPlayerState`:
  ```csharp
  public const float SpecialMax = 100f;
  public const int SpecialCellsToFull = 500;   // 내 색으로 새로 바꾼 칸 500개(약 31 m²)면 가득
  public const float SpecialPerDown = 15f;     // 다운시키면 +15
  private readonly NetworkVariable<byte> _special;          // 0~100, 서버 쓰기
  private readonly NetworkVariable<double> _specialEndTime; // 서버 시간, 지금보다 크면 필살기 중
  public float Special => _special.Value;
  public bool SpecialReady => _special.Value >= SpecialMax;
  public bool SpecialActive => NetworkManager.ServerTime.Time < _specialEndTime.Value;
  public void ServerAddSpecialCells(int cells);   // 필살기 중에는 안 찬다
  public bool ServerTryStartSpecial(float duration); // 가득·다운 아님·필살기 중 아님 → 0으로 비우고 끝 시각 설정
  ```
- 차는 곳: `PlayerPaintGun`의 모든 `TurfManager.ServerPaint` 호출을 `_state.ServerAddSpecialCells(...)`로 감싼다 (`ServerPaint`가 `int` 바뀐 칸 수 반환 — `ApplyCells`가 센다). 다운시킬 때 +`SpecialPerDown`.
- 다운돼도 게이지는 남는다. 다운되면 진행 중 필살기는 끝난다 (`_specialEndTime = 0`). 아레나 초기화(`_downs` 0으로 하는 곳)에서 게이지도 0.
- 입력: `ControlSettings.SpecialButton => _leftHanded ? OVRInput.Button.Three : OVRInput.Button.One` (주로 쓰는 손 A/X, 지금 안 쓰는 버튼). 데스크톱 `Keyboard.current.gKey`. 아레나 안·다운 아님·`SpecialReady`일 때 `StartSpecialRpc(Vector3 aimOrigin, Vector3 aimDirection)` (소유자→서버).
- 서버 `StartSpecialRpc`: `ServerCanAct`, 조준 원점이 머리 1.8 m 안 검증 → `ServerTryStartSpecial(무기별 시간)` → 무기별 시작 처리 → `SpecialStartedRpc(byte weapon, Vector3 point, ushort seed)` (Everyone): 소리 `PaintSfx`(Burst 계열 2D/3D), 소유자 진동 0.8/0.3초, 시전자 머리 위 0.5초 빛 고리(공 머티리얼 납작 원통 스케일 커졌다 사라짐).
- 필살기 중 무기·색 바꾸기 요청은 서버가 거절한다 (`RequestWeapon`/`RequestColor`에서 `SpecialActive`면 무시).

### 3. 무기별 필살기 (`PaintWeapons`에 `SpecialName`, `SpecialDuration` 추가, 수치는 상수)
| 무기 | 이름 | 시간 | 동작 |
|---|---|---|---|
| 슈터 | 물감 비 | 3초 | 시전 위치(발) 위 4 m에 구름. 반지름 5 m 안 무작위 22곳(시드)에 0.13초 간격으로 방울이 떨어짐 → 각 반지름 1.0 칠하기, 그 자리 1 m 안 사람 15 데미지 |
| 개틀링 | 폭주 연사 | 6초 | 돌리기 없음, 발사 간격 ½, 잉크 0 |
| 호스 | 물대포 | 5초 | 속도 22, 칠 반지름 0.8, 데미지 ×2, 물줄기 굵기 ×2, 잉크 0 |
| 레일건 | 오버차지 | 6초 | 모으기가 2초 → 0.5초, 식는 시간 1.5 → 0.6초, 모으는 동안 걷기 느려짐 없음, 잉크 0. 모으기는 그대로 해야 한다(자동 발사 아님). 코일 3개가 계속 빛나고 빔 굵기 ×1.3 |
| 대걸레 | 회오리 걸레 | 3초 | 걸레가 몸 주위를 돈다(초당 1.5바퀴). 서버가 0.25초마다 발 둘레 반지름 1.8 m 링 4곳 칠하기(반지름 0.7) + 1.8 m 안 사람 20 데미지(같은 사람 0.5초에 한 번). 휘두르기·닦기 입력은 그동안 무시 |
| 물감 폭탄 | 폭탄 비 | 즉시(1.5초) | 시전할 때 조준 궤적의 착지점(소유자가 `ThrowDirection`으로 `Trace`해 보냄, 서버는 머리에서 25 m 안·아레나 안 검증) 둘레 3.5 m에 폭탄 5개가 0.3초 간격으로 10 m 위에서 떨어져 터짐(`ServerExplode`, 튕김 없음) |

- 구현 방식:
  - **무기 수치 바꾸기형**(개틀링·호스·레일건): `PaintWeapons.Get(type, bool special)` — 필살기용 `PaintWeaponSpec` 사본을 따로 둔다. 레일건 모으기 시간은 `PaintWeapons.RailChargeTimeFor(bool special)`(2 / 0.5)로 소유자가 쓰고, 서버는 `FireRpc` 간격 검증에 필살기 `Interval`(0.6)을 쓴다 (모으기 시간 자체는 서버가 검증하지 않음 — 기존 차저와 같음). 소유자는 `_state.SpecialActive`로 고르고, `FireRpc`에 `bool special` 인자를 추가해 보낸다. 서버는 `special`이면 `SpecialActive`(끝 시각 + 0.3초 여유)일 때만 인정, 아니면 일반 수치로 처리. `ShotRpc`도 `special`을 넘겨 다른 기기가 같은 공을 날린다. 잉크 0이면 `ServerTrySpendInk`를 건너뛴다.
  - **서버 진행형**(슈터·대걸레·폭탄): `PlayerPaintGun.Special.cs`의 서버 코루틴. 같은 `seed`로 서버·클라이언트가 같은 위치를 만든다 (`System.Random(seed)`). 클라이언트는 `SpecialStartedRpc`를 받아 떨어지는 방울/폭탄을 `PaintArena.SpawnProjectile`(위에서 아래로, 중력 9.8)로 날리고, 서버는 같은 낙하 시간을 `ServerPaint`·`ServerExplode`의 `delay`로 넘긴다. 데미지는 서버 코루틴이 그 시각에 준다.
  - 대걸레 회오리 표시: 모든 기기에서 `SpecialActive`이고 무기가 대걸레면 `_gun`을 손 대신 발 높이 0.6 m, 반지름 1.2 m 원을 도는 위치·회전으로 둔다 (시작 각도 = 서버 시작 시각 기준이라 기기마다 같다).
- 필살기 중인 사람: 이름표(`PaintNameTag`)는 그대로, 머리 위 빛 고리만 필살기 끝까지 천천히 돈다 (모든 기기, `SpecialActive` 보고).

### 4. 데미지 숫자 (`PaintDamageNumbers`)
- `HitRpc`에 `byte damage` 인자 추가. `ServerApplyHit`이 넘긴다.
- **쏜 사람 기기(`IsOwner`)에서만** 맞은 곳(`partTransform.TransformPoint(localPoint)`)에 숫자를 띄운다 (`flightTime` 뒤).
- `PaintDamageNumbers`(PaintArena에 런타임 `AddComponent`, 화면 있는 기기만): 월드 공간 `TextMesh` 풀 12개 (폰트는 `Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")`, `MeshRenderer` 머티리얼은 그 폰트 머티리얼). 0.8초 동안 0.5 m 위로 뜨며 옅어진다 (`TextMesh.color` 알파). 카메라를 바라본다. 크기는 거리에 비례(`0.035 × 거리`, 최소 0.08)해 멀어도 읽힌다.
- 색: 보통 흰색, 40 이상 노랑, 그 맞힘으로 다운되면 빨강 + "!" (서버가 다운 여부를 알 수 없으면 `damage >= 상대 HP`로 소유자가 판단: 맞기 전 `target._state.Hp` 사용).
- 같은 사람에게 0.15초 안에 여러 숫자가 나오면(개틀링·호스) 앞 숫자에 더해 하나로 키운다.

### 5. 폭탄 한 번 튕김
- `PaintWeapons`: `BombBounceDamping = 0.55f`, `BombBounceWallMaxNormalY = 0.7f`.
- 규칙: 폭탄이 **월드 면**에 닿았을 때 `hit.normal.y < 0.7`(벽·엄폐물 옆면)이고 아직 안 튕겼으면 튕긴다: 새 원점 = `hit.point + hit.normal * 0.05f`, 새 속도 = `Vector3.Reflect(그 시각 속도, hit.normal) * BombBounceDamping`, 남은 비행 시간 = `MaxFlight − 지난 시간`. 바닥(위를 향한 면)·사람·두 번째 벽이면 터진다. 필살기 폭탄 비는 튕기지 않는다.
- 속도 계산: `PaintBallistics.VelocityAt(velocity, gravity, time) => velocity + gravity * time * Vector3.down` 추가.
- 서버 `Trace`: 폭탄이면 위 규칙대로 두 구간을 이어 계산하고, 반환 `flightTime`은 두 구간 합. `ServerExplode`는 마지막 점에서.
- 클라이언트 `PaintArena.StepProjectile`: `Projectile`에 `int Bounces`(폭탄 1, 나머지 0). 같은 규칙으로 원점·속도·`Elapsed`를 바꿔 계속 난다. 튕길 때 `PaintSfx` Splat 작게. 서버와 같은 콜라이더를 보므로 같은 경로가 나온다.
- 005의 궤적 점선은 첫 구간만 보여준다 (그대로).

### 6. HUD
- `PaintHud` VR 판·데스크톱: 필살기 게이지 바(내 색) + 가득 차면 "A: 물감 비!"(무기 `SpecialName`, 왼손잡이면 "X", 데스크톱 "G")가 깜빡인다. 필살기 중에는 남은 시간 바.
- 가득 찬 순간 소유자 진동 0.5/0.15초 + `PaintSfx` HitConfirm 2D 한 번.

### 네트워크 메시지 정리
| 항목 | 방향 | 변경 |
|---|---|---|
| `_special`(byte), `_specialEndTime`(double), `_onOwnColorNet`(bool) | 서버 쓰기 | 새로 (PaintPlayerState) |
| `StartSpecialRpc(origin, direction)` | 소유자→서버 | 새로 |
| `SpecialStartedRpc(weapon, point, seed)` | 서버→Everyone | 새로 |
| `FireRpc`/`ShotRpc` | | `bool special` 추가 |
| `HitRpc` | 서버→Everyone | `byte damage` 추가 |

### Claude Code가 할 에디터 작업 (Codex는 하지 않음)
- `WorldBuilder.Build(false)`로 안내판 문구 반영 확인.

## 완료 조건
- [ ] 컴파일 오류 없음.
- [ ] 내 색 바닥 위에서 잉크가 2배 빨리 차고 HUD에 ▲가 보인다. 다른 색 위에서는 원래 속도.
- [ ] 바닥을 칠하면 게이지가 차고(약 31 m²), 다운시키면 +15. 가득 차면 HUD가 깜빡이고 A/X/G로 무기별 필살기가 나간다.
- [ ] 6가지 필살기가 위 표대로 동작하고 다른 기기에서 같은 위치·시간에 보인다. 필살기 중 다운되면 끝난다.
- [ ] 쏜 사람 화면에만 데미지 숫자가 뜨고, 연사는 합쳐진다. 다운시킨 맞힘은 빨강.
- [ ] 폭탄이 벽에 맞으면 한 번 튕기고, 바닥에 바로 맞으면 바로 터진다. 서버 폭발 위치와 화면 공 위치가 같다.
- [ ] 아레나 초기화 때 게이지 0.

## Claude Code가 할 확인
- Host + 데스크톱 클라이언트 2개: 필살기 6종을 각각 쓰고 원격 화면과 위치·타이밍 비교 (디버그 F6 무한 잉크로 게이지 채우기 시간 줄이기 — 필요하면 `DebugCheats`에 "게이지 가득" 추가를 다음 지시서로).
- 폭탄을 벽 쪽으로 던져 튕김 경로가 서버 폭발 위치와 맞는지.
- F2 성능 줄로 물감 비·폭탄 비 중 프레임 확인 (Quest 72fps).
