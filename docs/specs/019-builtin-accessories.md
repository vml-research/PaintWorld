# 019 — 기본 장식 추가 (동물 귀·꼬리·검·총·지팡이 등)

상태: 완료
<!-- 담당: Claude / Codex / 누구나. 검토: 필요 / 생략 (필요면 구현 완료 → 다른 에이전트가 검토 완료) -->
담당: Claude
검토: 생략

## 목표
12/18 2차 행사용이다. 색칠 앱 꾸미기에 학생이 좋아할 기본 장식을 약 10개 더한다. 동물 귀·꼬리, 뿔, 천사 링, 날개, 검, 권총, 지팡이가 후보다. 지금 장식 5개는 도형을 합친 임시 모델이라 고르는 재미가 적다. 장식마다 아이콘도 넣는다.

## 범위
- 수정할 파일 (`D:/Unity/3D_Paninting`):
  - `Packages/com.wonju.character-shared/Editor/AccessoryPlaceholderBuilder.cs` — 모델 기반 항목과 아이콘 굽기 추가
  - `Packages/com.wonju.character-shared/Runtime/AccessoryDatabase.asset` — 빌더가 다시 만든다
  - `Packages/com.wonju.character-shared/Runtime/Accessories/` — 새 프리팹, 메쉬, 머티리얼, 텍스처, 아이콘
  - `Contract/item_ids.json` (빌더가 생성), `Contract/CONTRACT.md` 표, `Contract/tools/make_samples.py` `KNOWN_ITEMS`, `Contract/samples/expected.json`
- 수정할 파일 (`PaintWorld`): `AGENTS.md` 장식 ID 목록
- 건드리면 안 되는 것:
  - 규약 구조(필드), 장식 최대 5개 규칙
  - 샘플 9번의 "모르는 값" `sword_99`와 `Tail` — 이 이름은 쓰지 않는다
  - 기존 5개 ID (이미 보낸 캐릭터 JSON이 쓴다)

## 재사용할 기존 코드
- `AccessoryPlaceholderBuilder.Specs()`·`Build()` — 항목 목록, DB `SetItems`, `item_ids.json` 내보내기. 기존 도형 항목은 그대로 두고 모델 항목만 추가한다.
- `AccessoryDatabase.Definition` — `itemId`, `displayName`, `prefab`, `icon`, `allowedBones[]`(첫 번째가 기본 본), `defaultPosition/Rotation/Scale`
- `PaintUI.cs:418` — DB 목록과 아이콘을 자동으로 보여 준다 (코드 변경 없음)
- Daniel 에셋 (`PaintWorld/Assets/Daniel Mistage/Stylized Fantasy Armory/Prefabs/`):
  - `Extra Content/Fantasy Female Character Hetalia - Props/Cat Ears/Cat_Ears_White.prefab`
  - `.../Cat Tails/Cat_Tail_White.prefab` (SkinnedMesh)
  - `Extra Content/Fantasy Female Character Leona - Props/Demon Horns/Demon_Horns.prefab`, `.../Demon Tail/Demon_Tail.prefab` (SkinnedMesh)
  - `Weapons and Shields/Swords/Sword.001.prefab`
  - `.../Hetalia - Props/Pistol/Individual Parts/Pistol.prefab`
  - `Extra Content/Fantasy Herbalism Pack - Props/Staff.prefab`

## 설계
- **모델 항목을 굽는 방법** (`ModelSpec`):
  - 메뉴를 실행할 때 원본 프리팹을 임시로 만든다.
  - MeshFilter는 `sharedMesh`를, SkinnedMeshRenderer는 `BakeMesh`를 쓴다. 각 렌더러의 로컬 → 원본 루트 행렬을 적용해 메쉬 하나로 합친다. 머티리얼마다 서브메쉬 하나다.
  - 피벗을 원점에 맞추고, `ModelSpec`의 스케일·회전으로 캐릭터 크기에 맞춘다.
  - 결과물은 `Runtime/Accessories/Meshes/{id}.asset`이다.
- **텍스처**: Daniel 아틀라스는 공유 패키지 `Runtime/Accessories/Textures/`에 복사한다. 패키지는 PaintWorld의 Assets를 볼 수 없기 때문이다.
  - 머티리얼은 `Wonju/CharacterPaint` 셰이더에 `_BaseMap`을 아틀라스로 둔다.
  - 아틀라스가 2048²보다 크면 512로 줄인 사본을 쓴다.
- **도형 항목**: 토끼 귀, 곰 귀, 천사 링, 날개는 기존 `PartSpec` 방식(도형 합치기)으로 만든다.
- **항목 표** (기본 위치·회전은 구현할 때 색칠 앱에서 눈으로 맞춘다):

| itemId | 이름 | 모델 | 본 |
|---|---|---|---|
| `cat_ears_01` | 고양이 귀 | Daniel Cat_Ears_White | Head |
| `bunny_ears_01` | 토끼 귀 | 도형 | Head |
| `bear_ears_01` | 곰 귀 | 도형 | Head |
| `devil_horns_01` | 악마 뿔 | Daniel Demon_Horns | Head |
| `halo_01` | 천사 링 | 도형 | Head |
| `cat_tail_01` | 고양이 꼬리 | Daniel Cat_Tail_White(구움) | Hips |
| `devil_tail_01` | 악마 꼬리 | Daniel Demon_Tail(구움) | Hips |
| `wings_01` | 날개 | 도형 | Chest |
| `sword_01` | 검 | Daniel Sword.001 | Right_Hand_Socket, Left_Hand_Socket |
| `water_gun_01` | 물총 | 도형 (Daniel Pistol은 2,830삼각형이라 뺌) | Right_Hand_Socket, Left_Hand_Socket |
| `staff_01` | 마법 지팡이 | Daniel Staff | Right_Hand_Socket, Left_Hand_Socket |

- 삼각형은 항목당 1,500개 이하다. 넘으면 빌더가 경고를 남기고, 다른 모델로 바꾼다.
- **아이콘**: 빌더가 숨긴 프리뷰 씬에서 카메라로 항목마다 128² PNG를 렌더해 `Runtime/Accessories/Icons/{id}.png`(Sprite)에 저장하고 `icon`에 넣는다. 배경은 투명이다.
  - 기존 `Build()`는 `icon`을 보존하므로, 아이콘 굽기는 따로 메뉴로 만든다: `Tools/Character/Bake Accessory Icons`
- **라이선스**: Daniel Mistage 에셋을 같은 사용자의 두 프로젝트(색칠 앱 공유 패키지)에서 쓴다. 구현 전에 사용자에게 확인한다.

## 완료 조건
- [x] 두 프로젝트 컴파일 오류 없음
- [x] 3D_Paninting EditMode `AccessoryDatabaseTests` 통과 (렌더러 1개, 콜라이더 0개, 본 존재, `item_ids.json` = DB 순서)
- [x] `Server` `uv run pytest` 통과 (`test_contract.py` = `expected.json`)
- [x] 색칠 앱에서 새 장식 11개가 아이콘과 함께 보이고, 붙이고 보낼 수 있다
- [x] VR 앱(PaintWorld)에서 그 캐릭터의 새 장식이 정상 위치에 보인다
- [x] 색칠 앱 빌드 갱신 (`Builds/PaintApp`)

## 확인 절차
1. 3D_Paninting: `Tools/Character/Build Placeholder Accessories` → `Bake Accessory Icons` → Test Runner EditMode
2. `Contract/tools/make_samples.py`로 샘플을 다시 만들고 `Server`에서 pytest를 돌린다
3. 색칠 앱 Play → 장식을 모두 하나씩 붙여 보고 보내기 → 로컬 캐릭터 서버
4. PaintWorld Play(Host) → 광장 패널에서 그 번호 → 거울로 확인

## 결과 (2026-11-25)
- 지시서와 다르게 한 점:
  - 권총(`pistol_01`) 대신 도형 물총(`water_gun_01`). Daniel 권총이 2,830삼각형이라 1,500 제한을 넘는다.
  - 도형의 구를 저폴리 구(12×8)로 바꿨다. 기존 `crown_01`·`wand_01` 메쉬도 가벼워졌다(908→308, 860→260 삼각형, 모양 조금 다름).
  - 색칠 앱 `PaintUI.cs`: 장식 아이콘을 버튼 글자색으로 덧칠하지 않게 했다(컬러 아이콘이 까맣게 보이던 것).
  - `item_ids.json` 경로를 패키지 기준(`../../Contract`)으로 찾아 PaintWorld에서 빌드해도 3D_Paninting에 쓴다.
- 확인: 3D_Paninting EditMode 30개, 서버 pytest 116개, 색칠 앱 Play(아이콘 목록·붙이기·5개 제한), PaintWorld Play 거울(98번 시험 캐릭터, 지운 뒤 끝), 색칠 앱 빌드.
- 주의: 공유 패키지에 메쉬를 새로 만들면 프리팹이 메모리에서 메쉬 참조를 잃는 일이 있어 빌더 끝에서 `Runtime/Accessories`를 다시 임포트한다.
