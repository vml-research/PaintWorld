# 007 — 물감 아레나: 필살기 연출 다듬기 (준비 신호 · 시전 · 무기별 효과 · 데미지 숫자)

상태: 검토 완료

**006이 끝난 뒤에 한다** — 006의 게이지(`PaintPlayerState.Special/SpecialReady/SpecialActive/SpecialRemaining`), `SpecialStartedRpc`, 낙하 코루틴을 그대로 쓴다. 규칙·수치·네트워크는 바꾸지 않고 **보이는 것만** 바꾼다.

## 목표
- 006은 동작만 있고, 필살기가 찼다는 신호가 반대손 손목 판의 작은 글자뿐이라 학생이 놓친다. **눈이 늘 가는 총 든 손**에 게이지와 버튼(A/X)을 크게 보여 주고, 찬 순간에는 눈앞 알림·소리·진동으로 확실히 알린다.
- 시전 순간과 필살기 중인 사람은 **다른 사람 눈에도** 잘 보이게 하고(위험 신호), 물감 비·폭탄 비·회오리 걸레는 맞는 범위를 바닥에 미리 보여 준다(표시 = 판정: 같은 상수 사용).
- 데미지 숫자와 손목 HUD를 읽기 쉽게 다듬는다.

## 범위
- 수정할 파일:
  - `Assets/_Project/Scripts/Paint/PlayerPaintGun.Special.cs` (빛 고리·구름 코드를 `PaintSpecialFx`로 옮기고 호출만 남김, 준비 안 됐을 때 누름 처리)
  - `Assets/_Project/Scripts/Paint/PlayerPaintGun.cs` (총 손 기준점 공개, 대걸레 끝 위치 공개, 필살기 낙하 공 늘이기 인자 전달만)
  - `Assets/_Project/Scripts/Paint/PaintArena.cs` (`_specialFxMaterial` 직렬화 필드 + `PaintSpecialFx` 붙이기, `SpawnProjectile`에 `stretch` 인자)
  - `Assets/_Project/Scripts/Paint/PaintHud.cs` (손목 게이지 정리, ▲ 글자 → 그린 화살표, 깜빡임 제거, 데스크톱 배너)
  - `Assets/_Project/Scripts/Paint/PaintDamageNumbers.cs` (그림자·튀어나옴·크기 단계·"다운!")
  - `Assets/_Project/Scripts/Paint/PaintSfx.cs` (합성 효과음 3종 추가)
  - `Assets/_Project/Scripts/Debug/DebugCheats.cs`, `Assets/_Project/Scripts/Debug/DebugPanel.cs` (테스트용 "필살기 가득" 버튼)
  - `Assets/Editor/WorldBuilder.cs` (`Paint_SpecialFx` 머티리얼을 `PaintArena._specialFxMaterial`에 연결하는 한 줄)
- 새로 만들 파일:
  - `Assets/_Project/Art/Shaders/SpecialFx.shader` (`JobExperience/SpecialFx`)
  - `Assets/_Project/Scripts/Paint/PaintSpecialFx.cs` (모든 기기: 시전 충격파, 필살기 중 오라, 범위 표시, 구름, 대걸레 궤적, 공유 반짝이 파티클)
  - `Assets/_Project/Scripts/Paint/PaintSpecialPrompt.cs` (내 기기만: 총 손 배지, 준비 알림, 시전 배너)
- 건드리면 안 되는 것: `.unity`/`.prefab`/`.meta`, `Packages/`, 공유 패키지, 006의 규칙·수치·RPC·NetworkVariable(새 네트워크 메시지 추가 금지 — 디버그 치트 RPC 하나만 예외), `TurfManager`, `AvatarHitboxes`.

## 재사용할 기존 코드
- `PaintPlayerState` — `Special`, `SpecialReady`, `SpecialActive`, `SpecialRemaining`, `SpecialEndTime`, `Weapon`, `ColorIndex`, `IsDown`.
- `PaintWeapons` — `SpecialName`, `SpecialDuration`, `SpecialRainRadius`, `SpecialRainHeight`, `SpecialBombRadius`/`BombRadius`, `SpecialMopRadius`, `SpecialBombInterval`, `SpecialDropGravity`.
- `PlayerPaintGun.RainLanding(...)` — 클라이언트도 같은 시드로 폭탄 착지점을 얻는다 (범위 표시에 사용).
- `PlayerPaintGun.Vibrate(amplitude, duration)` — 진동.
- `PaintPalette.Colors[index]` — 플레이어 색.
- `PaintArena.EmitDroplets(...)` — 물감 방울 (대걸레 끝).
- `PaintHud.NewCanvas/Label/Bar/Image` — 월드 캔버스 만들기 (배지·알림도 같은 헬퍼 방식, uGUI 유지).
- `ControlSettings.MainHandAnchor/OffHandAnchor`, `ControlSettings.LeftHanded`.
- `WorldBuilder.GetOrCreateShaderMaterial(name, shader)` — `_streamMaterial` 연결과 같은 방식.
- `PaintSfx` `AudioClip.Create` 합성 방식, `Play`/`Play2D`.

## 설계

### 0. 공통 원칙
- 색은 그 사람의 `PaintPalette` 색 + 흰 심. 색만으로 뜻을 전하지 않는다: 준비 = 버튼 글자 "A"가 보이고 고리가 꽉 참, 충전 중 = 회색 글자 + 채워지는 고리, 필살기 중 = 남은 초 숫자.
- **빠른 깜빡임 금지** (006의 알파 깜빡임 제거). 대신 느린 크기 맥박 1 ↔ 1.08, 1.2초 주기.
- 모션 시간: 나타남 0.2초 ease-out-back, 사라짐 0.15초 ease-in, 그 밖 ease-out-cubic. 직선(linear)은 게이지 채움에만.
- 상수는 각 클래스 맨 위 `private const`에 모은다 (색 알파, 크기, 시간).
- 성능(Quest): 새 머티리얼은 `Paint_SpecialFx` 1개를 공유하고 색·진행도는 `MaterialPropertyBlock`. 플레이어당 렌더러 최대 12개, 공유 파티클 1개(최대 300 입자). 그림자 끔. 만든 Mesh·Texture·Sprite는 `OnDestroy`에서 `Destroy`.

### 1. 셰이더 `JobExperience/SpecialFx` (텍스처 없음)
- URP Unlit, Transparent, `Blend SrcAlpha One`(밝게 더함), ZWrite Off, Cull Off, 큐 Transparent+10. 단일 패스, 정점 색 안 씀.
- 속성: `_Color`, `_Mode`(0 고리 / 1 부드러운 덩어리 / 2 빛 원판), `_Progress`(0~1), `_Width`(고리 두께, UV 반지름 기준), `_Dashes`(고리 점선 개수, 0이면 실선), `_Spin`(초당 회전 각, 도), `_Intensity`.
- 메시: 고리·원판은 바닥에 눕힌 Quad(UV 0~1, 중심 0.5), 덩어리는 Sphere.
  - 모드 0 고리: `r = length(uv-0.5)*2`; `1 - smoothstep(0, _Width, abs(r - 1 + _Width))` 형태의 부드러운 띠. `_Dashes > 0`이면 각도로 점선(시간 × `_Spin` 회전). `_Progress < 1`이면 각도 0~`_Progress`×360°만 그림(남은 시간 표시).
  - 모드 1 덩어리: 프레넬 가장자리 밝게 + 가운데 반투명(`_Color.a`).
  - 모드 2 원판: 가운데 밝고 바깥으로 부드럽게 0.
- `_Time`만 쓰고 per-frame C# 갱신은 `_Progress`만.

### 2. 내 기기 — 준비 신호 `PaintSpecialPrompt` (소유자 `PlayerPaintGun`이 아레나 안일 때만 켬, 화면 있는 기기만)

**2-1. 총 손 배지** (VR: `MainHandAnchor` 기준, 컨트롤러 위 엄지 쪽으로 0.07 m 위·눈 쪽 0.03 m, 눈을 바라봄. 크기 지름 5 cm, 월드 캔버스 `0.0001` 스케일)
- 둥근 고리 게이지(uGUI `Image.Type.Filled`, `Radial360`, 런타임에 만든 128² 원 고리 `Sprite`) + 가운데 글자.

| 상태 | 고리 | 가운데 | 옆 글자(배지 오른쪽, 처음엔 숨김) |
|---|---|---|---|
| 충전 중 (0~99) | 회색 바탕 위 내 색으로 채움 (`Special/100`, 0.15초 따라감) | 회색 "A"(왼손잡이 "X"), 알파 0.5 | 없음 |
| 준비 | 꽉 찬 내 색 고리 + 바깥 흰 빛 고리(셰이더 모드 0 대신 uGUI 두 번째 Image, 알파 0.35) + 크기 맥박 | 흰 굵은 "A" | "물감 비" (무기 `SpecialName`), 슬라이드 인 0.2초 |
| 필살기 중 | 내 색 고리가 남은 시간만큼 줄어듦 | 남은 초 "2.4" | 이름 유지 |
| 다운 | 숨김 | | |

- 배지 고리가 처음 0%보다 크면 보인다. 아레나 밖·다운이면 숨김.

**2-2. 준비된 순간 (한 번)**
- 눈앞 알림 판: 눈 앞 0.9 m, 눈높이보다 0.22 m 아래, 시선 yaw만 0.25초 늦게 따라감(멀미 방지, pitch는 따라가지 않음). 가로 0.36 m.
  - 위 줄 "필살기 준비!" (흰색, 큰 글자), 아래 줄 둥근 버튼 그림 [A] + "물감 비" (내 색).
  - 0.2초 튀어나옴(크기 0.85 → 1, ease-out-back) → 1.6초 유지 → 0.15초 흐려짐. 움직이는 동안에도 입력은 막지 않음.
- 효과음 `PaintSfx.Clip.SpecialReady` (2D): 위로 올라가는 3음 차임 0.35초 (C5-E5-G5 사인 + 짧은 감쇠). 기존 `HitConfirm`과 확실히 다른 소리.
- 진동: 주로 쓰는 손 0.6 / 0.12초 → 0.1초 쉬고 → 0.6 / 0.12초 (두 번 톡톡). 006의 한 번 진동은 이것으로 바꾼다.

**2-3. 안 쓰고 있을 때 다시 알림**: 준비 상태로 12초 동안 안 쓰면 배지가 한 번 크게 튐(1 → 1.3 → 1, 0.3초) + 진동 0.25 / 0.05초. 12초마다 반복, 알림 판은 다시 띄우지 않음.

**2-4. 준비 안 됐는데 A/X/G를 누름** (아레나 안, 다운 아님): 배지 좌우 흔들기 0.2초(±6 mm) + `PaintSfx.Clip.Deny`(낮은 짧은 "붕" 0.12초, 2D, 소리 볼륨 0.4) + 고리 아래에 "42%" 0.8초 표시. 006은 아무 반응이 없었다.

**2-5. 시전 순간 (내 화면)**: 눈앞 1.1 m, 눈높이에 큰 글자 "물감 비!"(내 색, 흰 외곽은 같은 글자 4방향 0.6 mm 그림자로 흉내) 0.2초 튀어나옴 → 0.5초 유지 → 0.15초 흐려짐. `PaintSfx.Clip.SpecialStart`(2D: 아래에서 위로 쓸어 올리는 소리 0.5초 — 노이즈 + 상승 사인). 006의 `Down` 효과음 재사용은 뺀다 (다운 소리와 헷갈림).

**2-6. 데스크톱 (OnGUI)**: 화면 아래 가운데 배너 360×56 px(바닥에서 90 px): 충전 중 "필살기 42%" + 얇은 바, 준비면 내 색 테두리 박스 + "[G] 물감 비 준비!" 큰 글자 + 크기 맥박(`GUI.matrix`), 필살기 중 "물감 비 2.4초" + 줄어드는 바. 준비된 순간·시전 순간 알림은 같은 위치 위쪽에 큰 글자로(위 2-2·2-5와 같은 시간). 006의 왼쪽 아래 필살기 줄은 지운다.

### 3. 모든 기기 — 필살기 연출 `PaintSpecialFx` (PaintArena에 런타임 `AddComponent`, 화면 있는 기기만)
- `PlayerPaintGun`은 상태만 알려 준다: `PaintSpecialFx.Instance?.OnSpecialStarted(gun, weapon, point, seed, startTime)` (`SpecialStartedRpc`에서), 매 프레임 그리기는 `PaintSpecialFx.LateUpdate`가 `PlayerPaintGun.All`을 돌며 `State.SpecialActive`를 보고 한다. 플레이어별 표시 오브젝트는 `Dictionary<PlayerPaintGun, Visual>` 풀, 플레이어가 사라지면 정리.
- 006의 `_specialRing`·`_rainCloud`·`SpecialPart`·`UpdateSpecialVisuals`·`DestroySpecialVisuals`는 지우고 이것으로 옮긴다.

**3-1. 시전 충격파 (모두)**: 시전자 발밑 고리(모드 0, 실선) 반지름 0.3 → 3.0 m, 0.45초 ease-out-cubic, 알파 1 → 0. + 반짝이 24개를 위·바깥으로 터뜨림. 다른 사람에게는 3D `SpecialStart` 소리(거리 감쇠).

**3-2. 필살기 중 오라 (모두, 시전자 포함 단 내 눈에는 발밑 고리만)**:
- 발밑 빛 고리(모드 0, 점선 8개, `_Spin` 90°/s) 반지름 0.7 m, 바닥에서 2 cm.
- 머리 위 고리(모드 0, 실선) 반지름 0.3 m, `_Progress` = 남은 시간 비율 → 다른 사람도 언제 끝나는지 보인다.
- 몸 둘레에서 위로 올라가는 반짝이 초당 14개(공유 파티클, 수명 0.8초, 크기 3~5 cm, 내 색 → 흰색).
- 끝날 때 0.15초 흐려짐.

**3-3. 무기별**

| 필살기 | 연출 (모두 같은 상수로 위치·크기 결정) |
|---|---|
| 물감 비 | **구름**: 006의 납작한 공 1개 대신 덩어리 7개(모드 1, 반지름 0.7~1.3 m, 시드로 배치, 위아래 ±5 cm 천천히 흔들림, 알파 0.55) 시전 지점 위 `SpecialRainHeight`. 0.25초 부풀며 나타나고 끝나면 0.3초 줄며 사라짐. **범위 원**: 바닥에 반지름 `SpecialRainRadius` 점선 고리(모드 0, 점선 24개, 회전 30°/s, 알파 0.6) 끝날 때까지. **방울**: 낙하 공을 이동 방향으로 2.5배 늘림(`SpawnProjectile(..., stretch: 2.5f)` → 공 transform을 속도 방향으로 회전 + z 스케일). |
| 폭탄 비 | 폭탄마다 떨어뜨리는 순간 착지점에 **경고 원**: 반지름 `BombRadius` 실선 고리가 1.35배 → 1.0배로 착지 시각에 맞춰 줄어듦 + 가운데 원판(모드 2, 알파 0.15 → 0.45) — 깜빡임 대신 줄어드는 원으로 "언제 떨어지는지" 보임. 착지하면 사라짐. 착지점은 `RainLanding`을 같은 시드로 계산(서버와 같은 순서). 폭탄 공 크기 1.6배. |
| 회오리 걸레 | **범위 원**: 발 둘레 반지름 `SpecialMopRadius` 고리(모드 0, 점선 6개, `_Spin` = 540°/s = 걸레와 같은 초당 1.5바퀴). **궤적**: 걸레 끝(`PlayerPaintGun.MopTipPosition`)에 `TrailRenderer`(내 색, 0.25초, 폭 0.25 → 0, `Paint_SpecialFx` 머티리얼 모드 2) + 0.05초마다 걸레 끝에서 방울 2개(`EmitDroplets`). 에디터에서 걸레 끝이 반지름 약 1.2~1.8 m 원을 도는지 확인 — 걸레 모델 축이 다르면 006 회전 코드의 각도만 고친다. |
| 폭주 연사 · 물대포 · 오버차지 | **총 강화 표시**: 총구 앞 고리(모드 0, 점선 6개, 회전 360°/s, 반지름 6 cm, 총구 방향에 수직) + 총구에서 초당 20개 반짝이. 006의 코일 빛·굵은 물줄기·굵은 빔은 그대로. |

### 4. 손목 HUD 정리 (`PaintHud` VR 판)
- 필살기 줄: 006의 막대 + 깜빡이는 글자 대신 막대를 4칸 눈금(25 %마다 얇은 어두운 선)으로, 준비면 막대 전체 내 색 + 오른쪽 끝에 "A 준비" 작은 배지(깜빡임 없음), 필살기 중이면 줄어드는 막대 + "2.4초". 주 신호는 총 손 배지라 손목은 보조(3층 정보)로 둔다.
- 잉크 "▲" 글자: `LegacyRuntime` 폰트에 없을 수 있어(Quest에서 네모로 나옴) **글자 대신 작은 위쪽 화살표 Image**(런타임 삼각형 Sprite)를 잉크 막대 오른쪽 끝 바깥에, 내 색 위일 때만. 잉크 막대 위에 "보급 중" 작은 글자(알파 0.8)도 함께.
- 데스크톱 OnGUI는 2-6의 배너로 옮기고, 잉크 옆 ▲는 "(보급 ×2)" 글자로.

### 5. 데미지 숫자 (`PaintDamageNumbers`)
- 숫자마다 그림자 TextMesh 1개(검정 알파 0.6, 같은 글자, 뒤로 1 mm·아래로 숫자 크기의 4 %) → 밝은 바닥·하늘 앞에서도 읽힘. 풀 12 × 2.
- 나타날 때 크기 1.4 → 1.0 (0.12초 ease-out-cubic), 합쳐질 때 1.25 → 1.0 튐.
- 크기 단계: 20 미만 ×1, 20~39 ×1.25, 40 이상 ×1.5 (기존 거리 비례 크기에 곱함). 색은 006 그대로(흰/노랑/빨강).
- 다운시킨 숫자: 숫자 아래 작은 "다운!" 줄(빨강, 0.7배 크기) — 006의 "!" 대신.
- 위로 뜨는 움직임은 ease-out-cubic(처음 빠르게), 마지막 0.25초에만 흐려짐.

### 6. 효과음 (`PaintSfx`)
- `Clip`에 `SpecialReady`, `SpecialStart`, `Deny`를 **enum 끝에 추가**(기존 값 유지). 기존 합성 방식대로 만들고, 종류별 0.05초 제한도 그대로.

### 7. 테스트용 치트 (`DebugCheats` + `DebugPanel`)
- `DebugCheats.RequestFillSpecial()` → `FillSpecialRpc` (서버, `Allows` 검사 그대로) → `PaintPlayerState.ServerDebugFillSpecial()` (게이지 100, 필살기 중이면 무시). `PaintPlayerState`에 그 메서드 하나만 추가.
- F1 창 치트 탭에 "필살기 가득" 버튼. 단축키는 만들지 않는다.

### 네트워크
- 새 RPC·NetworkVariable 없음 (치트 `FillSpecialRpc` 하나만). 모든 연출은 006의 `_special`·`_specialEndTime`·`_weapon`·`_color`와 `SpecialStartedRpc(weapon, point, seed, startTime)`에서 계산한다.
- 늦게 들어온 기기: 필살기 중인 사람의 오라·머리 고리·대걸레 범위 원은 NetworkVariable로 보인다. 물감 비 구름은 시전 지점을 모르므로 그 사람 발 위에 둔다(006과 같음). 폭탄 경고 원은 안 보여도 된다.

### Claude Code가 할 에디터 작업 (Codex는 하지 않음)
- `WorldBuilder.Build(false)`로 `Paint_SpecialFx` 머티리얼 생성·연결.
- 대걸레 회오리 각도·걸레 끝 위치, 총 손 배지 위치를 Quest(또는 시뮬레이터)에서 보고 상수 조정.

## 완료 조건
- [ ] 컴파일 오류 없음.
- [ ] VR: 충전 중 총 손 배지 고리가 차고, 가득 차면 눈앞 알림 + 차임 + 두 번 진동, 배지에 흰 "A"와 필살기 이름이 보인다. 12초 안 쓰면 배지가 튀며 다시 알린다.
- [ ] 준비 전 A/X/G를 누르면 배지가 흔들리고 "붕" 소리 + % 표시.
- [ ] 시전하면 내 화면에 큰 이름, 모든 기기에 발밑 충격파와 필살기 중 오라·머리 고리(남은 시간)가 보인다. 끝나면 사라진다.
- [ ] 물감 비 구름·범위 원, 폭탄 비 경고 원(착지 시각에 줄어듦), 회오리 걸레 범위 원·궤적, 강화형 총구 고리가 보이고, 원 크기가 판정 상수와 같다.
- [ ] 006의 빠른 알파 깜빡임이 없다. 잉크 보급 표시가 Quest에서 네모 글자로 깨지지 않는다.
- [ ] 데미지 숫자에 그림자·튀어나옴·크기 단계·"다운!"이 있다.
- [ ] 데스크톱: 아래 가운데 배너로 같은 정보가 보인다.
- [ ] 다운·아레나 나감·플레이어 퇴장 때 연출 오브젝트가 남지 않는다. 만든 Mesh·Texture·Sprite를 `Destroy`한다.

## Claude Code가 할 확인
- Host + 데스크톱 클라이언트: F1 "필살기 가득"으로 6종을 각각 써서 내 화면·상대 화면 연출 비교, 원 크기가 판정과 맞는지(물감 비 방울이 범위 원 안에만 떨어지는지).
- 시뮬레이터/Quest: 배지가 손을 가리지 않고 읽히는지, 알림 판이 시야를 막지 않는지, 멀미 없는지.
- F2 성능 줄: 4명이 동시에 필살기를 쓸 때 Quest 72fps.
