# 026 — 장식 포인트 예산제 + 플레이 포인트

상태: 완료
<!-- 담당: Claude / Codex / 누구나. 검토: 필요 / 생략 (필요면 구현 완료 → 다른 에이전트가 검토 완료) -->
담당: Claude
검토: 생략

## 목표
장식에 가격을 매기고, 학생마다 포인트 한도 안에서만 장식을 붙이게 한다(게임 요소). VR에서 놀면 포인트를 더 받아, 원하면 색칠 PC로 돌아가 더 비싼 장식을 붙일 수 있다.
- 예산제: 붙인 장식 값의 합 ≤ 내 포인트. 떼면 그만큼 돌아온다. 구매·보유 개념은 없다.
- 계정 대신 PC 번호(= 캐릭터 ID)로 포인트를 모은다.

## 결정 사항 (사용자, 2026-11-29)
- 목적: 성능 제한이 아니라 게임 요소.
- 방식: 예산제 (상점 구매제는 서버 보유 목록·구매 API·상점 화면이 더 필요해 뺐음, 저장할 때마다 차감은 텍스처만 다시 보내도 깎여서 뺐음).
- 학생은 VR 뒤 원하면 색칠 PC로 돌아가 다시 꾸밀 수 있다 → 플레이 포인트를 쓸 곳이 있다.
- 지시서 승인 (사용자, 2026-11-29). 구현 계획: `docs/superpowers/plans/2026-11-29-accessory-points.md` (지시서와 다른 결정은 계획의 "지시서와 다른 점").

## 범위
- 수정할 파일 (`D:/Unity/3D_Paninting`):
  - `Packages/com.wonju.character-shared/Runtime/Contract/AccessoryDatabase.cs` — `Definition.price`(int), `ScanPrice` 상수, `PriceOf(entry)`
  - `Packages/com.wonju.character-shared/Runtime/Contract/CharacterContract.cs` — `BasePoints`, 가격 합 계산 `TotalPrice(...)` (검사 자체는 서버, 아래)
  - `Packages/com.wonju.character-shared/Editor/AccessoryPlaceholderBuilder.cs` — 장식별 가격 지정, Export가 `item_ids.json`에 `price`·`scanPrice`·`basePoints`를 쓴다
  - `Contract/item_ids.json`, `Contract/CONTRACT.md` — 가격 필드와 예산 규칙
  - `Assets/_Project/Scripts/Decorate/AccessoryRig.cs` — `CanAdd`에 예산 조건, `TotalPrice`
  - `Assets/_Project/Scripts/Net/` — 포인트 받기 (`TextureUploader`/`AppConfig`의 서버 주소 재사용, 새 파일 `PointsClient.cs` 가능)
  - `Assets/_Project/Scripts/UI/PaintUI.cs` — 포인트 표시, 장식 버튼에 가격, 모자라면 회색
  - `Assets/_Project/Tests/Editor/` — 가격 합·CanAdd 테스트, `item_ids.json` 동기화 테스트 갱신
  - `Server/points.py`(새 파일), `Server/main.py`, `Server/contract.py`, `Server/tests/`, `Server/README.md`
- 수정할 파일 (`PaintWorld`):
  - 새 파일 `Assets/_Project/Scripts/Server/PointsReporter.cs` — 게임 서버가 번 포인트를 모아 캐릭터 서버로 보냄
  - `Assets/_Project/Scripts/Paint/PaintPlayerState.cs` — 칠한 칸·다운에 포인트 적립, `_pointsEarned` NetworkVariable
  - `Assets/_Project/Scripts/Paint/PaintHud.cs` — "번 포인트" 표시
  - `Assets/_Project/Scripts/Server/ServerConsole.cs` — [포인트 초기화] 확인 창
- 건드리면 안 되는 것: VR 앱의 캐릭터 로딩·`CharacterContract.Sanitize` 동작(VR은 예산을 검사하지 않는다), 씬·프리팹(PointsReporter는 `NetworkBootstrap`이 서버에서 AddComponent), 장식 5개·스캔 2개 상한(그대로 함께 적용).
- 선행: 019 변경(공유 패키지·`item_ids.json`·`PaintUI.cs`)을 먼저 커밋한다 — 같은 파일을 고친다.

## 재사용할 기존 코드
- `AccessoryRig.CanAdd(bool scan)` (`3D_Paninting/.../Decorate/AccessoryRig.cs:72`) — 개수 상한 옆에 예산 조건을 더한다.
- `AccessoryPlaceholderBuilder` Export Accessory IDs + `AccessoryDatabaseTests`(`item_ids.json`이 DB와 같은지) — 가격도 같은 길로 내보내고 검사한다.
- `Server/main.py` `upload_character` → `contract.sanitize(...)` — 예산 검사를 같은 자리에서, 같은 방식(뒤에서부터 버리고 `warnings`)으로.
- `Server/main.py:359` `can_manage_scans` (요청이 127.0.0.1/::1인지) — 포인트 적립·초기화도 서버 PC에서만 받는다.
- `Server/storage.py` `_write_json_atomic` — 포인트 파일 저장.
- `PaintPlayerState.ServerAddSpecialCells(cells)` (`Paint/PaintPlayerState.cs:291`) — 필살기 게이지가 칸을 세는 바로 그 지점에서 포인트도 센다. 다운 `_downs.Value++` (`:361`) 옆.
- `AppConfig.HttpBaseUrl` — 게임 서버(`-serverIp 127.0.0.1`)가 캐릭터 서버 주소로 쓴다.
- `LogShipper` — 주기적으로 모아 보내고 실패하면 보관하는 방식.
- `NetworkPlayer`의 `characterId` NetworkVariable — 누구에게 적립할지.

## 설계

### 수치 (조정 지점, 행사 리허설 뒤 바꿀 수 있게 상수 한 곳)
- 기본 포인트 `BasePoints = 100`.
- 가격 (멋질수록 비싸게):

| 장식 | 가격 | 장식 | 가격 |
|---|---|---|---|
| glasses_01 | 10 | halo_01 | 30 |
| hat_01 | 20 | devil_horns_01 | 30 |
| backpack_01 | 20 | devil_tail_01 | 30 |
| bunny_ears_01 | 20 | wand_01 | 30 |
| bear_ears_01 | 20 | water_gun_01 | 30 |
| cat_ears_01 | 20 | crown_01 | 40 |
| cat_tail_01 | 20 | sword_01 | 40 |
| wings_01 | 50 | staff_01 | 40 |
| 스캔 장식 (모두) | 50 | | |

  → 기본 100이면 중간 장식 3~4개, 5칸을 비싼 것으로 채우려면 약 230이 필요(최대치가 자연히 생겨 적립 상한은 두지 않는다).
- 적립 (경기장): 필살기 게이지가 세는 칸(내 색으로 새로 바꾼 칸) 100칸마다 +5, 다운시키면 +10. 024 레이스 골인·025 미로 탈출은 그 지시서에서 `PointsReporter.Add`를 부른다(예: +20, +30).

### 규약·데이터
- `item_ids.json`: `items[].price` (int ≥ 0), 최상위 `scanPrice`, `basePoints`. 기존 필드는 그대로. 가격이 없으면 0으로 읽는다(옛 파일 호환).
- 캐릭터 JSON은 바꾸지 않는다 (가격은 itemId로 찾는다).
- 예산 = `basePoints + earned[id]`. 가격 합 = 기본 장식은 `price`, 스캔은 `scanPrice`.

### 캐릭터 서버 (`3D_Paninting/Server`)
- `points.py` `PointsStore(data_dir)`: `data/points.json` = `{"7": {"earned": 35, "updatedAt": "..."}}`. `get(id)`, `add(id, n)`, `reset()`. 원자적 저장, 잠금(스레드).
- API:
  - `GET /api/points/{id}` → `{"id", "base", "earned", "total"}` (누구나 — 색칠 앱).
  - `POST /api/points` JSON `{"items": [{"id": 7, "add": 15, "reason": "arena"}]}` → 서버 PC(127.0.0.1)만, 아니면 403. `add`는 1~500, id는 1~`MAX_PC_ID`.
  - `POST /api/points/reset` → 서버 PC만. 모두 지우고 로그.
- 업로드 검사: `sanitize` 뒤 남은 장식을 앞에서부터 더해 예산을 넘는 첫 장식부터 버리고 `warnings`에 `OverBudget`(장식 5개 초과와 같은 처리). 색칠 앱이 미리 막으므로 보통 일어나지 않는다.

### 색칠 앱 (`3D_Paninting`)
- 시작할 때와 5초마다 `GET /api/points/{config.Id}`. 실패하면 마지막 값 유지(처음부터 실패면 `basePoints`).
- 상단(장식 패널 위)에 `포인트 70 / 100` (쓴 값 / 예산). 예산이 오르면 `+15 포인트!`를 2초 보여 준다.
- 장식 버튼마다 가격, 남은 포인트보다 비싸면 회색 + 누르면 "포인트가 모자라요" (개수 상한 안내와 같은 자리).
- `AccessoryRig.CanAdd(scan, price)`: 개수 상한 && 가격 합 + price ≤ 예산. 이미 붙인 것이 예산을 넘는 경우(초기화 뒤 등)에는 새로 붙이기만 막고 떼게 둔다, 보내기는 서버가 뒤에서부터 버린다 — 보내기 창에 "포인트를 넘은 장식은 빠져요" 경고.
- 운영자 회차 초기화(Ctrl+Shift+R)는 포인트를 건드리지 않는다(포인트는 서버 [포인트 초기화]로).

### VR 게임 서버 (`PaintWorld`)
- `PaintPlayerState`: 서버 전용 `_pointCells` 누적 → 100칸마다 `PointsReporter.Add(characterId, 5, "arena")`. 다운 +10. `NetworkVariable<ushort> _pointsEarned`(서버 쓰기, 이번 접속 동안 번 양, 아레나 초기화와 무관).
- `PointsReporter`(서버에서만, `NetworkBootstrap`이 붙임): id별로 모아 10초마다 `POST {HttpBaseUrl}/api/points`. 실패하면 모아 둔 채 다음에 재시도. characterId < 1(캐릭터 없이 입장)이면 적립 안 함. 헤드리스·창 서버 모두.
- `PaintHud`: VR 손 판·데스크톱에 `포인트 +35`, 오르면 잠깐 강조. 다운 판엔 안 보임.
- `ServerConsole`: [포인트 초기화] → 확인 창 → `POST /api/points/reset` (오전·오후 조가 같은 PC 번호를 쓰므로 조가 바뀔 때).

### 알려진 빈틈 (감수)
- 계정이 없어 Quest 타이틀에서 남의 번호를 고르면 그 번호가 포인트를 받는다. 빼앗을 수는 없고 쓰는 곳은 그 PC뿐.
- 학교망 학생 PC도 8081에 닿지만 적립·초기화는 127.0.0.1만 받으므로 직접 올릴 수 없다.

## 완료 조건
- [x] 3D_Paninting: 컴파일 오류 없음, EditMode 테스트 통과(가격 합, CanAdd 예산, `item_ids.json` 동기화)
- [x] 서버: `uv run pytest` 통과 — 새 테스트: 포인트 get/add/reset, 127.0.0.1 아닌 적립·초기화 403, 예산 초과 장식 뒤에서부터 버림 + `OverBudget`, 가격 없는 옛 `item_ids.json` 읽기
- [x] 색칠 앱: 기본 100으로 비싼 장식이 회색, 서버에 적립하면 5초 안에 표시가 오르고 붙일 수 있음
- [x] PaintWorld: 컴파일 오류 없음, 에디터 Host로 경기장에서 칠하기·다운 → 캐릭터 서버 `GET /api/points/{id}`가 오름, HUD 표시
- [x] 관제 [포인트 초기화] 뒤 모두 0 (Host에서 `ResetAll` 직접 호출로 확인, 버튼 클릭은 안 해 봄)
- [x] CONTRACT.md·AGENTS.md(데이터 규약 요약·서버 API 표)·Server/README.md 갱신
- [ ] (최종 배포 때) A PC 업데이트 zip에 새 `item_ids.json`·서버 코드 포함 (`docs/event-1218.md` 최종 배포)

## 확인 절차
1. 캐릭터 서버 켜기 → 색칠 앱 Play(번호 7): `포인트 0 / 100`, 왕관+날개 붙이면 90, 칼(40)은 회색.
2. `curl -X POST 127.0.0.1:8081/api/points -H "Content-Type: application/json" -d "{\"items\":[{\"id\":7,\"add\":50}]}"` → 5초 안에 `/ 150`, `+50 포인트!`, 칼 붙임 → 보내기 성공.
3. 다른 PC 주소로 같은 POST → 403.
4. PaintWorld 에디터 Host(캐릭터 7) → 경기장에서 칠하기·데스크톱 클라이언트 다운 → HUD `포인트 +N`, 10초 뒤 서버 값 오름.
5. 관제 [포인트 초기화] → 색칠 앱 `/ 100`, 이미 붙인 것이 넘으면 새로 붙이기만 막힘.
