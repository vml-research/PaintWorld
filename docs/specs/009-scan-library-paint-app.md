# 009 — 스캔 공유 라이브러리: 색칠 앱 (내려받기 + 꾸미기 서랍)

상태: 검토 완료

## 목표
색칠 앱에서 학생이 **꾸미기 모드**로 바꾸면, 기본 장식과 서버의 공유 스캔 장식(썸네일 격자)이 서랍에 보이고 눌러서 캐릭터에 단다.
스캔은 서버(지시서 008)에서 5초마다 목록을 받아 새 것만 GLB를 내려받는다. 행사 중 운영자가 새로 스캔하면 학생 PC에 바로 나타난다.

현재 상태: `AccessoryRig`·`DecorateController`(달기·옮기기·돌리기·크기·되돌리기 로직)는 있지만 **꾸미기 모드 전환·서랍 UI·`ScanLibrary`가 없고 씬에도 연결되어 있지 않다**. 이 지시서가 그 빈칸을 채운다.

이 지시서는 **페인팅 툴 저장소 `D:/Unity/3D_Paninting`** 의 색칠 앱 스크립트만 고친다 (AGENTS.md: 지시서가 명시할 때만 고침 → 여기서 명시).
선행: 지시서 008 (`GET /api/scans`의 `name`·`thumb`).

## 범위
- 수정할 파일 (모두 `D:/Unity/3D_Paninting/` 기준):
  - `Assets/_Project/Scripts/UI/PaintUI.cs` — 모드 전환 버튼, 꾸미기 서랍, 선택 장식 조작 막대
  - `Assets/_Project/Scripts/App/PaintSession.cs` — `ScanLibrary` 시작, `rig.ScanResolver` 연결, 회차 초기화 때 꾸미기도 초기화
  - `Assets/_Project/Scripts/Decorate/DecorateController.cs` — `ResetSession()`(장식 모두 빼고 되돌리기 비움) 추가만
- 새로 만들 파일:
  - `Assets/_Project/Scripts/Net/ScanLibrary.cs`
- 건드리면 안 되는 것: 공유 패키지(`GlbLoader`, `CharacterContract`), `AccessoryRig`의 배치 규칙, 업로드(`TextureUploader`), `.unity`/`.prefab`/`.asset` (씬 연결은 Claude Code)

## 재사용할 기존 코드
- `Packages/com.wonju.character-shared/Runtime/Contract/GlbLoader.cs` — `GlbLoader.Load(byte[] glb, Shader shader, string name)` → `Result`(비활성 `Template`, `Dispose()`).
- `Assets/_Project/Scripts/Decorate/AccessoryRig.cs` — `ScanResolver`(Func<string,(GameObject template,string name)?>), `CanAdd(bool scan)`, `Database.definitions`(`displayName`, `icon`), `Changed` 이벤트, `Selected`, `ScanCount`.
- `Assets/_Project/Scripts/Decorate/DecorateController.cs` — `AddBuiltin`, `AddScan(itemId, file, name, template)`, `RotateSelected(yawSteps, tiltSteps)`, `ScaleSelected(steps)`, `ResetSelected`, `RemoveSelected`, `Undo/Redo`, `CanUndo/CanRedo`, `HistoryChanged`, `InputEnabled`.
- `Assets/_Project/Scripts/Painting/PaintController.cs` — `InputEnabled`, `Undo/Redo`.
- `Assets/_Project/Scripts/Net/AppConfig.cs` — `serverUrl`.
- `Assets/_Project/Scripts/Net/TextureUploader.cs` — `UnityWebRequest` 코루틴 관용구.
- `Assets/_Project/Scripts/UI/UIKit.cs`·`PaintUI.ToolButton`·`IconButton` — 버튼·패널 만드는 방식 그대로 (코드로 UI 생성).

## 설계

### 1. `ScanLibrary` (MonoBehaviour, `Wonju.PaintApp` 네임스페이스)
```csharp
public class ScanLibrary : MonoBehaviour
{
    public sealed class Item { public string ItemId, File, Name; public Texture2D Thumb; public GameObject Template; }
    [SerializeField] Shader scanShader;              // URP Simple Lit — 직접 참조해야 빌드에 포함됨
    [SerializeField] float pollSeconds = 5f;
    public IReadOnlyList<Item> Items { get; }        // 서버 목록 순서, Template 준비된 것만
    public int Max { get; }                          // 서버 응답 max (기본 40)
    public event Action Changed;                     // 목록·썸네일이 바뀌면
    public void Begin(AppConfig config);             // PaintSession.Start에서 호출, 폴링 코루틴 시작
    public (GameObject template, string name)? Resolve(string itemId);  // rig.ScanResolver에 연결
}
```
- 폴링: `GET {serverUrl}/api/scans` (JsonUtility용 `[Serializable]` 응답 클래스, 필드 `scans[]{itemId,file,thumb,name}`, `max`).
- 새 `itemId`만: `GET {serverUrl}/{file}` 바이트 → `GlbLoader.Load(bytes, scanShader, itemId)` → `Template`를 `ScanLibrary` 자식으로 (비활성 유지). 썸네일 `thumb`가 있으면 `UnityWebRequestTexture.GetTexture`. 한 번에 하나씩 받는다 (학생 PC 20대가 동시에 몰려도 서버 부하 분산).
- 실패: 같은 항목은 다음 폴링에서 다시, **3번** 실패하면 그 항목은 이번 실행 동안 건너뛰고 `Debug.LogWarning` 1번.
- 서버 목록에서 사라진 항목(운영자가 지움): `Items`와 서랍에서 뺀다. 템플릿은 이미 달린 장식이 메쉬·재질을 공유하므로 **즉시 Dispose하지 않고** `OnDestroy`에서 모두 Dispose.
  - `shortcut: 지운 스캔의 메쉬가 앱 종료까지 메모리에 남음, 스캔 40개 × 수 MB라 허용. 행사 하루 이상 켜 두면 회차 초기화 때 미사용분 정리로 바꿀 것.`
- 서버 연결이 끊겨도 받아 둔 목록은 유지.

### 2. 꾸미기 모드 (PaintUI)
- 툴바 맨 위에 모드 전환 두 버튼 **[색칠] [꾸미기]** (지금 모드 강조).
  - 꾸미기: `PaintController.InputEnabled = false`, `DecorateController.InputEnabled = true`, 붓 도구·크기·팔레트 숨김, 서랍·조작 막대 보임. 색칠은 반대.
  - 되돌리기·다시하기 버튼은 지금 모드의 컨트롤러로 보낸다 (`DecorateController.HistoryChanged`로 활성 상태 갱신).
- **서랍** (화면 오른쪽 세로 패널, 폭 약 320 px): 탭 **[장식] [스캔]**.
  - 장식 탭: `rig.Database.definitions`마다 아이콘 + `displayName` 버튼 → `decorate.AddBuiltin(def)`.
  - 스캔 탭: `ScanLibrary.Items` 썸네일 격자(3열, 칸 88 px, 썸네일 없으면 이름 첫 글자) + 이름 → `decorate.AddScan(item.ItemId, item.File, item.Name, item.Template)`. `ScanLibrary.Changed`에 다시 그림.
  - 막힘 표시: `rig.CanAdd(false)`가 false면 모든 버튼 흐리게 + "장식은 5개까지"; 스캔 탭은 `rig.CanAdd(true)`가 false면 "스캔은 2개까지". `rig.Changed`에 갱신.
  - 스캔이 0개면 "아직 스캔한 물건이 없어요".
- **선택 장식 조작 막대** (`rig.Selected != null`일 때 화면 아래 가운데, 팔레트 자리): [← 돌리기] [돌리기 →] [기울이기] [작게] [크게] [처음 자리] [빼기].
  - 돌리기: `RotateSelected(∓1, 0)`, 기울이기: `RotateSelected(0, 1)`, 작게/크게: `ScaleSelected(∓1)`, 처음 자리: `ResetSelected()`, 빼기: `RemoveSelected()`.
  - 크기 버튼은 `rig.CanScale(rig.Selected, ±1)`로 활성/비활성.
- 서랍·막대 위에서는 `EventSystem.current.IsPointerOverGameObject()`로 꾸미기 입력이 안 먹게 (DecorateController가 이미 EventSystems를 쓰면 그대로 둔다).
- 시작 모드는 색칠. 회차 초기화(`PaintSession.ResetRound`)는 색칠 모드로 돌리고 `DecorateController.ResetSession()` 호출.

### 3. PaintSession
- `[SerializeField] ScanLibrary scans; [SerializeField] AccessoryRig rig; [SerializeField] DecorateController decorate;`
- `Start`: `scans.Begin(config)`, `rig.ScanResolver = scans.Resolve`.
- `ResetRound`: 위 2번.
- 업로드 JSON(`BuildCharacter`)은 그대로 — 이미 `rig.Items`의 `Entry`를 넣는다.

### 4. Claude Code가 할 연결 작업 (Codex는 하지 않음)
- `PaintApp.unity`에 `AccessoryRig`(database = 공유 패키지 `AccessoryDatabase.asset`, characterRoot, canvas), `DecorateController`(rig, canvas, viewCamera, orbit, outline), `ScanLibrary`(scanShader = `Universal Render Pipeline/Simple Lit`) 배치 후 `PaintSession`·`PaintUI` 필드 연결.
- 이 MCP는 JobExperienceWorld 에디터에 붙어 있으므로, 3D_Paninting 프로젝트를 열어 MCP를 다시 붙이거나 사용자에게 연결을 부탁한다.

## 완료 조건
- [ ] 컴파일 오류 없음 (3D_Paninting 프로젝트)
- [ ] 정적 필드 없음 (있으면 SubsystemRegistration 초기화)
- [ ] `ScanLibrary`가 만든 메쉬·재질·텍스처(썸네일 포함)를 `OnDestroy`에서 모두 Destroy/Dispose
- [ ] 메인 스레드 블로킹 없음 (코루틴), 서버 주소 하드코딩 없음 (`config.serverUrl`)

## Claude Code가 할 확인
- 서버에 샘플 스캔 2~3개 (`tools/make_test_scans.py`) → 색칠 앱 Play → 꾸미기 → 스캔 탭에 썸네일, 눌러서 달기, 3번째 스캔은 막힘.
- 보내기 → 서버 `characters/{id}.json`에 `source: "scan"` 항목 2개 유지 (`warnings` 없음).
- 서버 PC에서 스캔 하나 지우기 → 5초 안에 서랍에서 사라짐, 이미 단 장식은 화면에 남음.
- 회차 초기화(Ctrl+Shift+R) → 장식 모두 빠지고 색칠 모드.
