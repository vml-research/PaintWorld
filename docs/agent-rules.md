# AGENTS.md — Claude Code·Codex 공용 규칙

항상 한국어로 대답·보고할 것. 코드, 명령어, 경로, 오류 메시지는 원문 그대로 둔다.

이 파일이 이 저장소의 **유일한 규칙 문서**다. Codex는 이 파일을 직접 읽고, Claude Code는 `CLAUDE.md`의 `@AGENTS.md`로 읽는다. 규칙·구조가 바뀌면 이 파일만 고친다. 이 파일과 `CLAUDE.md`는 git에 올리지 않는다(`.gitignore`, 로컬 전용). 대신 다른 PC용 사본 `docs/agent-rules.md`를 git에 둔다 — 이 파일을 고치면 `Copy-Item AGENTS.md docs/agent-rules.md`로 사본도 덮어쓴다. 새 PC 준비는 `docs/dev-setup.md`. 사람용 설명은 `README.md`.

## 작업 방식 (Claude Code + Codex)

두 에이전트는 **같은 일을 할 수 있다**: 설계, 지시서 작성, 구현, Unity 에디터 작업(MCP — 씬·프리팹, 컴파일 확인, Play 테스트), 검토, 커밋. 무엇을 누가 하는지는 **`docs/BOARD.md` 현황판**으로 서로 확인한다.

### 시작할 때
1. `docs/BOARD.md`를 읽는다. "진행 중"에 있는 다른 에이전트의 작업 범위(파일·씬)와 겹치면 시작하지 말고 사용자에게 묻는다.
2. "진행 중" 표에 한 줄 쓴다: 작업, 담당(`Claude`/`Codex`), 시작 날짜, 범위(건드릴 파일·씬).
3. 지시서 작업이면 지시서의 `상태: 진행 중`, `담당:`을 자기로 바꾼다.

### 작업 크기
- 큰 작업(여러 파일, 설계 결정 필요)은 `docs/specs/NNN-slug.md` 지시서로 쓴다 (`TEMPLATE.md`, 번호 = 가장 큰 번호 + 1, 세 자리). 설계에 사용자 결정이 필요하면 쓰기 전에 묻는다. 지시서를 쓰면 현황판 "대기"에 올린다.
- 작은 작업은 지시서 없이 현황판 한 줄로 충분하다.

### "다음 작업 진행해줘"
`docs/specs/`에서 `상태: 대기`이고 `담당:`이 자기 또는 `누구나`인 지시서 중 번호가 가장 작은 것을 한다. 없으면 "대기 중인 작업 없음"이라고 답하고 끝낸다.

### 상태 흐름
- 기본: `대기` → `진행 중` → `완료`. 구현한 에이전트가 스스로 확인한 뒤 `완료`로 바꾼다.
- 검토가 필요할 때(지시서 `검토: 필요`, 또는 사용자가 요청): `진행 중` → `구현 완료` → `검토 완료`. 검토는 구현하지 않은 에이전트가 한다 (사용자가 시킬 때).
- 예전 지시서의 `구현 완료`/`검토 완료`는 그대로 둔다.

### 스스로 확인
- Unity MCP: `refresh_unity` → `read_console`(Error)로 컴파일 확인. 필요하면 Play 테스트.
- `git status` / `git diff`: 범위 밖 변경이 없는가, `.unity`/`.prefab`/`.asset`을 건드렸다면 의도한 것인가, 아래 코딩 규칙(서버 권한, 정적 상태 초기화, 머티리얼·텍스처 Destroy, 하드코딩 IP 없음).

### 끝낼 때
1. 현황판 "진행 중"에서 줄을 지우고 "최근 완료"에 올린다 (10개 유지).
2. 현황판 "인계 기록" 맨 위에 쓴다: 한 일 / 남은 일 / 주의 (각 한 줄, 20개 넘으면 오래된 것 삭제).
3. 규칙·구조가 바뀌었으면 이 파일(AGENTS.md)을 갱신하고 `docs/agent-rules.md` 사본도 덮어쓴다.
4. 사용자에게 끝 보고: ① 바꾼 파일 (한 줄 설명씩) ② 지시서와 다르게 한 점과 이유 ③ 확인하지 못한 것 / 위험 ④ 질문 (없으면 "없음").

### 문서 점검 (`/doc-sync`)
사용자가 "문서 점검"을 시키면 (Claude는 전역 `/doc-sync`가 이 절을 찾아 따름, Codex는 이 절을 직접 따름):
1. 대상: 이 파일, `3D_Paninting/README.md`·`Server/README.md`·`Server/worker/README.md`·`Contract/CONTRACT.md`, `docs/BOARD.md`. 지시서는 `대기`·`진행 중`만 (완료된 지시서는 기록이라 고치지 않는다).
2. 최근 커밋·인계 기록에서 바뀐 기능(삭제·이름 변경·수치 변경)을 뽑고, 문서에 남은 예전 이름·수치를 검색한다.
3. 문서에 적힌 수치·클래스·필드·경로·메뉴 이름을 코드와 대조한다 (빌더 상수는 `WorldBuilder`가 컴포넌트 기본값을 덮어쓰니 빌더 값을 본다). 없는 파일·이름은 지운다.
4. 미정 사항·체크리스트 중 이미 결정·완료된 것은 사용자에게 확인한 뒤 체크한다.
5. 문서만 고친다 (코드가 문서와 다르면 코드를 고치지 말고 끝 보고에 질문으로 남긴다). 규약(CONTRACT.md)이 다르면 고치기 전에 묻는다.
6. 끝 보고: 고친 곳(파일·한 줄 이유), 대조하지 못한 문서, 코드 쪽 의심. 현황판 "최근 완료"에 한 줄. 커밋은 사용자가 시킬 때만.

### 같이 일할 때 지킬 것
- **Unity 에디터는 한 번에 한 에이전트만** 쓴다 (Play·씬 저장·`WorldBuilder` 충돌 방지). 쓰는 동안 현황판 진행 중 메모에 "Unity 사용 중"이라고 적는다.
- 커밋·푸시는 사용자가 요청할 때만, 자기 작업 파일만 커밋한다. 다른 에이전트의 미커밋 변경을 되돌리거나 덮어쓰지 않는다.
- 서로를 실행하지 않는다 (Claude는 `codex exec`를 호출하지 않고, Codex도 Claude를 호출하지 않는다). 각 에이전트는 사용자가 직접 시킨다.
- 범위 밖 변경·"하는 김에" 리팩터는 하지 않는다. 지시서가 애매하면 가장 작은 안전한 쪽으로 하고 끝 보고에 질문으로 남긴다.
- 페인팅 툴 저장소 `D:/Unity/3D_Paninting`은 작업 범위에 있을 때만 고친다.
- 예전 Codex 결과 기록은 `Library/Codex/`(git 무시)에 남아 있다. 이제 인계는 현황판 "인계 기록"으로 한다.

## 프로젝트 개요

대학교 직업 체험 프로그램용 **Meta Quest VR 멀티플레이 앱**.

1. 참가자가 PC의 페인팅 툴(별도 Unity 앱)에서 자기 캐릭터의 텍스처를 칠하고 장식을 붙인다.
2. 결과물(PNG + JSON)이 로컬 서버 PC에 업로드된다.
3. 각 Quest의 VR 앱이 서버에서 캐릭터 데이터를 받아 적용하고, 같은 월드에서 멀티플레이한다.

**앱은 행사 전에 한 번만 빌드·설치한다.** 캐릭터는 런타임에 다운로드하므로 참가자마다 재빌드하지 않는다.

## 내 담당 범위

VR 앱(이 저장소)과 페인팅 툴(저장소 `D:/Unity/3D_Paninting`) 모두 내 담당이다. 두 저장소는 같은 폴더에 나란히 둔다.

- ✅ VR 월드(씬, 환경, 스폰 포인트, 인터랙션)
- ✅ 멀티플레이 네트워크 (서버/클라이언트, 플레이어 동기화)
- ✅ 런타임 캐릭터 로딩 (텍스처 적용 + 장식 부착)
- ✅ 빌드 자동화 및 Quest 여러 대 배포
- ✅ 서버 PC 운영 (캐릭터 서버는 `3D_Paninting/Server`. Unity 있는 PC는 `Tools/Server/Server Control` 창, 서버 PC는 빌드된 `서버_관제.bat` 관제 앱으로 실행. 서버 PC 갱신은 `data/` 없는 `Builds/Dist/PaintWorldServer_update.zip`으로 덮어씀 — `docs/server-pc-setup.md`)
- ✅ 페인팅 툴 (`3D_Paninting`): PC 색칠 앱, 캐릭터 서버(`Server/`), 공유 패키지(`Packages/com.wonju.character-shared`), 규약(`Contract/`). 색칠 앱 기능은 그 저장소에서 만들고, 이 저장소에는 VR 쪽 코드만 둔다.

## 시스템 구조

```
[페인팅 툴 PC]  --HTTP POST-->  [서버 PC]  <--HTTP GET--  [Quest 앱 xN]
  (3D_Paninting)                 - 캐릭터 파일 서버            - 텍스처 적용
                                 - NGO 게임 서버               - 장식 부착
                                         <--- NGO (UDP) --->   - 플레이어 동기화

모두 행사용 전용 공유기 1대에 연결 (인터넷 불필요, 학교 Wi-Fi 사용 안 함)
```

### 네트워크 결정 사항

- **전용 공유기 사용.** 대학교 Wi-Fi는 클라이언트 격리로 기기 간 통신이 막힐 수 있으므로 사용하지 않는다.
- 서버 PC는 공유기에서 **DHCP 고정 할당(IP 예약)** 을 한다. 예: `192.168.50.100`
- 멀티플레이: **Unity Netcode for GameObjects (NGO) + Unity Transport**, 서버 PC가 Dedicated Server(또는 Server 모드) 역할. Quest는 모두 Client.
- Unity Relay / Lobby 등 인터넷이 필요한 서비스는 사용하지 않는다.
- 서버 IP/포트는 **하드코딩 금지**. 설정 파일에서 읽는다 (아래 "설정" 참고).
- 지금 배치 (2026-11-18, 상세 `docs/server-pc-setup.md`): 서버 = A PC(ASUS 공유기 `192.168.50.100`, 게임 서버 + 캐릭터 서버 + Blender, `서버_관제.bat`), Quest는 ASUS Wi-Fi. 학생 PC 20대는 다른 공간의 학교망이라 ASUS 바깥 주소 `10.50.119.78:8081`(포트포워딩 TCP 8081)로 업로드. AI 작업기(TRELLIS)는 개발 PC에서 돌리고 A PC와 **Tailscale**로 잇는다(WSL 미러 모드, TCP 8090).

## 데이터 규약 (페인팅 툴 ↔ VR 앱)

**정본은 페인팅 툴 저장소(`D:/Unity/3D_Paninting`)의 `Contract/CONTRACT.md`** (샘플: `Contract/samples/`). 아래는 요약이며, 다르면 정본을 따른다. 규약을 바꾸면 CONTRACT.md·samples·양쪽 검증 코드(공유 패키지 C#, `Server/contract.py`)를 함께 고치고 VR 앱과 색칠 앱 모두에서 확인한다.

캐릭터 1명 = `{id}.png` + `{id}.json`. `id`는 1 이상 정수 = 학생 PC 번호.

### 텍스처 (`{id}.png`)
- 모든 캐릭터가 **같은 모델, 같은 UV 레이아웃**을 사용한다.
- 해상도: **1024×1024** (최대 2048). PNG, sRGB.

### 장식 정보 (`{id}.json`)
```json
{
  "id": 7,
  "name": "민수",
  "texture": "7.png",
  "accessories": [
    { "itemId": "hat_01", "bone": "Head",
      "pos": [0, 0.12, 0], "rot": [0, 0, 0], "scale": 1.0 }
  ]
}
```
- `name`: 별명 1~8자 (필수, 페인팅 앱 보내기 창에서 입력, 비우면 `{id}번`).
- `body.build`: 체형 −1(가늘게)~1(두툼하게), 없으면 0. 공유 `Character.prefab` 메시의 블렌드셰이프 `Slim`·`Chubby`를 `CharacterBody.Apply`로 적용(VR은 `CharacterAppearance`, 관절은 그대로).
- `itemId`: 장식 프리팹 ID. **장식 프리팹은 VR 앱 안에 미리 포함**되어 있고, 페인팅 툴과 같은 ID 목록을 공유한다 (`AccessoryDatabase` ScriptableObject). 현재 ID 29개(정본 `3D_Paninting/Contract/item_ids.json`, 표는 `Contract/CONTRACT.md` "기본 장식 ID"): 지시서 019의 16개 + 강아지 귀·산타 모자·루돌프·강아지/여우 꼬리·목도리·사탕 지팡이·풍선·꽃·아이스크림·천사/악마/나비 날개. 모두 3D_Paninting의 Blender 장식 파이프라인으로 만든 모델이다(2026-12-15, `AccessoryPlaceholderBuilder`·Daniel 아틀라스 삭제, 가격 정본은 에디터 `AccessoryPrices`, 내보내기는 `AccessoryIdExporter` = `Tools/Character/Export Accessory IDs`). VR 앱은 공유 패키지의 `AccessoryDatabase`·장식 프리팹을 그대로 쓴다 (아래 "공유 패키지").
- 장식 코인 (지시서 026, 화면 이름 "코인", API·필드는 `points` 그대로): 장식마다 가격(`AccessoryDatabase.Definition.price`, 정본 `AccessoryPrices` → `item_ids.json`의 `price`·`scanPrice`·`basePoints`), 스캔 50. 붙인 장식 값의 합 ≤ 예산 = 기본 100(`CharacterContract.BasePoints`) + PC 번호별 경기장 적립(캐릭터 서버 `data/points.json`). 색칠 앱이 막고, 서버가 업로드 때 앞에서부터 더해 넘는 장식부터 버림(`OverBudget`). **VR 앱은 예산을 검사하지 않는다.** 가격만 바꾸면 `Tools/Character/Export Accessory IDs`.
- `bone`: 캐릭터 리그의 본 이름 (Transform 이름 그대로). 규약 본: `Head`, `Chest`, `Hips`, `Left_Hand_Socket`, `Right_Hand_Socket` (공유 캐릭터 리그에 모두 있음).
- `pos` / `rot`: 해당 본 기준 로컬 위치(m) / 오일러 각도(도). `scale`: 균일 스케일.
- 한 캐릭터당 장식 최대 개수: 5개 (Quest 성능 고려). 초과분은 무시하고 경고 로그.
- 알 수 없는 `itemId`나 `bone`은 **크래시 없이 건너뛰고** 경고 로그만 남긴다.

### 공유 패키지 (`com.wonju.character-shared`)
- 페인팅 툴 저장소의 `Packages/com.wonju.character-shared`를 `Packages/manifest.json`에서 `file:../../3D_Paninting/...`로 참조한다 → **두 저장소를 같은 폴더에 나란히 둔다** (빌드 PC·서버 PC 모두).
- 캐릭터 모델(`Runtime/Prefabs/Character.prefab`, 셰이더 `Wonju/CharacterPaint`), 장식 프리팹·`AccessoryDatabase`, 규약 코드(`CharacterData`, `CharacterContract.Sanitize/Apply/FindBone`)를 VR 앱도 그대로 쓴다. 패키지는 두 앱이 함께 쓰므로, 바꿀 때는 `3D_Paninting`에서 고치고 VR 앱과 색칠 앱 모두 확인한다.
- VR 아바타: 플레이어 프리팹 아래 `Avatar`(Character 인스턴스) + `AvatarBody` — 동기화된 머리 위치를 따라 몸 전체를 발 높이에 세우고 머리 yaw로 돌리며, 머리-발 높이에 맞춰 루트 스케일을 조절한다. 내 아바타는 내 눈에 숨기고 거울로 확인.
  - `AvatarAnimator`(코드 애니메이션, 클립 없음): 팔 두 본 IK가 동기화된 손을 따라가고(추적 안 되면 내린 자세), 발 속도로 걷기·공중이면 다리 모으기, 머리 위아래. 서버에서도 돌아 판정이 보이는 자세와 같다. 거울 아바타에는 없고, 대신 `AvatarPoseCopy`(CharacterPreview가 실행 시 붙임)가 내 아바타의 본 로컬 회전을 그대로 복사한다(거울 공간이 z 반전이라 그대로 비친 자세).
  - `AvatarHitboxes`: 본에 붙는 물감 판정 콜라이더(머리 구 + 몸통·팔·다리 캡슐), 레이어 `PaintHitbox`는 어떤 레이어와도 충돌하지 않아 레이에만 걸린다.
  - 데스크톱 클라이언트는 손 위치를 눈 기준 오프셋으로 보낸다(`NetworkPlayer.DesktopRightHand`).

### 스캔 장식 (실물 스캔 → 장식)

참가자가 실물을 **휴대폰으로 사진 찍어 `/scan` 페이지에 올리면** 서버가 GPU PC의 AI(TRELLIS.2)로 3D 모델을 만들어 장식으로 쓸 수 있다 (아래 "사진 생성(011)"). GLB 직접 업로드도 남아 있다. 이 장식은 앱에 미리 포함되지 않으므로 **런타임에 GLB로 다운로드**한다.

```json
{ "itemId": "scan_ab12", "source": "scan", "file": "scans/ab12.glb",
  "bone": "Head", "pos": [0, 0.15, 0], "rot": [0, 0, 0], "scale": 1.0 }
```
- `source`: `"builtin"`(기본값, 생략 가능) 또는 `"scan"`. `"scan"`이면 `file` 경로의 GLB를 서버에서 받아 로드한다.
- 업로드한 파일(GLB·USDZ·OBJ·FBX)과 AI 생성 후보는 모두 서버 PC의 변환 파이프라인(`3D_Paninting/Server/tools/convert_scan.py`, Blender 커맨드라인)에서 **GLB로 변환 + 경량화**한 뒤 `scans/`에 저장한다.
- 경량화 기준 (변환 단계에서 강제):
  - 삼각형 **2,000개 이하**, 감량 목표 **1,500개** (Blender Decimate, 공유 라이브러리라 기기당 최대 40종)
  - 텍스처 **1장, 512×512 이하**
  - GLB 파일 **2MB 이하**
  - 단위 m, 피벗은 바운딩박스 중심, 최대 길이 0.5m 초과 시 축소
- 한 캐릭터당 스캔 장식 최대 **2개**.
- 변환/검증에 실패한 스캔은 서버에 등록하지 않는다 (VR 앱까지 오지 않게 한다).
- 사진 생성(011): `/scan`에서 JPG/PNG 1장(20MB 이하) → 원격 TRELLIS.2 작업기에서 시드 3개 → 기존 Blender 변환·검사 → 운영자가 후보 하나를 골라 등록. `3D_Paninting/Server/worker/trellis_worker.py`는 GPU PC WSL의 TRELLIS venv에서 따로 실행하며, 서버는 `TRELLIS_WORKER_URL`·`TRELLIS_WORKER_TOKEN` 환경 변수로 연결한다. 선택 대기도 라이브러리 40개 상한에 포함하며 30분 뒤 버린다. 설치·실장비 확인은 `3D_Paninting/Server/worker/README.md`.

### 서버 API (`3D_Paninting/Server`, 상세: `3D_Paninting/Server/README.md`)
| 메서드 | 경로 | 설명 |
|---|---|---|
| POST | `/api/character` | multipart: `id`, `json`(규약 JSON 문자열, `id` 일치 필수), `file`(PNG 1024/2048). 저장할 때마다 `version` +1. 규약 위반 장식은 버리고 `warnings`로 알림, 헤더(id/name/texture) 위반은 400 — 페인팅 앱이 호출 |
| GET | `/api/characters` | `{"characters": [{id, name, version, updatedAt, png, json}]}` — VR 선택 패널이 5초마다 확인, `version`이 오르면 다시 받음 |
| GET / POST | `/api/points/{id}` → `{id, base, earned, total}` / POST `/api/points` JSON `{"items":[{id, add 1~500, reason}]}`·POST `/api/points/reset` | 장식 포인트: 색칠 앱이 5초마다 읽음 / 적립·초기화는 127.0.0.1만(그 외 403), 게임 서버 `PointsReporter`가 10초마다 보냄 |
| GET | `/characters/{id}.json`, `/characters/{id}.png` | 최신 파일 (VR은 `?v={version}`을 붙여 요청) |
| POST | `/api/scans` → GET `/api/scans/jobs/{jobId}` | 스캔 원본 업로드 → Blender 변환 작업 상태 |
| POST / GET | `/api/scans/photo`, `/api/scans/worker`, `/api/scans/jobs/{jobId}/candidates/{k}.png`, POST `…/choose`·`…/discard` | 사진 생성 접수·작업기 연결 상태·후보 미리보기·선택/버리기. 미설정은 사진 업로드만 503, 기존 GLB 업로드 유지 |
| GET / DELETE | `/api/scans` (`{scans, max: 40, canManage}`), `/scans/{파일}.glb`·`.png`, DELETE `/api/scans/{itemId}` | 공유 스캔 목록(이름·썸네일) / GLB·썸네일 / 삭제(서버 PC에서만). POST는 form `name`(1~12자)+`file`, 40개 차면 409. 변환 전 청소(조각·바닥 판 제거, 작은 구멍 메우기) |
| GET | `/scan`, `/api/health` | iPad 스캔 업로드 페이지 / 연결 확인 |
| GET | `/download`, `/download/assets/{name}`, `/download/PaintApp_{n}.zip`, `/download/PaintApp_base.zip`, `/download/GameClient_{n}.zip` | 049 학생 PC용 런처·앱 다운로드 페이지(PC 번호 공통 선택, 공개 자산은 download.css·download.js·paint.jpg·game.jpg) / 색칠 앱 받기 (PC 번호 n·서버 주소가 config.json에 들어간 zip, 빌드는 `3D_Paninting/Builds/PaintApp`. 학생은 `색칠앱_시작.bat`으로 켜면 `/api/paintapp` version이 바뀔 때 base zip을 받아 자동 업데이트, config·Backups 유지) / 게임(PC) 받기(지시서 022, `PaintWorld/Builds/WindowsClient` + `게임_시작.bat` = `-client -serverIp {접속한 주소} -httpPort -characterId n`) |
| GET / POST | `/api/launcher` · `/download/launcher/{releaseId}/{파일}` · `/download/PaintWorldLauncher_{n}.exe`(설치 마법사) · `/download/Launcher_{n}.zip` · POST `/api/launcher/register`·`/report` · `/launcher/manage` | 042·043. 학생 PC 런처(`3D_Paninting/Launcher`, C# net48 exe 하나): 배포 키(RSA 3072, 개인키 `%USERPROFILE%\.paintworld`)로 서명한 승인 목록만 받고, `launcher_release.py prepare`/`approve`(번호 증가·설치 확인 코드·비공개 백업)로 배포. 관리 모드: 기기 키 등록·5초 보고·동시 받기 제한(기본 4)·체험 단계·버전 고정, 서버 PC 루프백 `/launcher/manage`. 운영 절차 docs/server-pc-setup.md |
| POST / GET | `/api/logs` | 기기 경고·오류 로그 수집(JSON, 256KB·200개 이하, `data/logs/{device}.log`, 5MB 회전) / 기기 로그 파일 목록 |
| GET / POST | `/api/photos/session` (GET) · `/api/photos` (POST, GET은 관제 전용) | 촬영 조와 업로드 식별자 조회. JPEG 4MB 이하·device·characterId(1~99)·sessionId로 업로드. `data/photos/{행사}/{am 또는 pm}/`에 저장 |
| POST | `/api/photos/station` | 041. 색칠 앱이 자리별 등록을 요청한다. 관제 [사진 카드]에서 행사당 PC 일괄 승인 후 촬영 중인 조의 [내 사진 받기]에 Wi-Fi·사진 QR과 사진 수를 표시한다. 종이 카드는 선택 사항이다. |
| GET / POST | `/photos/cards` · `/photos/view` · `/api/photos/view` · `/photos/file/{이름}` · `/photos/all.zip` | 031. 관제 PC 루프백에서만 카드 발급·인쇄·촬영 전환·수령 종료. 조별 자리 카드의 열람 코드로 목록·원본·ZIP 확인. `data/photo_sessions.json`은 배포 제외. Wi-Fi 두 환경 변수 모두 필요. 운영 절차는 docs/server-pc-setup.md |

- 실행: Unity 에디터 `Tools/Server/Server Control` 창 — 서버 폴더(기본 `../3D_Paninting/Server`, EditorPrefs) 지정, 최초 설치(uv 있으면 `uv sync`, 없으면 venv + pip), 캐릭터 서버 시작/중지, "게임 서버로 Play"(이번 Play만 Server 역할), 모두 시작/중지, 샘플 캐릭터 넣기. 로그는 `Library/CharacterServer/server.log`.
- 터미널 실행: `cd ../3D_Paninting/Server && uv run main.py --port 8081` (Python 3.12 이상). 데이터는 `3D_Paninting/Server/data/`.
- 샘플 업로드: `python tools/seed_test_characters.py [--url ...] [--samples ../3D_Paninting/Contract/samples]` (12번은 규약 위반 샘플이라 400이 정상).

## 런타임 캐릭터 로딩 규칙

- 네트워크로는 **캐릭터 ID(int)만 동기화**한다. 텍스처를 NGO 메시지로 보내지 않는다.
  - 플레이어 오브젝트에 `NetworkVariable<int> characterId` → 값이 바뀌면 각 클라이언트가 HTTP로 다운로드 후 적용.
- 다운로드: `UnityWebRequest` / `UnityWebRequestTexture`. 코루틴 또는 async 사용, 메인 스레드 블로킹 금지.
- 텍스처 적용 시 `renderer.material`(인스턴스)을 사용해 플레이어끼리 머티리얼이 섞이지 않게 한다. 플레이어 퇴장 시 생성한 머티리얼과 텍스처를 `Destroy`하여 메모리 누수를 방지한다.
- 같은 ID·버전은 캐시해서 재다운로드하지 않는다. 목록의 `version`이 오르면 새로 받아 바꿔 입히고(그동안 구버전 유지), 구버전 텍스처는 마지막 사용자가 놓을 때 `Destroy`.
- 다운로드 실패 시 기본 텍스처로 표시하고 재시도한다 (최대 3회).
- 스캔 장식(GLB)은 공유 패키지 `GlbLoader`(색칠 앱과 같은 로더, glTFast 안 씀)로 런타임 로드한다. `CharacterService.AcquireScan/ReleaseScan`이 `itemId` 기준 참조 카운트로 템플릿을 공유(같은 스캔 다운로드 1번, 0이 되면 메쉬·재질·텍스처 Destroy, 실패한 `itemId`는 이번 실행 동안 다시 받지 않음), 아바타는 인스턴스만 복제한다. 셰이더 `Universal Render Pipeline/Simple Lit`(키워드 없음, RPGPP 머티리얼이 써서 빌드에 포함). 서버 신규 등록 스캔 기준: 2,000 삼각형·512²·2 MB, 공유 라이브러리 최대 40종 (기존 등록분은 자동 재변환하지 않음).
- 스캔 장식 로드에 실패하면 해당 장식만 건너뛰고 나머지 캐릭터는 정상 표시한다.

## 체험 월드 (중학생, 약 40분, 동시 10~20명)

- **앉아서 진행** (안전). 이동은 컨트롤러: 왼쪽 스틱 걷기, 왼손 트리거 점프, B 시점 다시 맞추기, 왼손 메뉴(☰) 설정 창. **스틱 회전 없음**(멀미 때문에 2026-11-11 삭제, 회전 의자에 앉아 몸으로 돈다. 데스크톱 Q/E·마우스 회전은 유지). (잡을 물건은 없음: TestScene의 탁자·큐브·스냅 존은 `WorldBuilder.RemoveTestOnlyObjects`가 지운다)
  - 설정 창 `SettingsMenu`(눈앞 0.7 m에 열림, 2 m 멀어지면 닫힘): 왼손잡이 = 양손 역할 바꾸기(`ControlSettings`: 총·UI 레이·시점 맞추기(Y)는 주로 쓰는 손, 걷기 스틱·점프 트리거·HUD는 다른 손). 저장하지 않음(앱 켤 때마다 오른손잡이). 총 손은 `PaintPlayerState._leftHanded`(소유자 쓰기)로 다른 기기에도 보인다. [광장으로] 버튼(지시서 025, 모든 구역, 다운 중이면 안 됨) = `NetworkPlayer.TryReturnToPlaza()`(데스크톱 Esc 메뉴도 같은 함수).
  - UI 레이는 주로 쓰는 손에만: Interaction SDK의 `ScrollLocomotionGate`가 레이 오브젝트를 다시 켜므로 `SettingsMenu.LateUpdate`가 다른 손 `ControllerRayInteractor`·`HandRayInteractor`를 매 프레임 끈다.
  - `Scripts/Player/PlayerLocomotion.cs` (OVRCameraRig 루트, CharacterController): 시작할 때와 B 버튼 때 실제 머리 높이를 재서 눈높이가 `_standingEyeHeight`(1.3 m)가 되도록 trackingSpace를 보정(Quest·시뮬레이터·앉든 서든 동일). 이동·공중에서 멀미 방지 비네트(`ComfortVignette`, 셰이더 `JobExperience/ComfortVignette`): 세기는 설정 창 "멀미 방지: 약/중/강"(`ControlSettings.VignetteStrength` 0.35/0.6/0.85, 기본 중, 저장 안 함), 실제 이동 속도 기준(입력 아님 — 예전에 입력·접지 흔들림으로 비네트가 안 꺼지던 버그 때문, 1초 넘게 켜져 있으면 경고 로그), 공중이면 세기의 80 %를 0.3초 유지(점프 꼭대기 깜빡임 방지, 공중에서는 경고 안 남김). 걷기 3 m/s, VR은 뒤로·옆으로 절반. 헤드셋이 없으면 키보드·마우스 데스크톱 모드.
  - Interaction SDK의 텔레포트·회전 이동은 끈다. UI 레이는 주로 쓰는 손에만 남긴다 (다른 손 레이는 `SettingsMenu`가 끈다). 잡기 인터랙터는 양손에 그대로 있지만 월드에 잡을 물건은 없다.
  - 땅 밑으로 빠지면(y < −10) 마지막 `TutorialCheckpoint`로 돌아간다.
  - 손 카메라 `PhotoCamera`(OVRCameraRig 루트, 빌더가 붙임, 네트워크 없음, 지시서 016): 광장 구역(`WorldZones.Current == 0`)에서만 주로 쓰는 손 A/X 꺼내기·넣기, 그 손 트리거 찰칵, 그립 셀카(데스크톱 P·왼쪽 클릭·V). 손 위 카메라 뒷면에 미리보기(320×240, 두 프레임에 한 번, 셀카는 좌우 반전 표시). 찰칵 = 1280×960 MSAA 4 렌더 → `AsyncGPUReadback` → 스레드 JPG 85 → `/api/photos`(열 때와 셔터 때 촬영 조 확인, 조·번호 고정, 인코딩·전송 포함 10장, 일시 실패 시 10초 뒤 재시도, 영구 거절은 안내). 내 아바타는 사진 카메라가 그릴 때만 `beginCameraRendering`에서 보이게 하고 눈에 붙은 렌더러(비네트·페이드)는 가린다.
  - 움직이는 발판 `MovingPlatform`(지금 월드에는 없음, 코드만 남김): 위치를 NGO 서버 시간으로 계산, 위에 선 플레이어는 `PlayerLocomotion`이 발 아래 SphereCast로 찾아 함께 옮긴다. 점프대 `JumpPad`(지금 월드에는 없음, 트램폴린 2026-11-16 삭제): 이 기기에서만 계산하며, `_target`이 있으면 스틱을 놓을 때 정확히 착지하는 속도로 날린다. `_target`이 없으면 트램폴린(선 자리에서 곧게 `_arcHeight`만큼 계속 튐, 공중에서 스틱으로 이동, 패드 밖에 내려서면 멈춤).
  - 아바타 높이: 플레이어 프리팹의 `Feet`(리그 루트, NetworkTransform)를 `AvatarBody`가 따라 실제 발 높이에 서고, 머리-발 높이 차로 크기를 정한다.
- **오픈월드** (땅 x −42~68, z −58~76, 2026-11-16 축소): 중앙 광장(스폰·캐릭터 패널·거울·사진 안내판)에서 사방으로 자유롭게 걸어간다. 동쪽 마을(아래, 예전 트램폴린 자리 — 트램폴린은 2026-11-16 삭제), 북쪽 정원 공원(땅 위 z 30~50.6: 분수·과일나무·꽃밭·라운지·벤치·화로, 광장 북쪽 길에서 바로, x 14 길로 호수와 이어짐), 서쪽 물감총 경기장 입구(아래 "경기장 방"), 남쪽 캐릭터 전시관 (아래). 하늘 탑(유리 다리·엘리베이터·경사로)·점프대 오르기·남쪽 점프맵은 멀미 때문에 2026-11-11 삭제.
- 공원 자연: 에셋 `Polytope Studio/Lowpoly_Environments`(URP 17 셰이더 패키지 임포트함). `WorldBuilder.BuildNature`가 구역·길(`NatureKeepOut`) 밖 빈 땅에 고정 시드로 배치: 가장자리 소나무 숲, 과일나무·덤불·바위·풀꽃. 나무·선돌만 캡슐 충돌, 그림자 끔. 정원 공원 나무도 과일나무 프리팹.
- 땅: **Unity Terrain** (`Ground/Terrain`, 에셋 `Art/Terrain/WorldTerrain.asset`·`TL_*.terrainlayer`, 머티리얼 `World_Terrain` = URP Terrain/Lit, Build마다 절차적으로 다시 칠함 → 손으로 칠한 건 사라짐). 바닥 y −3, 높이 6 m(지면 y 0 = 정규화 0.5)라 호수를 0 아래로 판다. 레이어 4장만(잔디 Grass_lighted 4 m, 길·마을·호숫가 dirt_lighted, 광장 dirt_lighted_rocks, `GrassLarge` = 같은 잔디 9.3 m·오프셋·조금 어둡게(`diffuseRemapMax`)를 큰 Perlin으로 섞어 반복 무늬 완화 — 5장부터 Quest 패스 증가), `smoothnessSource = Constant`(텍스처 알파를 매끈함으로 쓰면 먼 땅이 하얗게 뜸). 길·광장·마을 흙은 `PathStrip`/`GroundRect`/`GroundCircle`로 등록 → `PaintTerrain`이 Perlin으로 흔든 경계로 splatmap에 칠한다. 풀: Terrain Detail 메시(Polytope `PT_Grass_02` LOD0 62삼각형을 루트 MeshFilter 프리팹 `Art/Terrain/Detail_PT_Grass_02.prefab`으로 만들어 GPU 인스턴싱, `InstanceCountMode`, 잔디 레이어 위·구역 밖·Perlin 무더기 안 0.3 m 칸마다 `TerrainGrassChance` 6 %, 전체 약 5.7천 포기, 거리 `TerrainGrassDistance` 35 m = Quest 성능 튜닝 지점). 울타리 밖 `OuterGrass`는 땅 둘레 고리 4장(`JobExperience/WorldGround` 셰이더). 물감 아레나·남쪽 부지 색 바닥은 그대로.
- 꾸미기 `WorldBuilder.BuildDecor` (`Prop()`: 충돌 없는 RPGPP 프리팹엔 BoxCollider, solid=false면 충돌 제거, 정적 배칭): 울타리 밖 바깥 잔디·먼 산·구름(RPGPP), 광장 동·서·남 아치·횃불·벤치(Daniel·RPGPP), 동쪽 마을(`BuildVillage`, 중심 `VillageCenter` x 33, z 0, 광장 동쪽 출구 길에서 바로: 옛 숲속 마을 배치를 원점에 지은 뒤 루트를 180° 돌려 옮김 → 입구 서쪽·텃밭 북쪽. 집 5채·우물·시장·대장간·호박밭 + 포토존 `BuildPhotoSpot`(월드 약 x 23, z 17: 나무 액자·꽃벽·"여기 서요" 발자국·꽃 아치·벤치·왕좌·깃발)), 북동 호수(`BuildLake`, 중심 x 40, z 46, 32×22 m 물결 타원 `LakeRatio`를 높이·칠하기·벽·장식이 공유, 깊이 2 m, 물 y −0.3, 호숫가 보이지 않는 벽 + 빠지면 `FallZone`, 남북 나무 판자 다리 31 m(`BuildLakeBridge`, 난간은 `World_Rail` → 울타리), 남·북 길로 x 14 복귀 길과 연결, 서쪽 피크닉), 아레나 입구 바깥 무기 거치대·허수아비·과녁. Daniel은 `ArmoryURP.unitypackage`, RPGPP 머티리얼은 Simple Lit로 바꿔 둠.
- 판타지 마을 콘셉트: 기본 도형을 에셋으로 대체. `ReplaceRailsWithFences`가 난간(`World_Rail`)·땅 둘레 울타리(`World_Fence`) 블록을 RPGPP 나무 울타리로 바꾼다(경사로는 기울기대로, 충돌은 원래 블록이 보이지 않게 남음, 아레나·유리 난간 제외). 정원 공원: 퍼걸러→Daniel 아치, 벤치→RPGPP, 가로등→Daniel 화로, 라운지→RPGPP 차양+Daniel 탁자·의자. 나머지 큐브(발판·벽·탑)는 단색 그대로 (계산 나무판자 셰이더는 어색해서 뺐음). `BuildCrates`가 Daniel `Decorative Props`(Box·Barrel·Bucket·Vase·Chest) 상자 무더기를 벽 밑·구역 모서리 등에 놓는다. 마을 대장간(화덕·모루)·모닥불·시장 탁자 위 물건, 로비 투구·방패도 Daniel. `Prop()`은 LOD 없는 소품에 화면 높이 0.8 % 미만이면 안 그리는 LODGroup을 붙인다(Daniel 소품은 삼각형이 많음).
- 남쪽 구역 (`BuildGallery`, 18×18, z −49~−31, 광장 남쪽 길에서 들어감, 포토존은 2026-11-16 마을로 옮김):
  - 캐릭터 전시관(x 0): 가운데 통로 양옆 받침대 20개(서쪽 1~10, 동쪽 11~20), 슬롯마다 Character 인스턴스 + `AvatarBody`·`AvatarAnimator`(손 목표 = 머리 → 내린 팔 아이들). `CharacterGallery`: 내 `NetworkPlayer.Feet`가 30 m 안일 때만 5초마다 목록을 받아 `CharacterBinding`으로 입히고(적용 뒤에만 보임), 벗어나면 모두 Release·숨김. 이름표 "{id}번 {별명}" / "아직 없어요". 헤드리스 서버에서는 꺼짐.
- 정원 공원 분수(`BuildFountain`): 12각 돌 수반 + 기둥·중간·위 수반, 물은 코드 메시(`Art/Meshes/Fountain_*.asset`, Build마다 덮어씀) + 셰이더 `JobExperience/FountainWater`(텍스처 없음, `_Mode` 0 수면 물결 / 1 흐르는 커튼·물줄기), 물보라·튀김 파티클 2개(URP Particles/Unlit).
- MCP에서 다시 만들기: `WorldBuilder.Build(false)` (확인 창 없음).
- 씬: `Assets/_Project/Scenes/World.unity` — `Tools/Setup/Build World Scene`으로 생성(TestScene 복사 + 캐릭터 구성 + 환경 배치, 다시 실행하면 새로 만듦). Build Settings 두 번째 씬(첫 씬은 Title).
- 타이틀(지시서 013): `Assets/_Project/Scenes/Title.unity` — `Tools/Setup/Build Title Scene`(MCP: `TitleSceneBuilder.Build(false)`)으로 생성(TestScene에서 VR 리그·UI 레이만 남기고 어두운 무대를 세움). 앱 시작 → 타이틀(로고 `Art/Title/TitleLogo.png`, 캐릭터 목록·받침대 미리보기, 왼손잡이·멀미 방지, 시작) → 페이드 → `World` 로드. 고른 캐릭터는 `LocalPlayerChoice.CharacterId`로 넘어가 `NetworkPlayer` 소유자 스폰 때(재접속 포함) 적용되고, 광장 패널에서 바꾸면 그 값도 바뀐다. 서버 상태는 캐릭터 HTTP 목록 기준, 10초 넘게 못 받으면 "캐릭터 없이 입장". `NetworkBootstrap.IsServerLaunch()`(-server·batchmode·서버 창 Server 역할)면 타이틀 없이 바로 World. World를 직접 열고 Play하면 타이틀 없이 지금처럼. 데스크톱은 마우스로 누름(`TitleStage`가 입력 모듈을 바꿈). Build Settings는 `TitleSceneBuilder.SetBuildScenes`(WorldBuilder도 부름)가 Title(0)·World(1)만 켠다. 에디터 Play의 캐릭터 HTTP는 `TitleMenu._editorServerIpOverride`(기본 127.0.0.1, World의 `NetworkBootstrap`과 같은 역할). 캐릭터 셰이더가 메인 방향광만 받으므로 무대에 약한 방향광 `KeyLight`(그림자 없음)를 둔다.
- 구역 제작 순서 (구역마다 완료 보고): ① 광장 + 트램폴린 구역 ✅ → ② 하늘 탑 ✅(→ 지상 정원 공원으로 바꿈) → ③ 물감총 아레나 + 엄폐물 ✅ → ④ 캐릭터 전시관 / 포토존 ✅ (점프맵은 삭제) → ⑤ 016: 허브 축소, 트램폴린 삭제, 숲속 마을 + 포토존 = 동쪽 마을 ✅ → ⑥ 024 장애물 레이스 방 ✅ → ⑦ 025 공포 미로 ✅
- **장애물 레이스 방** (지시서 024, `Scripts/Race/`): 광장 서쪽 출구(안내 "아레나 · 레이스") → 아레나 입구 남쪽 아치 `RaceGate`(x −22, z −10) 포털 → `RaceRoom`(원점 근처 좌표로 짓고 `WorldLayout.RaceShift` (0, 0, 600)만큼 옮김, 코스 +x 방향 폭 10 m, 땅에 붙은 낮은 코스). 출발 홀(광장 포털·규칙·기록판) → 출발 아치 x 0 → 좌우 분기(x 4.5·26.5·42)와 중앙 합류(x 15.5·36) 가림판을 지나며 도는 막대 2개(반지름 4.5 m, 6초에 한 바퀴, 윗면 0.48 m라 점프 0.7 m로 넘음) → 망치 3개(±60°, 3초, 위상 1초씩) → 문 5개(0·3번 / 1·4번이 4초 주기로 번갈아 2초 열림, 가운데 닫힘) → 꺼지는 발판 4줄×3칸(6초 중 2초 사라짐, 한 줄에 늘 2칸, 0.6초 전 떨림, 아래 깊이 1 m 슬라임 웅덩이 `FallZone`) → 골인 아치 x 74 → 골인 마당(기록판, 포털 "광장으로"·"처음부터"). 구간마다 `TutorialCheckpoint` 4개. 052c: 문 뒤 x 53~54.5를 오가는 닭 3마리(`Motion.Patrol`, 기본 도형 0.5 m), 골인 앞 x 73.15를 북 → 남으로 굴러오는 술통 2개(`Motion.Roll`, 지름 0.6 m, 4.4초 주기), 꺼지는 발판 북쪽 난간 밖 진흙 우회길 z 5~8.2(`RaceMud` → `PlayerLocomotion.SurfaceSpeedScale` 0.5, 안 떨어지지만 느림).
  - `RaceObstacle`: NetworkObject 없이 `MovingPlatform.SharedTime()`(서버 시간) + 고정 위상으로 Spin/Swing/Door/Tile 모양을 계산. Hits면 이 기기 내 몸(CharacterController)과 겹칠 때 맞음(1초 쿨다운) → 데스크톱은 장애물 움직임 방향으로 `Push` 4 m/s, VR은 시점을 밀지 않는다: 막대·망치는 `PlayerLocomotion.Stun`(0.6초 멈춤 → 0.6초에 원래 속도, 점프 막음, 비네트 깜빡임) + 진동·소리, 문은 페이드 → 마지막 체크포인트(문이 몸 안으로 올라오지 않게). 맞으면 `RaceParty.ReportHit` → 다른 기기에서 아바타가 날아갔다 돌아옴(`AvatarBody.Fling`, 0.8초, 보이는 모습만). 움직이는 장애물은 Static 끔.
  - `RaceTimer`(이 기기): 출발선 상자에 들어갔다 앞으로 나가면 시작(체크포인트 `Rearm`), 골인 상자에서 멈추고 `AnnouncementDisplay` "골인! m:ss.s"와 제출 전 기록판 1위와의 차이 + `RaceRecords.SubmitRpc`. 달리는 시간은 VR 다른 손 위 판, 데스크톱 화면 위 가운데.
  - `RaceRecords`(씬 NetworkObject, 서버 권한): 3~600초만 받고 캐릭터 번호(없으면 접속 번호)마다 최고 기록, 상위 10개 `NetworkList` → 출발 홀·골인 기록판. 종목마다 하나(`_kind`, 지시서 039): 찾기는 `RaceRecords.For(ZoneKind.Race/Maze)`(없으면 null, 같은 종목 중복은 경고 후 무시). 관제 앱 "장애물 레이스" 칸에 상위 3개 + [기록 초기화](확인 창). 서버를 껐다 켜면 기록은 사라진다.
  - 파티 `RaceParty`(지시서 052a·052b, 레이스 방 원점의 씬 NetworkObject, 서버 권한, 규칙 수치는 순수 모델 `RacePartyRules` + EditMode `RacePartyRulesTests`): 비어 있음 → 모이는 중 12초 → 한 판 = 1라운드 레이스 → 2라운드 버티기 → 결승. 라운드마다 카운트다운 5초 → 진행 → 결과 10초(결승 15초), 통과한 사람(아직 방 안)만 다음 라운드, 없으면 판 끝 → 모이는 중. 레이스·결승 카운트다운은 방 안 사람 모두 `MoveRigToZone(Race)`로 출발 홀 페이드 이동 + 출발 아치 뒤 `PartyGate` 1.2 m 문 닫힘, 진행 최대 120초·첫 완주 20초 뒤·(레이스만) 4명 이상이면 통과 자리가 차면 끝. 레이스 순위 = 서버가 `Feet` x로 체크 10·28·48·56을 순서대로 지나 골인선 74.5를 넘은 순서. 통과 = 3명 이하 모두, 그 밖에 max(2, ceil(n×0.6)). 모이는 중·결과 중에는 문이 열려 혼자 연습·기록 도전(`RaceTimer`·`RaceRecords` 그대로).
  - 버티기 판 `RaceSurvivalPad`(방 기준 (20, 0, 17), 코스 북쪽): 발판 6×6 × 2 m → 슬라임 구덩이 2.5 m(`FallZone`) → 구경 둘레 길 → 난간. 카운트다운에 참가자는 바둑판 한 칸 건너, 유령은 둘레 길로 `NetworkPlayer.MoveRigTo`(페이드, 부활 지점 = 둘레 길). 발판은 시드 + 서버 시간(`TileDropTimes`, 4초 유예, 30칸이 점점 빨리 떨어져 84초에 끝, 6칸 남음, 1.2초 전 흔들림)으로 모든 기기가 같다. 90초 버티면 남은 사람 통과, 4명 이상이면 남은 수가 통과 수 이하면 끝. 순위 = 서 있던 사람 → 오래 버틴 순, 서버가 Feet가 판 밖·y < −0.5면 떨어짐. 결승 1등 = 머리 위 금색 왕관(결승 결과 ~ 다음 판 시작, 기본 도형 + Simple Lit 인스턴스 머티리얼).
  - 유령(늦게 온 사람·탈락자·버티기에서 떨어진 사람, 판이 끝나면 풀림)은 `CharacterAppearance.SetTint`(`_BaseColor` MaterialPropertyBlock 푸르스름). 레이스 방에서 내 머리 0.7 m 안 다른 아바타는 숨김. 상태 줄은 `RaceTimer` 판 위 줄(`RaceParty.LocalStatus`, 라운드 이름 포함). 관제 앱 레이스 칸: 라운드·상태·우승자·참가자 줄, [파티 끄기/켜기]·[지금 시작](결과 중이면 [다음 라운드])·[라운드 끝내기](요청은 다음 서버 틱에서 처리). 코인(052c, 서버, PC 번호 1~99만): 완주 +5, 통과 +5, 우승(2명 이상) +20 → `PaintPlayerState.ServerAddPoints(n, "race")` 또는 `PointsReporter.Add`, 받은 사람만 `CoinRpc`로 상태 줄 " · 코인 +N".
  - 레이스 방 바깥 잔디(`OuterGrass`)가 구덩이를 덮으므로 슬라임 판은 잔디 바로 위 y −0.04에 둔다.
  - 레이스 방만 다시 짓기(저장된 World): `WorldBuilder.ApplyRaceInterior()` (광장 입구·자연물·미로 그대로).
  - 지금 씬에만 다시 적용: `WorldBuilder.ApplyRaceRoom()`(레이스 방·입구 다시 만들기, 입구 자리 자연물 치우기, 구역 3개(미로 방이 있으면 4개), 서쪽 안내 문구, 저장).
- **공포 미로** (지시서 025, 054 "색을 잃은 사무소", `Scripts/Maze/`): 광장 서쪽 출구(안내 "아레나 · 레이스 · 미로") → 아레나 입구 북쪽 아치 `MazeGate`(x −22, z 10, 옆에 "무서움 주의!" 안내) 포털 → `MazeRoom`(미로 남서 모서리 = 원점 좌표로 짓고 `WorldLayout.MazeShift` (600, 0, 0)만큼 옮김). 입구 홀(x −6~9, z −10~0, 밝음, 광장 포털·안내·"팀 탈출 기록"판, 도착 `MazeHallPoint`) → 칸 (0,0) 남쪽 틈 → 미로 → 칸 (12,12) 북쪽 틈 → 출구 문(`ExitDoor`, 줄무늬 6개) → 출구 방(x 42.6~59.1, z 54.6~64.6, 밝음, 기록판·광장 포털).
  - 지도(054): **판마다 새 지도**. `MazeRun`(씬 NetworkObject, `MazeRoom/MazeRun`, 서버 권한)이 시드 `_seed`를 정하고, 모든 기기의 `MazeMap`(MazeRoom)이 `MazeGrid(seed)`로 같은 미로를 실행 중에 짓는다(벽·천장·형광등(몇 개 깜빡임)·사무실 2×2칸 6~7곳(책상·의자·모니터·칸막이)·휴게실 2곳(3×3칸, 주황 안전선·등불·소파)·이상한 것(문·천장 책상·포스터·벽 보는 의자)·휴게실→출구 5걸음 화살표 `Trail_0/1`). 벽 MeshCollider, 재질은 실행 중 복사·텍스처 생성(OnDestroy에서 Destroy). 홀·미로에 아무도 없이 3초 지나면 새 시드(관제 [새 지도]도 있음). 순수 모델 `MazeGrid`(13×13 × 4.2 m, 벽 3.4 m, DFS + 막다른 길 35 % 뚫기, `Current`, `Refuges`·`Offices`·`JarSpots`, `WallHash`) + `MazeRunRules` + EditMode `MazeRulesTests`(같은 시드 같은 벽, 300 시드 모든 칸 도달, 벽 = 길찾기, 병 자리). 예전 빌더 벽 `Art/Meshes/Maze_Walls.asset`은 안 씀.
  - 협동 목표(054): 첫 사람이 미로 칸에 들어서면 판 시작, 필요한 병 = clamp(방 안 사람 + 2, 3, 6), 놓는 병 = 필요 + 2(최대 8, `JarSpots` 앞에서부터, 사무실 안쪽 → 먼 막다른 길). 병(`Maze_Jar` 메시, 진한 팔레트 0~7색)에 1.1 m 다가가면 줍고(내 병은 손, 남의 병은 머리 위), 출구 칸에 들고 가면 부음(+3 코인) → 다 부으면 문이 열림(팀 기록 = 문 열린 시각 − 시작). 문 열린 뒤 출구 방에 들어간 사람마다 +10 코인과 "탈출 성공! 팀 기록" + `RaceRecords.For(ZoneKind.Maze).SubmitRpc`(3~600초). 잡히거나 미로 밖으로 나가면 든 병은 원래 자리로. 코인 사유 `"maze"`.
  - 소통(054, 음성 없음): 손도장 — VR 주로 쓰는 손 트리거 / 데스크톱 F, 8.5 m 레이가 닿은 벽·바닥에 내 물감 색 손 모양(한 사람 3개, 40초, 마지막 8초 흐려짐, 서버가 머리 9 m·미로 칸 확인). 다른 사람 손전등 원뿔 `MazeBeams`(미로 안 사람만, 6 m·16°, 가짜 원뿔 메시 `MazeGlow` 가산). `MazeGuide`(MazeRecords 오브젝트)는 같은 휴게실에 2인 이상이면 즉시, 1인이면 3초 후 그 휴게실 화살표를 켬, 비우면 8초 유지, 지도가 바뀌면 꺼짐.
  - 귀신 3종 `MazeGhost`(씬 NetworkObject + NetworkTransform 서버 쓰기, `_kind`, 셰이더 `JobExperience/MazeGhost` = 불투명·윤곽 흩어짐·전역 `_MazeGentle` 디더): 그림자(어두운 몸 + 흐린 빈 눈, 머리 1.43 m, 출구 칸에서 등장, BFS 6칸 안 가장 가까운 사람 2.4 / 배회 1.2 m/s, 숨소리) / 경비(회색 제복·모자, 머리 1.75 m, 회색 손전등 원뿔, 네 사분면 순찰 1.3 m/s, 26°·8 m 원뿔 + 시야선에 든 사람을 2.5 m/s로 쫓고 3초 안 보이거나 9칸 넘으면 놓침, 열쇠 짤랑) / 마네킹(매끈한 밝은 회색, 얼굴 없음, 미로 안 3명 이상일 때만, 사람들에게서 가장 먼 칸에서 등장, 누가 40°·14 m 안에서 보고 있으면 굳음(자세 바뀜) → 아무도 안 보면 1초 삐걱 뒤 10칸 안 사람에게 3.0 m/s, 움직일 때만 잡음). `MazeDirector`(서버, 0.2초 판단 + 매 프레임 이동): 쉼터 = 입구 1걸음 이내 + 휴게실, 순찰 지점·마네킹 등장은 출구에서 쉼터를 지나지 않고 닿는 칸만, 발 1 m 안이면 든 병 놓기 + `CaughtRpc` → `MazeExit`: 시야 가장자리부터 회색 0.6초(`Comfort_Vignette` 복사, 세기 2.2) + 효과음 + 짧은 페이드 → 마지막으로 지난 휴게실 중앙(없으면 입구). 관제: `Enabled`(끄면 숨김)·`Slow`(×0.6)·[새 지도].
  - 무서움 상한 "중간"(054): 깜짝 등장 없음(마네킹도 1초 소리 신호 뒤에만 움직임), 얼굴·비명·화면 흔들림 없음. 기기별 "무서움 줄이기"(`ControlSettings.GentleMaze`, 저장 안 함, VR 설정 창 윗줄 셋째 버튼(실행 중 `SettingsMenu`가 멀미 방지 버튼을 복제) · 데스크톱 Esc 메뉴): 귀신 디더로 흐리게, 심장 소리 끔, 귀신 소리 0.55배.
  - `ZoneAtmosphere`(화면 있는 기기, `MazeRoom`): 내 구역이 미로이고 밝은 곳(`_brightAreas` = 홀·출구 방) 밖이면 Flat 환경광 어둡게·Exp² 안개(짙은 남색, 0.15)·하늘 `Maze_DarkSky`(노출 0 Procedural, null 스카이박스는 URP에서 하얗게 보임)·반사광 ×0.55·방향광 0.012 + `Camera.main`에 스포트라이트(9 m, 32°, 아래로 15°, 거리에 따라 세기 조절, 그림자 없음, 내 것만). 나오면·꺼지면 저장한 값으로 되돌림. 빌드에 Exp² 안개 변형이 남도록 GraphicsSettings 안개 제거를 직접 고르기(Exp²만)로 둠(`KeepExp2FogVariants`).
  - `MazeAudio`(화면 있는 기기, 합성): 귀신 종류별 3D 반복음(그림자 숨소리 1~12 m, 경비 열쇠 1~15 m, 마네킹 삐걱 1~10 m — 굳어 있으면 조용)·발소리(0.8 m마다, 종류별 음높이), 2D 심장(가장 가까운 귀신 10 → 2 m: 60 → 140 bpm)·바람(미로 구역에서만)·잡힘 효과음(낮게 떨어지는 소리).
  - 지금 씬에만 다시 적용: `WorldBuilder.ApplyMazeRoom()`(미로 방·광장 입구 다시 만들기, 서쪽 안내 문구, 설정 창 [광장으로] 버튼(없으면), 구역 4개, 안개 변형, 저장). 미로 방 안만: `WorldBuilder.ApplyMazeInterior()`(배치 모드 `-executeMethod WorldBuilder.BatchApplyMazeInterior -quit`).
- **물감총 경기장 방** (지시서 014): 아레나·로비는 광장과 떨어진 방(`ArenaRoom` 루트, 아레나 중심 x −600)에 있다. 빌더가 원래 자리(아레나 중심 x −40) 좌표로 지은 뒤 루트를 `WorldLayout.ArenaShift`(−560, 0, 0)만큼 옮기고, `PaintArena`의 월드 좌표(부활·관전석·나가기)에도 더한다(칠하기 칸·`Contains`는 로컬 기준). 방 둘레: 흙 바닥 + 높이 6 m 벽(원래 좌표 x −62~−12, z ±24) + 넓은 잔디 판·먼 산·구름 + 아레나 바깥 상자.
  - 포털 `ZonePortal`(기기마다 계산, 네트워크 없음): 광장 서쪽 옛 로비 자리의 아치 + 물감 막(`ArenaGate`, 뒤 벽 + 점수판 사본) ↔ 방 로비 동쪽 끝 아치. 몸이 감지 상자에 들어가면 페이드(눈앞 판 `ZoneFade`, `Title_Fade.mat`) 0.25초 → `TeleportTo` + `SetRespawnPoint` → 페이드 인, 1초 재진입 금지, 다운 중엔 안 씀. 도착점은 `WorldLayout.ArenaHallPoint`(방 입구 홀 = `_exitPoint`) / `HubGatePoint`(광장 입구 앞).
  - 구역 렌더 `WorldZones`(화면 있는 기기만): 0.25초마다 내 위치로 구역(0 광장 = `Environment`·`CharacterMirror`·`CharacterSelectPanel`, 1 경기장 = `ArenaRoom`, 2 레이스 = `RaceRoom`, 3 미로 = `MazeRoom`)을 정하고 다른 구역 아래 `Renderer.forceRenderingOff`·`Terrain.enabled`·`Canvas.enabled`(내가 끈 것만 다시 켬)를 끈다. 충돌체·GameObject는 끄지 않는다(에디터 Host는 서버 판정도 돌림). 경기장은 물감 자국·공이 계속 생겨 꺼진 동안 1초마다 다시 끈다. 다른 플레이어도 발이 내 구역 밖이면 그 사람 아래 렌더러·캔버스를 끈다.
  - 구역 종류(지시서 024): `WorldZones.Zone.Kind` = `ZoneKind`(Plaza 0 / Arena 1 / Race 2 / Maze 3, 메시지 값이라 순서 고정). 코드는 구역 번호 대신 `KindAt(위치)`·`CurrentKind`·`WorldZones.Label(kind)`로 판단한다(광장 = 0번은 그대로 기본 구역). 운영자 이동 도착점은 `WorldLayout.HallOf(kind)`.
  - 확장(미구현): 방 여러 개 = `ArenaShift`마다 복제 + `PaintArena.Instance` → 위치로 찾기 + 방마다 `TurfManager`·잉크팩·점수판, 시간 제한 모드 = 방마다 `ArenaMatch`(모드·상태·종료 시각). 지시서 014 참고.
- 물감총 (`Scripts/Paint/`): `PaintArena`(경기장 방 30×30, 영역 + 물감 효과) 안에 들어가면 플레이어 프리팹의 `PlayerPaintGun`이 주로 쓰는 손(기본 오른손, 왼손잡이 설정이면 왼손)에 고른 무기를 띄운다(VR 그 손 트리거, 데스크톱 마우스 왼쪽).
  - 쏜 기기에서 바로 공을 날리고 서버에 위치·방향만 보낸다(`FireRpc`). 서버가 검증(연사 간격, 총구-머리 거리, 아레나 안)하고 경로(`PaintBallistics`)를 따라 몸 판정(`AvatarHitboxes`)에 맞은 플레이어를 정해 `_hits`를 올린다.
  - 다른 기기에는 공(`ShotRpc`)과 맞은 위치(`HitRpc`, 공 도착 시간에 맞춰 아바타에 물감)를 보낸다. 벽·바닥 자국은 각 기기 표시용(최대 250개 재사용, `JobExperience/PaintSplatLiquid`: 텍스처 없이 자국마다 다른 모양 + 0.18초 퍼짐 + 튄 갈래·방울 + 비스듬하면 길게 + 기운 면은 덩어리 아랫부분이 가로로 부드럽게 다른 길이로 늘어나 덩어리에 붙은 채 가늘어지는 줄기로 흘러내림. 상자 충돌이면 그 면 밖을 잘라 모서리에서 허공에 안 뜨고, 그 밖의 충돌은 아래 면이 없는 만큼 작게), 색은 `PaintPlayerState`가 정한 `PaintPalette` 색.
  - 아바타 물감 = 텍스처 페인팅(`AvatarPaint`): 아바타마다 512² 투명 물감 레이어(RenderTexture)에 `Hidden/JobExperience/PaintStamp`로 UV 공간에 찍는다(텍셀의 3D 위치로 판단 → UV 경계를 넘어 이어짐). 몸 SkinnedMeshRenderer에 두 번째 머티리얼(`JobExperience/PaintLayerOverlay`)로 덧그려 캐릭터 텍스처·공유 셰이더는 건드리지 않는다.
  - 몸 물감은 10초 뒤 사라진다: 칠할 때 RFloat 시각 레이어에 칠한 시각을 함께 기록(`PaintStamp` 패스 1), `PaintLayerOverlay`가 8~10초 사이에 흐리게 지운다(`_UseFade`). 매 프레임 다시 그리지 않음.
  - 물감 표현(`PaintLayerOverlay`): 물감 양을 높이로 본 볼록한 법선 + 광택·환경 반사(젖은 페인트). 바닥 등 위를 향한 면은 발걸음(전역 `_PaintRipples[16]`) 주변에 물결 — 실제 유체 시뮬레이션은 Quest 성능상 하지 않는다.
  - 발걸음 효과 `PaintFootsteps`(아레나, 기기마다 계산, 네트워크 추가 없음): 물결 + 물감을 밟으면 그 색(`TurfManager.ColorAt`, 클라이언트도 칠하기 알림으로 칸 색을 갱신)이 신발에 묻어 6걸음 동안 옅어지는 발자국(캐릭터가 바라보는 방향 기준, `PaintFootprint` 셰이더, 풀 160개, 10초 뒤 사라짐, 점수 영향 없음).
  - 내가 맞으면 화면 물감(`ScreenPaintSplat` 셰이더, 텍스처 없음): 비튼 UV(domain warp)로 만든 납작한 물감 막 + 튄 방울, 0.15초 퍼짐 → 덩어리 아랫면 전체가 x마다 다른 길이로 이어져 늘어지며 흘러내림(흔들림·결은 UV 오프셋으로 아래로 이동) → 1.8초부터 마르며 2.6초에 사라짐, 맞을 때마다 쌓임(최대 8장). VFX Graph는 Quest 비용 때문에 쓰지 않음. 내 아바타는 숨겨져 있어 몸에는 칠하지 않는다.
  - 아이들: `AvatarAnimator`가 서 있으면 숨쉬기·체중 이동·팔 흔들림. 데스크톱 클라이언트는 총을 들 때(`PlayerPaintGun.IsHoldingGun`)만 총 든 손 위치를 보내고, 아니면 손을 머리에 둬 다른 기기에서 팔을 내린 자세.
  - 영역 칠하기: 바닥·둘레 벽(안쪽 면)·가운데 언덕과 경사로가 `PaintableSurface`와 안쪽 장애물(상자·기둥 = Daniel Box, 엄폐 벽 = RPGPP 방책, 경사로 난간 = RPGPP 울타리). 장애물은 `PaintSurfaceBuilder.MakePaintableModel`이 에셋 모델 메시를 합쳐 겹치지 않는 UV를 새로 펼친 칠하기 면 + 같은 메시 MeshCollider로 만들어, 공 판정·물감이 모델 모양 그대로(방책 틈은 안 칠해짐)이고 바탕은 `Hidden/JobExperience/Invisible`(모양은 에셋이 그림, 아레나 안 에셋은 LOD로 끄지 않음). 언덕 경사로 난간도 RPGPP 울타리 모델 칠하기 면, 둘레 벽 바깥은 RPGPP 판자 방책(칠하기 아님)(빌더 `PaintSurfaceBuilder`가 실제 크기 메시 + 면별 겹치지 않는 UV + 25 cm 칸을 구움, Static 꺼짐). 서버 `TurfManager`(씬 NetworkObject)가 칸마다 색을 기억해 색별 칸 수를 `NetworkList`로 보내고, `ImpactRpc`로 모든 기기가 물감 레이어에 찍는다. 최근 4천 개를 120개씩 복원하고, 복사 이후 입력을 같은 초기화 세대에서 순번대로 반영한다. 초기화 때 공·발자국·신발 색도 지운다. 초기화: 서버 컨트롤 창 "물감 아레나 초기화" 또는 Host F9.
  - 찍기는 `PaintStamper`(아바타·면 공용, 1텍셀 번짐으로 UV 이음선 제거), 덧그리기 머티리얼 붙이기는 `PaintOverlay`.
  - 점수판 `PaintScoreboard`(북쪽 벽 위 8×4.6 m): 색별 칠한 %와 그 색을 쓰는 사람 이름(캐릭터 별명 → 없으면 번호) + 다운시킨 수 "민수(3)"(`PaintPlayerState._downs`, 아레나 초기화 때 0) + 최근 킬 알림 4줄(20초, 정적 이벤트 `PaintPlayerState.Downed`).
  - 규칙: 개인전, 점수는 색별 %, 덮어칠하기. 라운드(지시서 023, `ArenaMatch` = `PaintTurf` 오브젝트, 서버 권한, 종료 시각은 NGO 서버 시간): 아레나에 사람이 있으면 카운트다운 5초(물감·점수·다운 수·바닥/벽/몸 자국 초기화 + 아레나 사람·다운한 사람을 HP·잉크 가득으로 부활 위치) → 진행 5분(디버그·에디터 동일, 남은 60초부터 **물감 폭풍**(053a): 플레이어 칠하기 반지름 ×1.5·잉크 회복 ×2, 호루라기·3초 알림·상태 "물감 폭풍 0:59", 새 동기화 없음) → 결과 15초(점수판 1~3위 + 칭호 칠하기왕(라운드에 새로 칠한 칸, 필살기 포함)·다운왕·막판왕(폭풍 중 칠한 칸), 한 사람당 하나(칠하기왕 → 다운왕 → 막판왕 순서로 고르고 받은 사람은 빠짐), 칭호마다 코인 +10, 같으면 접속 번호 작은 사람, 필살기 끊음) → 사람 있으면 다음. 카운트다운·결과 중에는 쏘기·필살기·휘두르기·닦기를 서버(`ServerCanAct`)와 클라이언트가 막는다(`ArenaMatch.CanFire`). 시간은 점수판 맨 위·VR 손 HUD·데스크톱 화면 위·관전 점수 제목, 카운트다운·마지막 10초 삑·시작/끝 호루라기(아레나 안에서만). 관제 [자유 모드로 / 라운드 모드로]·[지금 끝내기], 자유 모드면 예전처럼 무제한. 서버가 종료 즉시 점수를 동기화하고 상위 3색·참가자와 칭호(`ArenaMatch._titleOwners`)를 확정한다. 순위·폭풍·칭호 규칙은 순수 모델 `ArenaRules` + EditMode `ArenaRulesTests`. 운영자 물감 초기화도 바닥·벽·몸 자국을 모두 지운다.
  - `PaintPlayerState`(플레이어 프리팹, 서버 권한): 색(16색 `PaintPalette`, 접속 시 아무도 안 쓰는 색 자동 배정 → 이후 자유 변경, 같은 색 허용), HP 100(한 발 20, 3초 뒤 초당 10 회복), 잉크 100(한 발 3, 1초 뒤 초당 5 회복). HP 0 → 다운(쏜 사람 색으로 반지름 1.6 m 물감이 터짐) → 1초 뒤 관전석으로 순간이동 → 3초부터 직접 부활, 10초 뒤 자동 부활. 부활은 `PaintArena._respawnPoints` 8곳 중 고른 쪽(자동/북/남, `_respawnArea`) 다른 사람에게서 먼 곳(`RespawnRpc`로 소유자가 순간이동), 2초 무적. 데스크톱은 C 키로 다음 색, 다운 중 R 부활·X 나가기.
  - 관전석 `PaintArena/Spectator`(아레나 가운데 위 12×8 m, 바닥 y 10.5 → `Contains`(y ≤ 10) 밖이라 총·HUD·판정·부활 거리 계산에서 자동 제외): 가운데 8×4 유리 바닥 + 나무 둘레, 유리 벽 2.4 m. 북쪽에 색 판·무기 판(로비와 같은 컴포넌트)·`PaintSpectatorPanel`(부활 위치 자동/북/남, 부활하기, 아레나 나가기 → `_exitPoint` 로비), 남쪽에 점수판 사본. 서버가 모두 검증(소유자·다운·3초).
  - 손맛: 진동(쏠 때·맞힘·맞음·다운시킴·다운·부활), 효과음 `PaintSfx`(오디오 파일 없이 `AudioClip.Create`로 7종 합성, 3D 소스 12개 풀 + 2D 1개, 종류별 0.05초 제한, 화면 있는 기기만 `PaintArena`가 붙임).
  - 로비 `PaintLobby`(경기장 방 안 아레나 문 앞, 원래 좌표 x −24.5~−16): 북쪽 벽에 색 고르기 판 `PaintLobbyPanel`(16색 버튼, 지금 색 강조)과 무기 거치대 판 `PaintWeaponPanel`(6종 버튼 + 버튼 앞에서 도는 무기 모양), 남쪽 벽에 규칙 안내판. 데스크톱은 숫자 1~6으로 무기.
  - 무기 6종 `PaintWeapons`(수치·공 방향·모양, 쏜 기기와 서버가 같은 값): 슈터(0.2초 연사, 칠 반지름 1.0, 데미지 20) / 개틀링(0.4초 돌린 뒤 초당 12발, 0.4, 8) / 호스(누르는 동안 초당 12방울, 0.35, 6 — 공은 숨기고 `PaintArena.CollectStream`으로 이은 점을 Catmull-Rom으로 다듬은 `LineRenderer` 물줄기, 셰이더 `JobExperience/PaintStream`(흐르는 물결·하이라이트·끝 끊김), 떨어지는 방울·닿는 곳 튀김은 공유 파티클 `PaintArena.EmitDroplets`) / 레일건(2초 모으기(35% 미만은 안 나감), 모으는 동안 걷기 절반, 사거리 20~40 m·데미지 45~120, `PaintBallistics.TracePierce`로 사람 관통·벽에서 멈춤, 벽에 닿으면 끝점 크게 터짐·칠함, 허공이면 작은 덩어리(`ShowFizzle`)만 + 지나간 바닥 0.8 m마다 칠함, 충전은 `_railCharge`(소유자 쓰기 byte)로 원격에도 코일·구슬·60% 이상 조준선, `BeamRpc` 빔, 반동 = 총 튐 + `PlayerLocomotion.Push` 0.7 m 밀림(데스크톱만, VR은 멀미 때문에 밀지 않음), 쏜 뒤 1.5초 식는 중) / 대걸레(1.2 m, VR은 트리거 누른 채 빠르게 휘두르면 `SwingRpc(swingId)` 구간 캡슐 판정 50 — 트리거 한 번에 한 번, 한 번 휘두르기에 같은 사람 한 번, 끝나고 0.45초 쿨다운 + 칠하기 + 끝에 3방울, 데스크톱은 클릭 순간 0.15초 자동 휘두르기(쿨다운 중 클릭은 버림); 걸레를 바닥에 대고 움직이면 `WipeRpc` 닦기(0.6 칠하기, 발 닿은 사람 25), 데스크톱은 길게 누르고 걷기) / 물감 폭탄(누르는 동안 궤적 점선 앞 55%(`JobExperience/TrajectoryDot`), 놓으면 던짐, 닿은 곳 반지름 2 m 칠하기 + 거리에 따라 60~21 데미지, `BurstRpc`로 터지는 모습). 무기 enum 값은 그대로(Railgun = 3, Mop = 4). 공 여러 개·퍼짐은 샷 번호로 정해져 모든 기기가 같다. 공 속도·중력·비행 시간은 무기마다 다르다(`PaintBallistics.PositionAt`에 중력 전달).
  - 잉크 충전팩 `InkPackSpawner`(아레나 NetworkObject): 서버가 칠할 수 있는 낮은 바닥에 최대 6개(`NetworkList<Vector3>`), 발이 1 m 안이면 잉크 +60(가득이면 안 먹음), 10초 뒤 다른 곳에 다시 생김. 내 색 바닥 위(`PaintPlayerState.OnOwnColor`, 서버 0.25초마다 `ColorAt`)에서는 잉크 회복 대기 ½·속도 ×2.
  - 필살기(지시서 006, `PlayerPaintGun.Special.cs`): 내 색으로 새로 바꾼 칸 500개 = 게이지 100(`_special`, 다운시키면 +15, 필살기 중·필살기 착지 칠하기는 안 참), 주로 쓰는 손 A/X·데스크톱 G → `StartSpecialRpc`. 슈터 물감 비 / 개틀링 폭주 연사 / 호스 물대포 / 레일건 오버차지 = 수치 바꾸기형(`PaintWeapons.Get(type, special)`, `FireRpc`의 `special`을 서버가 `ServerAcceptSpecialShot`으로 확인) / 대걸레 회오리 / 폭탄 비 = 서버 코루틴(물감 비는 방울마다 그때 시전자 발 위치 중심 = 따라다님, 폭탄 비는 조준점 고정), 낙하 위치는 `SpecialStartedRpc` 시드로 모든 기기가 같다. 필살기 중 무기·색 변경 거절, 다운·초기화로 끝남. 일반 물감 폭탄은 벽(normal.y < 0.7)에서 한 번 튕긴다(서버 `Trace`·클라 `StepProjectile` 같은 1/60초 구간). 데미지 숫자 `PaintDamageNumbers`는 쏜 기기에만(`HitRpc`의 damage·downed).
  - 장식 포인트(지시서 026): 서버 `PaintPlayerState`가 필살기 게이지가 세는 칸 100칸마다 +5, 다운시키면 +10(상수 `PointCellsPerAward`·`PointsPerCellAward`·`PointsPerDown`, 캐릭터 없이 입장·PC 번호 1~99 밖이면 안 쌓음 — 범위 밖 id가 묶음에 들면 서버가 묶음 전체를 400으로 거절하므로) → `_pointsEarned`(HUD `포인트 +N`, 오르면 1.5초 노랑) + `Server/PointsReporter`(Server·Host에서 `NetworkBootstrap`이 만듦, 설정 IP와 상관없이 `127.0.0.1:{httpPort}/api/points`로 10초마다, 실패하면 모아 두고 재시도, 4xx는 버림). 024·025는 `PointsReporter.Add(characterId, n, reason)`로 적립.
  - HUD `PaintHud`(내 기기, 아레나 안): VR은 총을 들지 않은 손 위 작은 판(HP·잉크·무기·내 색 %, 맨 아래 내 순위 줄 "2위 · 1위와 −4.3%" — 진행 중 오르면 1초 노랑 + 소리, 내려가면 빨강), 데스크톱은 왼쪽 아래 OnGUI, 다운이면 아레나 안에 있는 동안만 눈앞 회색 판, VR 눈앞과 PC `DesktopMenu`에 준비·시작·물감 폭풍·막판 10초·종료(서버 확정 1위 + "나 2위 · 빨강 18.5% · 다운 2 · 칭호"), 나와 관련된 다운 알림 3초(서버가 실제 더한 코인·필살기 증가량). 다른 사람 머리 위 `PaintNameTag`: 별명(그 사람 색) + HP 바, 아레나 안에서만.
- Windows 빌드(클라이언트·서버)도 Quest와 같은 `Mobile` 품질만 쓴다 (`PC` 품질의 Forward+·SSAO 렌더러에서 월드가 안 그려졌음).
- 총 놀이는 실제 총이 아닌 **물감총**(맞으면 물감이 묻음).
- 거울(지시서 020·027): 광장 북쪽 벽(`PanelWallZ` 12.85)에 거울 5개 한 줄(x −4.4·−2.2·0·2.2·4.4, 유리 0.4~1.6 m, 원본 `CharacterMirror` + `CharacterMirror_1~4`) + 거울마다 위에 캐릭터 패널(중심 y 2.25, `CharacterSelectPanel` + `_1~4`, 데스크톱 ←→는 한 프레임에 한 패널만) + 마을 포토존 1개. 스폰 20곳은 그 정면 z 2.7~7.5. 광장만 다시 적용: `WorldBuilder.ApplyPlazaMirrorRow()`(원본 거울 갱신 → 마을 거울 다시 복제 → 줄·사진 안내판(스폰 동쪽 (8, 6))·스폰·광장 구역 roots, 저장). `CharacterService.LoadList`는 성공 목록을 4초 캐시하고 받는 중인 요청을 같이 기다린다(패널 여러 개여도 기기당 5초에 1번). 기기마다 0.25초에 한 번 내 머리에서 거울 앞 10 m 이내의 가장 가까운 거울 하나를 고른다. 선택된 거울만 스텐실 마스크(큐 2498)·깊이 비우기(`MirrorDepthClear`, 큐 2499)·아바타를 켠다. 나머지는 하늘빛 배경판을 보인다. 관제 화면은 관전 대상을 기준으로 고르고, 자유 관전에서는 거울 앞 6 m 내에서 가장 가까운 플레이어와 거울 한 쌍을 고른다.

## Quest 빌드 설정

- Platform: **Android**, Scripting Backend: **IL2CPP**, Target Architecture: **ARM64**
- Target API Level: **34** (Meta Store 몰입형 앱 범위 32~34, 자동(최고 설치)이면 36이 들어가 업로드 검사에 걸림), Min 32
- XR Plug-in Management: **OpenXR** + Meta XR feature group (Meta XR SDK 사용)
- Color Space: **Linear**, Render Pipeline: URP (Quest용 권장 설정 사용)
- Texture Compression: **ASTC**
- **Android에서 HTTP(비 HTTPS) 통신 허용**이 필요하다 (Player Settings → Allow downloads over HTTP: Always allowed). 로컬 LAN이므로 HTTPS를 사용하지 않는다.

## 성능 가이드 (Quest)

- 목표 프레임: 72fps 이상 유지
- 월드: 정적 오브젝트는 Static 지정 + 라이트 베이크, 실시간 그림자 최소화, 드로우콜 최소화
- 런타임 PNG는 비압축(RGBA32)으로 장당 약 4~5MB → 동시 접속 인원 × 텍스처 크기를 염두에 둘 것
- 장식 프리팹은 저폴리, 머티리얼 공유

## 설정

- 서버 주소는 `config.json`에서 읽는다:
  1. `Application.persistentDataPath/config.json` (있으면 우선 — adb로 덮어써서 재빌드 없이 IP 변경 가능)
  2. 없으면 `StreamingAssets/config.json` (기본값)
```json
{ "serverIp": "192.168.50.100", "gamePort": 7777, "httpPort": 8081 }
```
- **빌드 시 서버 IP 자동 적용** (`Assets/Editor/BuildServerIp.cs`, 기본 켜짐): Quest·Windows 빌드 직전에 StreamingAssets의 `serverIp`를 빌드하는 PC의 LAN IP(기본 게이트웨이가 있는 어댑터)로 바꿔 넣고, 빌드 후 원래대로 되돌린다. 즉 **서버로 쓸 PC에서 빌드**하면 따로 설정할 필요가 없다. 끄기: `Tools/Build/Use This PC IP As Server`. 우선순위: 실행 인수(`-serverIp`, Windows) > persistentDataPath/config.json(adb push) > 빌드에 들어간 StreamingAssets 값.
- **디버그 도구** (`Scripts/Debug/`, 지시서 004): config `"debug": true` 또는 Windows `-debug`(에디터는 항상)일 때만 켜짐. 데스크톱 F1 창(이동·치트·성능·로그 탭), F2 성능 줄, F3 날기, F4 속도 ×1/2/4, F5 무적, F6 무한 잉크, F7 스스로 다운, F8 즉시 부활. VR은 설정 창 "디버그" 버튼 → 옆 판(`DebugVrPanel`, `WorldBuilder.BuildSettingsMenu`가 만듦). 치트는 플레이어 프리팹의 `DebugCheats`(서버 권한, 서버도 debug/Host일 때만 허용). 순간이동 9곳은 `DebugTeleports.All`(9번 = 레이스 출발).
- **로그 전송** `LogShipper`(debug 무관, 항상): 모든 기기의 Warning 이상을 5초마다 캐릭터 서버 `/api/logs`로 보냄(같은 메시지는 `×N`, 실패 시 보관 후 재전송). 서버 PC에서 `Server Control` 창 "기기 로그 폴더 열기".

## 빌드 & 배포

- 빌드는 에디터 메뉴와 커맨드라인(`-batchmode -executeMethod BuildScript.BuildQuest`) 모두 지원하는 `Assets/Editor/BuildScript.cs`로 한다. 출력 경로: `Builds/Quest/app.apk`
- Quest 릴리스 서명: `BuildQuest`가 저장소 밖 `../Keystore/jobexperience.keystore`(별칭 `jobexperience`, 비밀번호 `../Keystore/password.txt`)로 빌드 동안만 서명한다(ProjectSettings에 남기지 않음). 없으면 경고 후 디버그 키. 키를 잃으면 Meta 릴리스 채널에 같은 앱 업데이트를 못 올리므로 폴더를 따로 백업한다. 배포는 USB(`tools/deploy.ps1`). Meta 릴리스 채널은 한국 계정 참가 불가("Our policies do not permit users from South Korea", 2026-11-12 확인)라 쓰지 않는다.
- 서버 PC용 빌드: `Tools/Build/Build Server (Windows)` → `Builds/Server/JobExperienceServer.exe`. Dedicated Server 모듈 대신 일반 Windows 플레이어를 `-batchmode -nographics -server -logFile server.log`로 실행한다. 에디터에서는 `NetworkManager`의 `NetworkBootstrap._editorRole`(Server/Host/Client) 또는 서버 컨트롤 창의 Host/Server 선택으로 역할을 고른다.
- **서버 관제 앱** (지시서 017, `Scripts/Server/`): 같은 exe를 `Builds/Server/서버_관제.bat`(`-server -serverIp 127.0.0.1` 창 모드 1600×900)으로 실행하면 Unity 없는 서버 PC에서 운영한다. 화면 있는 Server 역할이면 `NetworkBootstrap`이 `ServerConsole`(050, UI Toolkit `UI/Resources/ServerConsole/`, Tab 숨김)을 붙인다 — 에디터 "게임 서버로 Play"(Server)도 같음.
  - 캐릭터 서버 `CharacterServerProcess`: 폴더 = `-characterServerDir` → PlayerPrefs → exe 기준 `../../../3D_Paninting/Server` 등. 처음 health가 안 오면 `.venv` python(없으면 `uv run`)으로 자동 시작(`-noCharacterServer`면 안 켬, 이미 8081이 응답하면 "외부에서 실행 중"으로 두고 끄지 않음), 꺼지면 5초 뒤 재시작(1분 3번이면 멈춤), 창을 닫으면 자기가 켠 것만 `taskkill /T`. 로그 `Builds/Server/Logs/character-server.log`(이어 쓰기). 에디터에서는 상태만(켜고 끄기는 Server Control 창).
  - 관제 이동은 입장·부활 대기 중이면 단일·전체 모두 제외한다. 이동 중 연결이 끊기면 자체 페이드만 복구한다.
  - 관제 패널(050): 런처와 같은 로고·색, 오른쪽은 관전 카메라. 게임·캐릭터 서버 상태, 등록·접속 수, FPS·메모리·가동 시간 상시 표시. [접속자] 구역 필터·[보기] 따라가기·[관리] 개인별 이동과 퇴장·[모두 경기장으로](필터 무관, 확인 대상만 재검사)·자동 관전·전체 공지(60자, Enter, 최근 3건). [경기 운영] 물감 점유율·라운드·물감 초기화·코인 초기화(모든 PC 적립분만)·레이스와 미로 상위 3개·기록 초기화·귀신 설정. [서버 관리] 학생 PC 관리·사진 카드 등 바로가기, 캐릭터 서버 폴더·시작·중지·최초 설치·자동 재시작·LAN 주소. [로그] 게임 서버 200줄·캐릭터 서버 파일 끝·자동 스크롤.
  - 관찰 카메라 `ServerObserverCamera`(MainCamera 태그 → `WorldZones`·`CharacterGallery`가 이 위치 기준): 오른쪽 드래그 시선, WASD·Q/E, Shift ×3, 휠 속도, 1~9 = `DebugTeleports.All` 자리, 0 = 광장 위. 화면 있는 서버는 플레이어 캐릭터도 받아 입힌다(헤드리스는 안 받음).
  - 기기 메시지 `ServerMessages`(NGO named message): `JE.Announce` 공지 → `AnnouncementDisplay`(VR 눈앞 1.2 m 판 / 데스크톱 위 배너, 6초), `JE.ToPlaza` → `NetworkPlayer.MoveRigToSpawnPoint`, `JE.ToZone`(byte `ZoneKind`, 지시서 024) → `NetworkPlayer.MoveRigToZone`(광장 = 스폰 지점, 그 밖은 포털처럼 페이드 → `WorldLayout.HallOf(kind)`에서 번호대로 0.9 m 간격 7칸×3줄 + 부활 위치, 다운 중이면 무시). 예전 `JE.ToArena`도 받는다(경기장으로). 퇴장은 `DisconnectClient(id, KickReason)` → 클라이언트가 사유를 보고 자동 재접속 안 함 + 안내 고정.
  - 관전 화면(지시서 018, 서버 PC 모니터를 프로젝터로 복제해 기다리는 학생에게 보여 줌): Tab으로 패널을 숨기면 `SpectatorView`(UI Toolkit, `Assets/_Project/UI/Resources/Spectator/`·토큰 `UI/Theme/Tokens.uss`·폰트 Pretendard)가 모드 칩·킬 알림·지금 보는 사람 카드·경기장 점수 상위 5색을 띄운다(이름 옆에 접속 번호 `#id`, 별명이 겹칠 수 있어서)(운영 정보는 안 보임, Tab 안내는 3초만). 자동 관전 `SpectatorDirector`: 모드 끔/경기장(`WorldZones` 구역 1)/광장(구역 0)/레이스(052c, 파티 라운드 중엔 선두 ↔ 통과선 바로 밖 `RaceParty.ServerSpotlight`, 칩에 `RaceParty.SpectatorStatus`)/전체, 키 `O` 모드 순환·`N` 다음 사람, 8초씩, 최근 5초 볼거리(맞음·다운) → 경기장 안 → 오래 안 본 순, 다운시키면(3초 넘게 봤으면) 다운시킨 사람으로 끼어듦, 보던 사람이 다운되면 2초 뒤 다음, 대상 0명이면 전경 돌기, 카메라를 직접 움직이거나 [보기]면 꺼짐. `Tab`은 `ServerConsole.Update`에서 입력 포커스를 비우고 관제 패널과 전체 관전을 전환한다. 확인창에서는 전환하지 않는다. `Esc`는 확인창 취소 또는 입력창 빠져나오기. 방송 카메라(`ServerObserverCamera.Broadcast`): 머리 방향 뒤 4 m·위 2.5 m, 벽은 SphereCast로 피함, 사람이 바뀌면 끊어서 옮김.
  - 서버 화면 물감: 물감 그리기 RPC는 `NetworkVisuals.Renders(this)`(클라이언트, 또는 화면 있는 서버)로 판단 → 관제 화면에도 바닥 물감·공·몸 물감·총·이름표가 보인다. 헤드리스 서버는 그대로 안 그림.
- 데스크톱 테스트 클라이언트: `Tools/Build/Build Windows Client` → `Builds/WindowsClient/JobExperienceClient.exe` + `클라이언트_이PC서버.bat`(`-client -serverIp 127.0.0.1`, 창 모드). 헤드셋이 없으면 `PlayerLocomotion` 데스크톱 모드(WASD 이동, Space 점프, Q/E 회전, 화면을 클릭하면 마우스 잠금 시선(클릭은 그대로 총·카메라), 잠금 아닐 때 오른쪽 드래그 시선), 캐릭터는 좌상단 ID 입력으로도 선택. 실행 인수 `-serverIp/-httpPort/-gamePort`가 config.json보다 우선, `-characterId n`은 `LocalPlayerChoice` 처음 값(타이틀이 목록에 있으면 미리 고름).
  - 학생 PC 게임(지시서 022): 학생이 `/download`에서 `GameClient_{n}.zip`을 받아 `게임_시작.bat`. `DesktopMenu`(UI Toolkit, `UI/Resources/Desktop/`, 헤드셋 없는 리그에서만 `PlayerLocomotion`이 만듦, 서버 실행은 제외): 가운데 조준점(잠금 중), 아래 구역별 조작 힌트, Esc 메뉴(조작법 표·광장으로 돌아가기(다운 중 아님 → `MoveRigToSpawnPoint`)·계속하기·종료). 메뉴와 열고 닫는 프레임에는 `DesktopMenu.BlocksInput`으로 게임 입력을 막고, 누른 채 닫은 버튼은 놓은 뒤 받는다. 좌우 키와 디버그 ID 입력은 접속 후 광장만 허용한다. 클릭 다음 프레임에 잠그고, 그 클릭이 OnGUI 창에 들어갔으면 잠그지 않는다.
- 에디터 `Tools/Build/Quest Devices` 창: USB로 연결된 Quest 목록, 설치된 앱 버전·설치 시각과 `Builds/Quest/app.apk`가 같은 빌드인지(SHA-256 비교, versionCode는 빌드마다 안 올리므로) 표시, 기기별·모두 설치(`deploy.ps1` 호출, config.json 파일을 고르면 그것을, 비우면 APK 안 `assets/config.json`을 꺼내 기기에 push — 기기에 예전에 넣은 config.json이 APK 값보다 우선하므로), 기기별 `완전 삭제`(확인 창, `adb uninstall`로 앱·로컬 데이터 삭제, 기기의 config.json도 사라지며 복원 안 함, `pm list packages -u`로 패키지 부재 확인). 앱 이름 변경은 Product Name 변경 후 APK 재빌드·설치 필요.
- 배포 스크립트: `tools/deploy.sh` (Windows는 `tools/deploy.ps1`)
  - `adb devices`로 연결된 모든 Quest에 병렬로 `adb install -r`. 서명이 다르거나(디버그 ↔ 릴리스 키) 더 높은 버전이 깔려 있으면 기기의 `config.json`을 받아 두고(`-Config`가 없을 때) 지운 뒤 다시 설치하고 되돌린다
  - `config.json`을 각 기기의 persistentDataPath로 push하는 옵션
  - 기기별 성공/실패 결과(실패면 adb 오류 마지막 줄)를 마지막에 요약 출력
- 사전 조건: 모든 Quest 개발자 모드 ON, USB 디버깅 허용 완료 (행사 전 준비)
- 현장 배포는 USB 허브 연결을 기본으로 한다 (Wi-Fi ADB는 보조 수단).
- 설명 영상: `docs/video/README.md` (대사 `tts_script.txt`, 조립 `uv run tools/video/make_video.py` → `Builds/Video/설명영상.mp4`, Unity Play 녹화 `Assets/Editor/VideoCapture.cs` = 메인 카메라 JPG 프레임(게임 시간 30fps) + ffmpeg, 카메라 경로 `Fly`·예약 `At` → `Builds/Video/clips/S{장면}.mp4`).

## 폴더 구조 (권장)

```
Assets/
  _Project/
    Scenes/          # Title·World(빌더 생성물), TestScene(둘의 원본)
    Scripts/
      Network/       # NGO 연결, 플레이어 스폰/동기화
      Character/     # 런타임 로더, 아바타 몸·애니메이션 (AccessoryDatabase는 공유 패키지)
      Player/        # 이동, 설정 창, 조작 설정
      Paint/         # 물감총 아레나
      Title/         # 타이틀 메뉴·무대 연출
      Server/        # 서버 관제 앱 (창 모드 서버 패널·관찰 카메라·캐릭터 서버 프로세스·공지/퇴장 메시지)
      UI/            # UiPalette: uGUI·OnGUI 색 상수 (UI/Theme/Tokens.uss와 같은 값, 기준 docs/design/ui-guide.md)
      World/         # 월드 인터랙션, 스폰 포인트
      Config/        # config.json 로딩
    Prefabs/
      NetworkPlayer.prefab   # 장식 프리팹은 공유 패키지에 있음
    Art/
    UI/              # UI Toolkit: Theme/(Tokens.uss·tss), Fonts/(Pretendard), Resources/(런타임에 만드는 화면의 UXML·USS·PanelSettings)
  Editor/
    BuildScript.cs
    Tests/           # EditMode 테스트 (UiPaletteTests: Tokens.uss ↔ UiPalette)
  StreamingAssets/
    config.json
tools/               # deploy.sh / deploy.ps1, seed_test_characters.py (샘플 업로드)
  video/             # make_video.py: 설명 영상 조립 (edge-tts + ffmpeg, 절차는 docs/video/README.md, Claude 스킬 make-video)
# 색칠 앱·캐릭터 서버·스캔 변환·공유 패키지·규약은 저장소 3D_Paninting
```

## 코딩 규칙

- C# 네이밍: 클래스/메서드 PascalCase, private 필드 `_camelCase`, `[SerializeField] private` 선호
- 네트워크 코드는 서버 권한(server-authoritative)을 기본으로 한다. 단, 플레이어의 머리/손 위치는 반응성을 위해 클라이언트 권한(Owner authoritative NetworkTransform)으로 동기화한다.
- Meta SDK가 생성한 파일, Packages/, Library/는 직접 수정하지 않는다.
- Enter Play Mode Options로 **도메인 리로드가 꺼져 있다**. 정적 필드·이벤트는 Play 사이에 남으므로, 정적 상태는 `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]`로 초기화한다. 에디터 도구가 씬을 바꾼 뒤에는 `EditorUtility.RequestScriptReload()`로 남은 콜백을 비운다.
- 새 기능은 에디터(Meta XR Simulator 또는 Link)에서 먼저 확인한 뒤 Quest 실기기에서 테스트한다.
- 개발 도구: **MCP for Unity**(`com.coplaydev.unity-mcp`, v10.2.0 고정, uv 필요)로 두 에이전트(Claude Code·Codex 모두 설정됨)가 에디터의 씬·컴포넌트·콘솔을 직접 조회/수정한다. 연결은 Unity `Window > MCP for Unity`.
- 씬/프리팹 파일(.unity, .prefab)은 텍스트 병합이 어려우므로 큰 수정은 사용자에게 먼저 확인한다.

## 미정 사항 (결정되면 업데이트)

- [x] Unity 버전 / Meta XR SDK 버전: Unity 6000.3.23f1, Meta XR SDK 207.0.0 (Core + Interaction), OpenXR 1.18.0, NGO 2.13.3
- [x] 최대 동시 접속 인원: 10~20명 (스폰 20곳)
- [x] 캐릭터 모델 리그: 공유 패키지 `character_vr_paint3d.fbx` (Root/Hips/Spine/Chest/Neck/Head, 좌우 Shoulder/UpperArm/LowerArm/Hand/Hand_Socket/Hand_Grip, UpperLeg/LowerLeg/Foot)
- [x] VR에서 캐릭터 몸체 표현 방식: 머리 추종 전신 + 코드 애니메이션(`AvatarAnimator`, 팔 두 본 IK·걷기·아이들)
- [x] 월드 콘셉트 및 활동 내용: 위 "체험 월드" 참고
- [x] 의자 종류: **회전 의자 필요** (스틱 회전을 없앴으므로 몸을 돌려 방향을 바꾼다)
- [x] 서버: `3D_Paninting/Server`(FastAPI)로 통일, 포트 8081 (8080은 MCP for Unity 기본 포트, 이 개발 PC의 8000은 Unreal이 사용)
- [x] 스캔 도구: 휴대폰 사진 → `/scan` 업로드 → TRELLIS.2 AI 생성(후보 3개, 1장 약 3분) → 운영자 선택 → 서버 등록
- [x] 스캔 시점: 행사 중 (런타임 GLB 로드, 앱 재빌드 없음)

## 네트워크 현장 세팅 체크리스트

- [ ] 공유기 관리자 비밀번호 변경, SSID/비밀번호 설정 (WPA2 이상)
- [ ] 5GHz 전용 SSID, 고정 채널(주변 AP와 겹치지 않는 채널), 대역폭 80MHz
- [ ] 무선 격리(AP 격리) **OFF**
- [ ] 서버 PC: DHCP 고정 할당(예: 192.168.50.100), 가능하면 유선 연결
- [ ] 서버 PC 방화벽: TCP 8081(HTTP), UDP 7777(NGO) 인바운드 허용, 네트워크 프로필 "개인"
- [ ] Quest 전 기기 Wi-Fi 등록 및 Quest 브라우저에서 `http://192.168.50.100:8081/api/characters` 접속 확인
- [ ] 전 인원 동시 접속 리허설 (행사 전)
