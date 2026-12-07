# 026 장식 포인트 예산제 + 플레이 포인트 — 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 장식마다 가격을 매겨 붙인 장식 값의 합이 학생 포인트(기본 100 + 경기장에서 번 포인트)를 넘지 않게 하고, 경기장 플레이로 포인트를 쌓는다.

**Architecture:** 가격은 공유 패키지 `AccessoryDatabase`가 정본이고 `Contract/item_ids.json`으로 서버에 내보낸다. 캐릭터 서버가 PC 번호별 적립 포인트(`data/points.json`)를 들고 있고, 색칠 앱은 5초마다 읽어 버튼을 막고, 업로드 때 서버가 한 번 더 검사한다. VR 게임 서버는 칠한 칸·다운을 세어 10초마다 캐릭터 서버에 적립한다.

**Tech Stack:** Unity 6000.3 (C#, uGUI·OnGUI, NGO 2.13.3), FastAPI + pytest (`uv run`), Unity EditMode 테스트 (MCP `run_tests`).

**Spec:** `docs/specs/026-accessory-points.md` (PaintWorld). 두 저장소: `D:/Unity/3D_Paninting`(Task 1~4), `D:/Unity/PaintWorld`(Task 5~6).

## Global Constraints

- `BasePoints = 100`, `ScanPrice = 50`. 가격: glasses_01 10 / hat_01·backpack_01·bunny_ears_01·bear_ears_01·cat_ears_01·cat_tail_01 20 / halo_01·devil_horns_01·devil_tail_01·wand_01·water_gun_01 30 / crown_01·sword_01·staff_01 40 / wings_01 50.
- 적립: 필살기 게이지가 세는 칸 100칸마다 +5, 다운시키면 +10. 적립 상한 없음.
- 예산 = `basePoints + earned[id]`. 가격 합 = 기본 장식 `price` + 스캔 `scanPrice`.
- 적립·초기화 API는 요청 주소가 `127.0.0.1`/`::1`일 때만 (아니면 403). `add`는 1~500, id는 1~`MAX_PC_ID`(99).
- 장식 5개·스캔 2개 상한은 그대로 함께 적용. VR 앱의 캐릭터 로딩·`CharacterContract.Sanitize`는 예산을 검사하지 않는다.
- 씬·프리팹 수정 없음 (`PointsReporter`는 코드에서 붙인다). 정적 상태는 `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]`로 비운다.
- `item_ids.json`의 가격 필드가 없으면 0으로 읽는다 (옛 파일 호환).
- 커밋은 사용자가 시킬 때만 (AGENTS.md). 각 Task 끝은 `git diff` 확인까지.
- 화면 문구 그대로: `포인트 {쓴 값} / {예산}`, `+{n} 포인트!`(2초), `포인트가 모자라요`, `포인트를 넘은 장식은 빠져요`.

## 지시서와 다른 점 (이유)

1. **서버 예산 검사를 `sanitize` 밖의 새 함수 `contract.apply_budget`로** 둔다. `sanitize`는 C#과 같은 규칙을 `Contract/samples/expected.json`으로 함께 검증하는데, 예산은 서버 전용이라 섞으면 샘플 기대값이 깨진다.
2. **`OverBudget`은 Python 전용 코드** (`UNKNOWN_SCAN`처럼). C# `IssueCode`에는 넣지 않는다 (VR은 예산을 검사하지 않음).
3. **게임 서버가 적립을 보내는 주소는 `http://127.0.0.1:{httpPort}`**다 (지시서는 `AppConfig.HttpBaseUrl`). 헤드리스 서버는 `-serverIp` 없이 켜면 LAN IP(192.168.50.100)를 쓰는데, 그러면 요청 주소가 127.0.0.1이 아니어서 403이 난다. 캐릭터 서버는 늘 게임 서버와 같은 PC에 있다.
4. **"CanAdd 예산" 테스트는 공유 패키지 `CharacterContract.FitsBudget`으로** 한다. `AccessoryRig`는 Assembly-CSharp에 있어 테스트 asmdef(`Wonju.Tests.Editor`, 참조 `Wonju.CharacterShared`뿐)가 못 본다. `CanAdd`는 이 함수를 부르기만 한다.
5. **"누르면 포인트가 모자라요"는 회색 버튼이 하나라도 있으면 장식 칸 안내 줄에 띄운다.** `IconButton`은 회색일 때 클릭을 받지 않는다(`IconButton.cs:78`).
6. 가격은 빌더의 `Prices` 표 하나에 두고 `ApplyPrices(db)`가 DB에 넣는다. **`Export Accessory IDs` 메뉴도 `ApplyPrices`를 부르므로** 메쉬를 다시 굽지 않고 가격만 반영할 수 있다.

## Review Focus

1. **기존 서버 테스트가 예산 때문에 깨짐**: `Contract/samples/8.json` 앞 5개 = 120 > 100 → `test_server_stores_sanitized_json`이 `OverBudget`을 하나 더 받는다. 기대: 그 테스트는 먼저 20 포인트를 적립하고 그대로 통과 (Task 2).
2. **헤드리스 게임 서버의 적립이 403**: 위 "다른 점 3". 기대: `PointsReporter`는 LAN IP 설정과 무관하게 127.0.0.1로 보낸다 (Task 5 확인 절차).
3. **전송 중에 새 적립이 들어옴**: 10초 전송이 끝나기 전에 `Add`가 또 불리면 성공 처리가 그 몫까지 지우면 안 된다. 기대: 보낸 양만 빼고 나머지는 다음 전송 (Task 5 전송 처리).
4. **포인트 초기화 직후 남아 있던 적립이 다시 올라감**: 기대: `ResetAll`이 보내기 전 대기 적립을 먼저 비운다 (Task 5).
5. **색칠 앱이 서버에 못 닿거나 번호가 없을 때**: 기대: 처음부터 실패면 예산 100, 나중에 실패하면 마지막 값 유지, 토스트 없음 (Task 4).

---

### Task 1: 공유 패키지 가격·예산 + `item_ids.json` 내보내기 (3D_Paninting)

**Files:**
- Modify: `Packages/com.wonju.character-shared/Runtime/Contract/AccessoryDatabase.cs`
- Modify: `Packages/com.wonju.character-shared/Runtime/Contract/CharacterContract.cs`
- Modify: `Packages/com.wonju.character-shared/Editor/AccessoryPlaceholderBuilder.cs` (Definition 만드는 두 곳 :235·:278 근처, `ExportItemIds` :547, `ItemIdExport` :558)
- Regenerate: `Contract/item_ids.json`, `Packages/com.wonju.character-shared/Runtime/AccessoryDatabase.asset` (가격만 바뀌어야 함)
- Test: `Assets/_Project/Tests/Editor/AccessoryDatabaseTests.cs`, `Assets/_Project/Tests/Editor/CharacterContractTests.cs`

**Interfaces:**
- Produces:
  - `AccessoryDatabase.Definition.price` (`public int`, 기본 0)
  - `AccessoryDatabase.ScanPrice` (`public const int` = 50)
  - `int AccessoryDatabase.PriceOf(AccessoryEntry entry)` — 스캔이면 `ScanPrice`, 아니면 `Find(itemId)?.price ?? 0`
  - `CharacterContract.BasePoints` (`public const int` = 100)
  - `static int CharacterContract.TotalPrice(IEnumerable<AccessoryEntry> entries, Func<AccessoryEntry, int> priceOf)`
  - `static bool CharacterContract.FitsBudget(int used, int price, int budget)` → `used + price <= budget`
  - `item_ids.json`: 최상위 `scanPrice`, `basePoints`, `items[].price`

- [ ] **Step 1: 실패하는 테스트 쓰기**
  - `CharacterContractTests.TotalPriceSumsBuiltinAndScan`: 항목 hat(가격 20)·scan 하나, `priceOf = e => e.IsScan ? 50 : 20` → `70`; 빈 목록 → `0`.
  - `CharacterContractTests.FitsBudgetEdges`: `FitsBudget(90, 10, 100)` true, `FitsBudget(90, 11, 100)` false, `FitsBudget(120, 0, 100)` false.
  - `AccessoryDatabaseTests.EveryItemHasPrice`: 모든 `Db.Items`의 `price > 0`; `Db.PriceOf(new AccessoryEntry { itemId = "x", source = AccessoryEntry.SourceScan })` == 50; `Db.Find("wings_01").price` == 50, `Db.Find("glasses_01").price` == 10.
  - `AccessoryDatabaseTests.ExportedItemIdsMatchDatabase` 확장: `ItemIds`에 `scanPrice`, `basePoints`, `Item.price` 필드 추가 → 항목별 price가 DB와 같고 `scanPrice == AccessoryDatabase.ScanPrice`, `basePoints == CharacterContract.BasePoints`.
- [ ] **Step 2: 실패 확인** — MCP `refresh_unity` → `run_tests`(EditMode, `Wonju.Tests`). 기대: 컴파일 오류 또는 위 테스트 FAIL.
- [ ] **Step 3: 구현** — 위 Produces 그대로. 빌더에 `static readonly Dictionary<string, int> Prices`(Global Constraints 표 16개)와 `static void ApplyPrices(AccessoryDatabase db)`(표에 없는 itemId는 `Debug.LogError` 후 0, `SetDirty`)를 두고, Build의 `ExportItemIds(db)` 앞과 `ExportMenu`에서 부른다. `ItemIdExport`에 `scanPrice`·`basePoints`·`Item.price`.
- [ ] **Step 4: 내보내기** — MCP `execute_menu_item` `Tools/Character/Export Accessory IDs`. `git diff --stat`: `item_ids.json`·`AccessoryDatabase.asset`만, asset diff는 `price:` 줄만.
- [ ] **Step 5: 통과 확인** — `run_tests` EditMode 전부 PASS, `read_console` Error 0.

### Task 2: 캐릭터 서버 포인트 저장·API·업로드 예산 검사 (3D_Paninting/Server)

**Files:**
- Create: `Server/points.py`
- Modify: `Server/contract.py` (상수·`apply_budget`·`load_prices`), `Server/main.py` (`create_app` :159~, `upload_character` :237 뒤)
- Test: 새 `Server/tests/test_points.py`, 고칠 `Server/tests/test_api_v2.py::test_server_stores_sanitized_json`

**Interfaces:**
- Consumes: Task 1의 `item_ids.json` 필드.
- Produces:
  - `contract.OVER_BUDGET = "OverBudget"`
  - `contract.load_prices(item_ids: dict) -> tuple[Callable[[dict], int], int]` — (항목 → 가격, basePoints). 가격·`scanPrice`·`basePoints`가 없으면 0.
  - `contract.apply_budget(data: dict, price_of, budget: int) -> list[Issue]` — `data["accessories"]`를 앞에서부터 더해 처음 넘는 장식부터 끝까지 버리고(제자리 수정), 버린 것마다 `Issue(OVER_BUDGET, index, ...)`. index는 정리된 목록 안 위치.
  - `points.PointsStore(data_dir: Path)`: `get(id) -> int`(earned, 없으면 0), `add(id, n) -> int`(새 earned), `reset() -> int`(지운 id 수). `data/points.json` = `{"7": {"earned": 35, "updatedAt": "..."}}`, `threading.Lock`, `storage._write_json_atomic`.
  - API: `GET /api/points/{id}` → `{"id", "base", "earned", "total"}` (id 1~99 아니면 400) / `POST /api/points` JSON `{"items":[{"id","add","reason"}]}` → `{"points": {"7": 35}}` / `POST /api/points/reset` → `{"cleared": n}`. 뒤 둘은 `can_manage_scans(request)` 아니면 403, 항목 하나라도 잘못되면 400(아무것도 적립 안 함), items 최대 100개.

- [ ] **Step 1: 실패하는 테스트 쓰기** (`test_points.py`, 픽스처는 `test_api_v2.py`처럼 `create_app(tmp_path, converter=fake_converter)`, 로컬은 `TestClient(app, client=("127.0.0.1", 12345))`)
  - `test_points_default_is_base`: `GET /api/points/7` → `{"id": 7, "base": 100, "earned": 0, "total": 100}`.
  - `test_add_and_reset_from_local`: 로컬 POST `{"items":[{"id":7,"add":15,"reason":"arena"},{"id":7,"add":5}]}` → GET total 120; `POST /api/points/reset` → GET earned 0; 앱을 같은 `tmp_path`로 다시 만들어도 값 유지(reset 전 확인).
  - `test_remote_add_and_reset_forbidden`: 기본 `TestClient(app)`(host `testclient`)로 두 POST → 403, earned 그대로.
  - `test_add_rejects_bad_items`: `add` 0·501, id 0·100, `add` 문자열 → 400, earned 0.
  - `test_upload_drops_over_budget_from_back`: 장식 hat(20)·crown(40)·sword(40)·glasses(10) 업로드 → 저장된 itemId `["hat_01","crown_01","sword_01"]`(합 100 = 예산, 경계 포함), 경고 코드 `["OverBudget"]`; 로컬로 10 적립 후 다시 올리면 4개 모두 저장, 경고 없음.
  - `test_item_ids_without_prices`: 가격 필드 없는 `item_ids.json`을 `tmp_path`에 써서 `create_app(..., item_ids_path=...)` → hat 5개 업로드가 `OverBudget` 없이 통과, `GET /api/points/7` base 0.
  - `test_api_v2.py::test_server_stores_sanitized_json`: 업로드 전에 로컬로 id 8에 20 적립 → 기존 단언 그대로.
- [ ] **Step 2: 실패 확인** — `cd D:/Unity/3D_Paninting/Server && uv run pytest tests/test_points.py -q` → FAIL(404·ImportError).
- [ ] **Step 3: 구현** — `upload_character`에서 header 검사 뒤 `issues += apply_budget(result.data, price_of, base + points.get(character_id))`를 저장 전에.
- [ ] **Step 4: 통과 확인** — `uv run pytest -q` 전체 PASS (Review Focus 1 포함).

### Task 3: 규약·서버 문서 (3D_Paninting)

**Files:**
- Modify: `Contract/CONTRACT.md` (item_ids.json 필드, 예산 규칙, `OverBudget` = 서버 전용), `Server/README.md` (API 3줄, `data/points.json`, 업로드 경고 `OverBudget`)

- [ ] **Step 1:** 두 문서에 Task 1·2의 필드·API·규칙을 적는다 (수치는 Global Constraints 그대로).
- [ ] **Step 2:** `git diff` — 문서 두 개만.

### Task 4: 색칠 앱 포인트 받기·버튼 막기·보내기 경고 (3D_Paninting)

**Files:**
- Create: `Assets/_Project/Scripts/Net/PointsClient.cs`
- Modify: `Assets/_Project/Scripts/Decorate/AccessoryRig.cs` (:72 `CanAdd`, `AddBuiltin`·`AddScan`), `Assets/_Project/Scripts/App/PaintSession.cs` (Awake·Start), `Assets/_Project/Scripts/UI/PaintUI.cs` (`BuildHeader` :204, 장식 버튼 :395~432, `RefreshDecorations` :504, `dialog.Open()` :583), `Assets/_Project/Scripts/UI/SubmitDialog.cs` (`Open`·`ShowConfirm`)

**Interfaces:**
- Consumes: Task 1 `PriceOf`, `TotalPrice`, `FitsBudget`, `BasePoints`; Task 2 `GET /api/points/{id}`.
- Produces:
  - `AccessoryRig.Budget` (`int`, 기본 `CharacterContract.BasePoints`, 바뀌면 `Changed` 호출)
  - `AccessoryRig.TotalPrice` (`int`, `CharacterContract.TotalPrice(items.Select(p => p.Entry), database.PriceOf)`)
  - 버튼 가격: 기본 장식 `definition.price`, 스캔 `AccessoryDatabase.ScanPrice`
  - `bool AccessoryRig.CanAdd(bool scan, int price)` = 기존 개수 조건 && `FitsBudget(TotalPrice, price, Budget)`; 기존 `CanAdd(bool scan)`은 개수만 보는 그대로 둔다(안내 문구용)
  - `PointsClient(AppConfig config)`: `int Budget`(초기 `BasePoints`), `event Action<int> BudgetChanged`(인자 = 증가량, 첫 성공은 0), `IEnumerator Poll()`(5초, 실시간 대기, timeout 3초, `!config.HasValidStudentId`면 요청 안 함, 실패는 값 유지)
  - `SubmitDialog.Open(string warning = null)` → `ShowConfirm(warning)`: warning이 있으면 message에 `UIStyle.Bad`로

- [ ] **Step 1: 구현** — `AddBuiltin`은 `CanAdd(false, definition.price)`, `AddScan`은 `CanAdd(true, AccessoryDatabase.ScanPrice)`로 막는다(이미 넘친 상태에서도 `Remove`는 그대로). `PaintSession.Start`: `points.BudgetChanged += d => { _rig.Budget = points.Budget; if (d > 0) ui.ShowToast($"+{d} 포인트!"); }`, `StartCoroutine(points.Poll())`. `PaintUI`: 헤더에 `포인트 {TotalPrice} / {Budget}` 라벨(`RefreshDecorations`에서 갱신), `_drawerButtons`를 `(IconButton button, bool scan, int price)`로 바꾸고 버튼마다 `{price}P` 라벨, `RefreshDecorations`는 버튼별 `CanAdd(scan, price)`, 안내 줄 우선순위 = `장식은 5개까지` → `스캔은 2개까지` → (회색 버튼이 있으면) `포인트가 모자라요` → 스캔 없음 안내. `dialog.Open(_rig != null && _rig.TotalPrice > _rig.Budget ? "포인트를 넘은 장식은 빠져요" : null)`.
- [ ] **Step 2: 컴파일 확인** — `refresh_unity` → `read_console` Error 0, `run_tests` EditMode PASS.
- [ ] **Step 3: Play 확인** (캐릭터 서버 켜고, config `studentId` 7) — 지시서 확인 절차 1~2: `포인트 0 / 100`, 왕관+날개 → `90 / 100`, 칼(40) 회색 + `포인트가 모자라요`; `curl -X POST 127.0.0.1:8081/api/points -H "Content-Type: application/json" -d "{\"items\":[{\"id\":7,\"add\":50}]}"` → 5초 안에 `/ 150`, `+50 포인트!`, 칼 붙임 → 보내기 성공. 서버 끈 채 Play → `/ 100`, 토스트 없음 (Review Focus 5). Ctrl+Shift+R 뒤에도 예산 그대로 (포인트는 서버 [포인트 초기화]로만).

### Task 5: VR 게임 서버 적립·전송·관제 초기화 (PaintWorld)

**Files:**
- Create: `Assets/_Project/Scripts/Server/PointsReporter.cs`
- Modify: `Assets/_Project/Scripts/Paint/PaintPlayerState.cs` (NetworkVariable 목록 :37~48, `ServerAddSpecialCells` :291, 다운 처리 :361), `Assets/_Project/Scripts/Network/NetworkBootstrap.cs` (`StartNetwork()` 부르기 직전 :98), `Assets/_Project/Scripts/Paint/PaintHud.cs` (`InfoText` :179, VR 갱신 :172, 데스크톱 OnGUI :219), `Assets/_Project/Scripts/Server/ServerConsole.cs` ("물감 초기화" 버튼 :527 옆)

**Interfaces:**
- Consumes: Task 2 `POST /api/points`, `POST /api/points/reset`; `NetworkPlayer.CharacterId`.
- Produces:
  - `PointsReporter.Create(int httpPort)` — 서버·Host에서만 한 번, `DontDestroyOnLoad`, 보낼 주소 `http://127.0.0.1:{httpPort}`
  - `static void PointsReporter.Add(int characterId, int amount, string reason)` — `Instance == null`·`characterId < 1`·`amount <= 0`이면 무시. 대기열 `Dictionary<(int id, string reason), int>`(정적, SubsystemRegistration에서 비움)
  - `void PointsReporter.ResetAll(Action<bool> done)` — 대기열을 먼저 비우고 `POST /api/points/reset`
  - 전송: 10초마다 대기열이 있으면 `{"items":[...]}`(항목당 `add` ≤ 500, 넘는 몫은 남김) POST. 성공 → 보낸 양만 뺌. 4xx → 경고 로그 + 보낸 몫 버림. 네트워크 오류·5xx → 그대로 두고 다음에.
  - `PaintPlayerState` 상수 `PointCellsPerAward = 100`, `PointsPerCellAward = 5`, `PointsPerDown = 10`; `int PointsEarned`(`NetworkVariable<ushort> _pointsEarned`, 서버 쓰기, 아레나 초기화에서 지우지 않음); `void ServerAddPoints(int n)`(`_player.CharacterId < 1`이면 무시, `_pointsEarned` 올리고 `PointsReporter.Add(id, n, "arena")`)

- [ ] **Step 1: 구현** — `ServerAddSpecialCells`: `SpecialActive`가 아닐 때만 `_pointCells += cells`, 100마다 `ServerAddPoints(5)`. 다운: `attacker.State._downs.Value++` 옆에 `attacker.State.ServerAddPoints(PointsPerDown)`. `NetworkBootstrap`: `if (_role != NetworkRole.Client) PointsReporter.Create(config.httpPort);`. `PaintHud.InfoText`: `PointsEarned > 0`이면 ` · 포인트 +{n}` 덧붙이고, 값이 오르면 1.5초 노란색(VR `_info.color`, 데스크톱 `GUI.color`). `ServerConsole`: `[포인트 초기화]` → `Confirm("모든 PC 번호의 포인트를 0으로 되돌릴까요?\n오전·오후 조가 바뀔 때만 누르세요.", () => PointsReporter.Instance?.ResetAll(ok => Debug.Log/LogWarning))`.
- [ ] **Step 2: 컴파일 확인** — `refresh_unity` → `read_console` Error 0. `git status`: `.unity`/`.prefab` 변경 없음.
- [ ] **Step 3: Play 확인** (Unity 사용 중 현황판에 적기) — 캐릭터 서버 켜고 에디터 Host(캐릭터 7) → 경기장에서 칠하기·데스크톱 클라이언트 다운 → HUD `포인트 +N`, 10초 안에 `curl 127.0.0.1:8081/api/points/7`의 earned가 같은 만큼 오름. 에디터 Server 역할 + `-serverIp`를 LAN IP로 둔 경우에도 적립 200 (Review Focus 2: `server.log`에 403 경고 없음). 관제 [포인트 초기화] → earned 0, 색칠 앱 `/ 100`.

### Task 6: AGENTS.md·현황판 마무리 (PaintWorld)

**Files:**
- Modify: `AGENTS.md` (데이터 규약 요약에 가격·예산 한 줄, 서버 API 표에 `/api/points` 줄, 물감총 절에 적립 규칙 한 줄, 관제 패널 [포인트 초기화]), `docs/BOARD.md`, `docs/specs/026-accessory-points.md`(`상태: 완료`, 완료 조건 체크), `docs/event-1218.md`(최종 업데이트 zip에 새 `item_ids.json`·서버 코드 포함 항목)

- [ ] **Step 1:** 위 문서 갱신 (AGENTS.md "끝낼 때" 절차).
- [ ] **Step 2:** 끝 보고 — 바꾼 파일, 지시서와 다른 점(위 6개), 확인 못 한 것(Quest 실기·A PC 배포), 질문.
