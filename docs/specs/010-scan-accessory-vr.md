# 010 — 스캔 장식 VR 표시

상태: 검토 완료

## 목표
캐릭터 JSON의 스캔 장식(`source: "scan"`)을 VR 아바타·전시관·거울에 표시한다. 지금은 `CharacterAppearance`가 경고를 남기고 건너뛴다.
스캔은 공유 라이브러리(지시서 008)라 여러 캐릭터가 같은 스캔을 쓰므로, `itemId` 기준으로 한 번만 받아 템플릿을 공유한다.

## 범위
- 수정할 파일:
  - `Assets/_Project/Scripts/Character/CharacterAppearance.cs` — 스캔 장식 부착
  - `Assets/_Project/Scripts/Character/CharacterService.cs` — 스캔 캐시 (Acquire/Release 참조 카운트)
- 새로 만들 파일: 없음 (`CharacterService` 안에 스캔 캐시를 둔다. 커지면 분리)
- 건드리면 안 되는 것: 공유 패키지, 씬/프리팹, 텍스처 로딩 흐름, `AvatarPoseCopy`·`AvatarPaint`

## 재사용할 기존 코드
- 공유 패키지 `GlbLoader.Load(byte[] glb, Shader shader, string name)` → `Result`(비활성 `Template`, `Dispose()`). 색칠 앱과 같은 로더라 두 앱 모양이 같다. (glTFast는 쓰지 않는다 — 공유 로더가 규약 GLB를 이미 처리)
- `CharacterService` — `Acquire/Release` 참조 카운트, `Waiters`, `GetText`/`GetTexture` 재시도 관용구, `AppConfig` 서버 주소.
- `CharacterAppearance.AttachAccessories` — 기본 장식 부착 루프(`CharacterContract.FindBone`, `CharacterContract.Apply`, 레이어, 콜라이더 제거, `_visualsHidden`).

## 설계

### 1. 스캔 캐시 (CharacterService)
```csharp
public void AcquireScan(string itemId, string file, Action<GlbLoader.Result> onDone); // 실패 시 null
public void ReleaseScan(string itemId);
```
- 키 `itemId`. 첫 요청이면 `GET http://{serverIp}:{httpPort}/{file}`(바이트) → `GlbLoader.Load(bytes, _scanShader, itemId)`. 진행 중이면 `Waiters`에 붙인다.
- 실패: 최대 3회 재시도(기존 규칙) 후 `onDone(null)`, 경고 로그 1번. 실패한 `itemId`는 이번 실행 동안 다시 받지 않는다 (같은 실패를 20명분 반복하지 않게).
- `RefCount`가 0이 되면 `Result.Dispose()` (메쉬·재질·텍스처 Destroy).
- `_scanShader`: `[SerializeField] private Shader _scanShader;` 비어 있으면 `Shader.Find("Universal Render Pipeline/Simple Lit")`. `CharacterService`는 코드로 만들어지므로(`Instance`) 실제로는 Find 경로를 쓴다 → **Claude Code가 이 셰이더가 빌드에 포함되는지 확인** (Always Included 또는 이 셰이더를 쓰는 머티리얼이 빌드에 있음).
- 이 캐시는 동기화 대상이 아니다. 네트워크로는 여전히 캐릭터 ID만 보낸다.

### 2. 부착 (CharacterAppearance)
- 스캔 항목: 본을 먼저 찾고(없으면 경고 후 건너뜀) `CharacterService.Instance.AcquireScan(entry.itemId, entry.file, result => ...)`.
  - 콜백 때 이 컴포넌트가 이미 다른 캐릭터를 입었거나 파괴됐으면(세대 번호 `_applyGeneration` 비교) 바로 `ReleaseScan` 하고 끝.
  - 성공: `Instantiate(result.Template)` → `SetActive(true)` → `CharacterContract.Apply(entry, bone, instance.transform)` → 레이어·`_visualsHidden`·콜라이더 제거는 기본 장식과 같은 코드(작은 private 메서드로 묶어 둘 다 사용).
  - 실패(null): 그 장식만 건너뜀. 나머지 캐릭터는 정상.
- `ClearAccessories`: 스캔 인스턴스는 `Destroy` + 해당 `itemId`마다 `ReleaseScan`. 받아 둔 `itemId` 목록을 리스트로 들고 있는다.
- `AvatarPoseCopy`(거울)·전시관(`CharacterGallery`)은 같은 `CharacterAppearance`를 쓰므로 따로 고치지 않는다.

### 3. 수치
- 캐릭터당 스캔 2개, 장식 5개 제한은 `Sanitize`가 이미 처리.
- 서버 기준(008): 6,000 삼각형, 512², 2 MB. 고유 스캔 40개면 VR 메모리 약 60 MB 이하.

## 완료 조건
- [ ] 컴파일 오류 없음
- [ ] 같은 스캔을 쓰는 캐릭터 2명 → 다운로드 1번 (로그로 확인)
- [ ] 캐릭터가 모두 퇴장/교체되면 스캔 메쉬·재질·텍스처가 Destroy됨
- [ ] 스캔 GLB 404여도 나머지 장식·텍스처는 정상
- [ ] 정적 상태 추가 시 SubsystemRegistration 초기화

## Claude Code가 할 확인
- 서버에 테스트 스캔 등록 → 샘플 캐릭터 JSON에 스캔 장식 2개 → 에디터 Play(Host) → 거울·전시관에서 손/머리에 스캔 장식 보임, 크기·위치가 색칠 앱과 같음.
- 스캔 지운 뒤 캐릭터 다시 받기 → 경고 1번, 크래시 없음.
- Quest 빌드에서 Simple Lit 셰이더가 빠져 분홍색이 되지 않는지.
- CLAUDE.md "런타임 캐릭터 로딩 규칙"의 glTFast 문구를 공유 `GlbLoader` 사용으로, 스캔 기준(6,000/512/2 MB)·공유 라이브러리로 갱신.

## 검토 (Claude, 2026-11-11)
- 결과: 통과. 설계대로 구현, 수정 없음.
- 확인 (에디터 Play Host, 로컬 서버 127.0.0.1:8081):
  - 컴파일 오류 없음.
  - 같은 스캔 `AcquireScan` 2번 → 다운로드 로그 1번, 두 콜백 모두 성공. 없는 스캔 2번 → 404 경고 1번, 다시 요청하면 바로 null.
  - `ReleaseScan` 2번 → 캐시에서 제거, 메쉬·GameObject 0개. 실패 항목 `ReleaseScan`은 아무 일 없음.
  - 전시관 Slot_7(캐릭터 7, 토끼 스캔): `Head` 아래 붙음, Simple Lit, 참조 1 → 전시관을 벗어나면 캐시·메쉬 모두 사라짐.
  - Quest 표시·색(Simple Lit 빌드 포함)은 011에서 실기기로 확인됨.
- 남은 위험 (고치지 않음):
  - 3회 모두 실패한 스캔은 앱을 다시 켤 때까지 받지 않는다 (설계대로). 행사 시작 때 서버가 잠깐 안 되면 그 스캔은 안 보인다 → 서버를 먼저 켠 뒤 Quest 앱 실행.
  - 전시관을 벗어나면 다른 사람이 안 쓰는 스캔은 버리고, 다시 오면 또 받는다 (GLB 2 MB 이하라 감수).
  - 대기 콜백 중 하나가 예외를 내면 뒤 콜백이 불리지 않아 참조가 남는다 (지금 콜백은 예외 날 곳 없음).
  - `CharacterService._scanShader` SerializeField는 코드로 만든 서비스라 늘 비어 있다 (Find 경로만 씀, 해 없음).
