# 008 — 스캔 공유 라이브러리: 서버 (클리닝·경량화·썸네일·공유)

상태: 검토 완료

## 목표
행사 당일 운영자가 폰(Scaniverse / Polycam 기기 내 처리)으로 학생이 가져온 물건을 스캔해 서버에 올리면,
서버가 메쉬를 청소·경량화하고 썸네일을 만들어 **모든 학생이 쓸 수 있는 공유 스캔 장식**으로 등록한다.
색칠 앱(지시서 009)이 목록·GLB·썸네일을 내려받고, VR(지시서 010)이 표시한다.

이 지시서는 **페인팅 툴 저장소 `D:/Unity/3D_Paninting`** 의 서버·규약만 고친다 (AGENTS.md: 지시서가 명시할 때만 고침 → 여기서 명시).

참고: 스캔 입력은 폰 앱 GLB 대신 **여러 각도 사진 → AI 3D 생성(TRELLIS 계열)** 으로 바뀔 수 있다 (시험 중). 그래도 이 지시서의 청소·경량화·썸네일·공유·API는 그대로 쓰고, 업로드 입력(사진)과 생성 단계는 나중 지시서에서 앞에 붙인다. 이 지시서에서는 GLB 등 기존 형식 업로드를 그대로 둔다.

## 범위
- 수정할 파일 (모두 `D:/Unity/3D_Paninting/` 기준):
  - `Server/tools/convert_scan.py` — 클리닝 단계, 기준 강화, 썸네일 렌더, 인수 4개
  - `Server/glb.py` — 기준 강화
  - `Server/scans.py` — 썸네일 경로 전달, `owner` 제거·`name` 추가, 라이브러리 상한
  - `Server/storage.py` — `ScanStore`: 썸네일 저장·읽기, 삭제, 공유 판정
  - `Server/main.py` — `/api/scans` 업로드·목록·삭제, `/scans/{file}` PNG 허용, 캐릭터 업로드의 스캔 판정
  - `Server/contract.py` — `UNKNOWN_SCAN` 주석만 ("등록되지 않은 스캔")
  - `Server/static/scan.html` — 운영자용 업로드·목록·삭제 페이지
  - `Server/tests/test_api_v2.py` — 아래 완료 조건의 테스트
  - `Server/README.md`, `Contract/CONTRACT.md` — API·규약 문구
- 새로 만들 파일: 없음
- 건드리면 안 되는 것: 공유 패키지 C#(`Packages/com.wonju.character-shared`), 색칠 앱 `Assets/`, 캐릭터 API(`/api/character`, `/api/characters`)의 응답 형식, 이 저장소(JobExperienceWorld)

## 재사용할 기존 코드
- `Server/scans.py` — `ScanJobs`(대기열·작업 상태), `blender_converter`(Blender 서브프로세스 + 보고서 JSON). 구조 그대로, 인수만 늘린다.
- `Server/tools/convert_scan.py` — `import_file`, `join_meshes`, `triangulate`, `decimate`, `single_texture`, `bake_to_single_texture`, `normalize_transform`, `export_glb`. 새 단계는 이 사이에 끼운다.
- `Server/glb.py` — `inspect()` 재검사. 상수만 바꾼다.
- `Server/storage.py` — `ScanStore`, `_write_json_atomic`, `secrets.token_hex(4)` ID.
- `Server/tests/test_api_v2.py` — 가짜 `converter`를 넣는 기존 스캔 테스트 픽스처.

## 설계

### 1. 경량화 기준 (convert_scan.py · glb.py 둘 다)
| 상수 | 지금 | 바꿀 값 |
|---|---|---|
| `MAX_TRIANGLES` | 10_000 | **6_000** |
| `DECIMATE_TARGET` (convert만) | 9_500 | **5_700** |
| `MAX_TEXTURE` | 1024 | **512** |
| `MAX_BYTES` | 5 MB | **2 MB** |
| `MAX_LENGTH` | 0.5 | 0.5 (그대로) |

이유: 공유 라이브러리라 VR 한 기기에 고유 스캔이 최대 40종까지 올라온다. 512²는 장당 약 1.3 MB(밉맵 포함).
`bake_to_single_texture`의 새 이미지 크기도 `MAX_TEXTURE`를 쓰므로 자동으로 512가 된다.

### 2. 클리닝 (convert_scan.py, 새 함수 `clean(obj) -> dict`)
`main()` 순서: `import_file` → `join_meshes` → **`clean`** → `triangulate` → (필요하면) `decimate` → `single_texture` → `normalize_transform` → `export_glb` → **`render_thumbnail`**.

`clean`은 bmesh로 아래를 순서대로 하고 `{"removedIslands": int, "floorRemoved": bool, "holesFilled": int}`를 돌려준다. 보고서에 그대로 합친다.
1. `bmesh.ops.remove_doubles(dist=0.001)` (스캔 단위는 m 가정. Polycam·Scaniverse GLB는 m)
2. 넓이 < 1e-10 인 면 삭제 (`bmesh.ops.delete(context="FACES")`), 이어서 면 없는 정점 삭제
3. **떠 있는 조각 제거** `remove_islands(bm, ratio=0.05)`: 면 연결(공유 변)로 덩어리를 나누고 덩어리별 표면적 합을 구해, 가장 큰 덩어리 넓이 × 0.05 미만인 덩어리의 면을 지운다. 지운 덩어리 수를 센다.
4. **바닥 판 제거** `remove_floor(bm) -> bool` (보조 수단, 조건이 모두 맞을 때만):
   - 세로축은 Blender Z. 정점 Z의 하위 3 % 분위값 `z0`.
   - 아래층 = `z0 + 0.01` 이하 정점, 위층 = `z0 + 0.05` 이상 정점. **아래층 XY 바운딩박스 넓이 ≥ 위층 XY 바운딩박스 넓이 × 1.5** 일 때만 바닥으로 본다 (바닥 판은 물건 밖으로 넓게 퍼져 있음).
   - 위층 정점이 없으면(물건 높이 5 cm 미만) 하지 않는다.
   - 모든 정점이 `z0 + 0.01` 이하인 면을 지운다 → 다시 3번(`remove_islands`)을 돌린다.
   - 조건이 안 맞으면 아무것도 하지 않는다. 컵·상자처럼 밑면이 평평한 물건은 밑면 넓이가 몸통과 비슷하므로 지워지지 않는다 (Claude Code가 Blender로 확인).
5. **구멍 메우기**: `bmesh.ops.holes_fill(bm, edges=경계변, sides=30)` — 변 30개 이하 구멍만. 채운 면 수를 센다.
6. 법선 바깥쪽: `bmesh.ops.recalc_face_normals(bm, faces=bm.faces)`
7. 끝난 뒤 면이 **200개 미만**이거나 바운딩박스 가장 긴 변이 **0.01 m 미만**이면 `RuntimeError("청소 후 남은 메쉬가 너무 작습니다 (바닥만 스캔되었을 수 있음)")`.

주의: `clean`은 `obj.data`(메쉬)만 바꾸고 UV·재질은 그대로 둔다 (bmesh는 UV 레이어를 유지함).

### 3. 썸네일 (convert_scan.py, `render_thumbnail(obj, path) -> None`)
- 인수: `convert_scan.py -- <입력> <출력.glb> <보고서.json> <썸네일.png>` (4개). 사용법 문구도 고친다.
- 엔진 `BLENDER_WORKBENCH` (GPU 없는 서버 PC에서도 빠름), `shading.color_type = "TEXTURE"`, `light = "STUDIO"`, `film_transparent = True`, 256×256, PNG RGBA.
- 카메라: 원점(정규화 후 피벗) 기준 방위각 30°, 고도 20°, 화각 40°에서 바운딩 구가 화면의 85 %를 채우는 거리.
- 실패해도 변환은 성공으로 둔다: `report["thumbError"] = "..."`, 파일 없음.

### 4. 저장소·작업 (scans.py, storage.py)
- `blender_converter`: `Converter = Callable[[Path, Path, Path], dict]` — (입력, 출력 GLB, 썸네일 PNG). Blender 명령에 썸네일 경로를 넘긴다.
- `Job`: `owner` 필드 제거 → `name: str`(표시 이름).
- `ScanJobs.submit(name, source_name, data)`.
- `ScanStore.add(glb: bytes, thumb: bytes | None, info: dict)`:
  - `scans/{id}.glb`, 썸네일이 있으면 `scans/{id}.png`
  - 항목: `{"itemId": "scan_{id}", "source": "scan", "file": "scans/{id}.glb", "thumb": "scans/{id}.png" | null, "name": name, "createdAt", "triangles", "bytes", "textureSize", "dimensions", "cleaning": {...}}`
  - 기존 `scans.json`에 `owner`만 있고 `name`이 없는 항목은 읽을 때 `name = "스캔"`, `thumb = null`로 채운다 (지우지 않음).
- `ScanStore.list()` — 인수 없음, 전체, `createdAt` 순.
- `ScanStore.is_registered(entry) -> bool` — `itemId`가 있고 `file`이 같으면 True (소유자 판정 없음). `is_registered_for` 삭제.
- `ScanStore.remove(item_id) -> bool` — glb·png·색인 항목 삭제, 색인 원자적 저장.
- `ScanStore.read(file_name)` — 접미사 `.glb` 또는 `.png` 허용 (경로 탈출 검사는 그대로).
- **라이브러리 상한** `MAX_LIBRARY = 40` (scans.py 상수): `등록된 수 + queued/converting 작업 수 >= 40`이면 업로드를 409로 거절.

### 5. API (main.py)
| 메서드 | 경로 | 변경 |
|---|---|---|
| POST | `/api/scans` | form `name`(필수, 앞뒤 공백 제거 후 1~12자, 아니면 400) + `file`. `id` 폼 필드는 받지 않는다. 상한이면 409 `"스캔 장식이 가득 찼어요 (40개). 안 쓰는 스캔을 지워 주세요."` |
| GET | `/api/scans` | `{"scans": [...], "max": 40, "canManage": bool}` — `owner` 쿼리 제거. `canManage` = 요청이 서버 PC 자신(`request.client.host in {"127.0.0.1", "::1"}`)에서 왔는가 |
| DELETE | `/api/scans/{itemId}` | **새로 추가**. `canManage`가 아니면 403. 없으면 404. 성공 204 |
| GET | `/scans/{file}` | `.png` 썸네일도 돌려줌 (`image/png`), GLB는 그대로 `model/gltf-binary` |
| POST | `/api/character` | 스캔 판정을 `lambda entry: scan_store.is_registered(entry)`로 |

- 이미 캐릭터 JSON이 참조하던 스캔을 지워도 캐릭터 파일은 고치지 않는다. 다음 업로드 때 서버가 `UnknownScan`으로 버리고, VR·색칠 앱은 GLB를 못 받으면 그 장식만 건너뛴다(기존 규칙).
- 삭제를 서버 PC로만 막는 이유: 학생 PC·Quest도 같은 공유기에 있으므로, 공유 라이브러리를 아무나 지우지 못하게. 업로드는 운영자 폰에서 해야 하므로 막지 않는다.

### 6. 업로드 페이지 (static/scan.html)
- 학생 번호 입력 대신 **이름 입력**(최대 12자, 예: "초록 공룡") + 파일 선택 + 보내기.
- 진행 표시: 대기 중 → 변환 중 → 완료(썸네일 표시) / 실패(서버 오류 문구 그대로).
- 아래에 **전체 스캔 목록**: 썸네일(없으면 회색 상자) + 이름 + 삼각형 수, `n / 40`. `canManage`면 각 항목에 [지우기] 버튼(확인 창 후 DELETE).
- 폰 화면용 큰 글씨 그대로 (기존 스타일 유지). 5초마다 목록 새로고침.

### 7. 문서
- `Contract/CONTRACT.md`: 스캔 기준(6,000 / 512 / 2 MB), "스캔 장식은 모든 학생이 공유, 서버에 등록된 스캔이면 누구나 참조 가능", `UnknownScan` = 등록되지 않은 스캔.
- `Server/README.md`: 위 API 표, 운영 절차(폰 → `/scan`, 서버 PC에서 지우기).

## 완료 조건
- [ ] `cd D:/Unity/3D_Paninting/Server && uv run pytest` 통과
- [ ] 테스트 추가·수정 (가짜 converter 사용, Blender 없이):
  - 이름 없이 업로드 → 400, 13자 → 400
  - 업로드 성공 → 목록에 `name`·`thumb` 있음, `/scans/{id}.png` 200
  - 썸네일 없는 변환 결과도 등록됨 (`thumb: null`)
  - 학생 A 캐릭터 JSON이 아무 등록 스캔을 참조 → 유지 (기존 `test_character_keeps_only_own_registered_scans`를 "등록된 스캔은 누구나 유지, 미등록은 버림"으로 바꿈)
  - DELETE: TestClient 기본 host(`testclient`)는 403, 127.0.0.1로 흉내 낸 요청은 204 후 목록·파일에서 사라짐
  - 40개 등록 상태에서 업로드 → 409
  - `glb.inspect`: 삼각형 6,001개·텍스처 1024 GLB → 문제 보고
  - 기존 `owner`만 있는 `scans.json`을 읽어도 오류 없음
- [ ] `convert_scan.py`는 bpy 외 외부 패키지 없음 (Blender 내장 Python)

## Claude Code가 할 확인
- 서버 PC(이 PC)에 Blender 5.2가 있으면: 실제 스캔 GLB 1~2개로 `blender -b --factory-startup -P tools/convert_scan.py -- in.glb out.glb rep.json thumb.png` 실행 → 보고서의 `removedIslands`·`floorRemoved`, 썸네일 눈으로 확인, `glb.inspect` 통과.
- `Tools/Server/Server Control`로 서버 시작 → 브라우저 `http://127.0.0.1:8081/scan` 업로드·목록·지우기, 다른 기기(폰)에서는 [지우기]가 안 보이는지.
- 바닥 판 붙은 GLB와 밑면 평평한 컵 GLB로 `floorRemoved`가 각각 true / false인지.
- 바닥 제거 임계값(3 % / 1 cm / 5 cm / 1.5배)은 리허설 스캔 10개로 조정 후 이 지시서에 결과 기록.
