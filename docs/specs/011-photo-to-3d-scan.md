# 011 — 사진 → AI 3D 스캔 장식 (TRELLIS.2 작업기 + 후보 고르기)

상태: 완료

담당: Codex
검토: 생략 (실 GPU·폰·Quest 확인은 아래 별도 절차)

추가 검증을 재개해 Quest 장식 표시·색·방향과 색칠 앱 스캔 목록을 사용자가 확인했다. 로컬 연동 완료. 별도 PC Tailscale 연결·다인 부하·72fps 성능 측정은 미실시다. 아래 기록은 시간순이며 최종 결과는 마지막 재개 결과를 따른다.

## 구현 순서
- [x] 기존 서버 테스트 기준선 확인, 사진 API·후보 선택·실패·상한·만료 테스트를 먼저 추가
- [x] urllib 작업기 클라이언트와 별도 생성 스레드, 기존 Blender 대기열의 후보 변환·선택 구현
- [x] API·사진 페이지·2,000 삼각형 기준 및 문서 반영
- [x] GPU 단일 작업 스레드·인증·후보별 실패·정리 기능을 가진 작업기와 설치 문서 작성
- [x] 전체 서버 테스트·작업기 가짜 생성기 테스트·diff 확인, 실장비 미확인 항목 인계

## 목표
폰 스캔 앱 대신, 운영자가 물건 사진 **1장**을 `/scan` 페이지에 올리면 GPU PC의 TRELLIS.2 작업기가 3D 후보 3개(시드만 다름)를 만들고,
서버가 기존 변환(`convert_scan.py`: 청소·경량화·썸네일)을 거친 뒤 운영자가 썸네일을 보고 하나를 골라 공유 라이브러리에 등록한다 (008의 등록 흐름 그대로).
시험 결과(2026-11-05, RTX 4070 Ti SUPER): 1024_cascade 1개 약 60초·VRAM 7 GB 이하, 얼굴 품질은 시드에 따라 크게 달라서 후보 고르기가 필요.

이 지시서는 **페인팅 툴 저장소 `D:/Unity/3D_Paninting`** 의 서버만 고친다 (AGENTS.md: 지시서가 명시할 때만 고침 → 여기서 명시). 선행: 008(검토 완료).

## 범위
- 수정할 파일 (모두 `D:/Unity/3D_Paninting/` 기준):
  - `Server/scans.py` — 사진 작업(생성 → 후보 변환 → 고르기), 작업기 클라이언트
  - `Server/main.py` — 사진 업로드·고르기·다시 만들기 API, 작업기 주소 설정
  - `Server/tools/convert_scan.py` · `Server/glb.py` — 삼각형 기준 (아래 1)
  - `Server/static/scan.html` — 사진 모드 + 후보 고르기 UI
  - `Server/tests/test_api_v2.py` — 가짜 작업기로 테스트
  - `Server/README.md`, `Contract/CONTRACT.md` — 기준·API·운영 절차
- 새로 만들 파일:
  - `Server/worker/trellis_worker.py` — GPU PC(WSL)에서 도는 생성 작업기
  - `Server/worker/README.md` — WSL 설치 절차 (아래 5의 내용을 그대로 정리)
- 건드리면 안 되는 것: 공유 패키지, 색칠 앱, VR, 기존 GLB 업로드 경로(`POST /api/scans`, 그대로 남겨 예비 수단으로 씀), `ScanStore` 형식

## 재사용할 기존 코드
- `D:/ScanLab/gen.py` — 시험에 쓴 생성 스크립트. 작업기의 생성 부분은 **이 코드를 그대로 옮긴다**: BiRefNet 교체(`ZhengPeng7/BiRefNet` + `.float()`), `ImageOps.exif_transpose`, `pipe.run(img, seed=..., pipeline_type="1024_cascade")`, `mesh.simplify(16777216)`, `o_voxel.postprocess.to_glb(..., decimation_target=1500, texture_size=1024, remesh=False)` 후 `glb.export(path)`(webp 확장 쓰지 않음 → PNG 텍스처).
- `Server/scans.py` — `ScanJobs`(대기열·잠금·상한 `MAX_LIBRARY`·`LibraryFullError`), `Converter`, `_convert`의 `glb.inspect` → `store.add` 흐름.
- `Server/storage.py` — `ScanStore.add(glb, thumb, info)`.
- `Server/tests/test_api_v2.py` — 가짜 converter 픽스처.

## 설계

### 1. 기준 변경
- `MAX_TRIANGLES` 6,000 → **2,000**, `DECIMATE_TARGET` 5,700 → **1,500** (convert_scan.py, glb.py, CONTRACT.md). 장식 크기(15 cm 안팎)에서 1,500과 5,500 차이가 안 보였고, 800부터 모서리가 깨짐.
- 작업기가 이미 1,500 근처로 줄여 오므로 Blender Decimate는 대개 돌지 않는다 (Decimate는 UV를 망가뜨려서 피하는 게 좋음).
- 방향: TRELLIS는 사진 찍은 쪽을 glTF +Z(앞)로 둔다. 변환은 회전하지 않는다 → 색칠 앱·VR에서 장식 앞 = 캐릭터 앞.

### 2. 작업기 `Server/worker/trellis_worker.py` (WSL Ubuntu-24.04, `~/TRELLIS.2/.venv`에서 실행)
- FastAPI + uvicorn (TRELLIS venv에 gradio와 함께 이미 설치됨). 시작할 때 파이프라인을 한 번 올리고(`from_pretrained` 약 60초) GPU 작업은 한 번에 하나(스레드 1개 + `queue.Queue`).
- 실행: `python trellis_worker.py --host 0.0.0.0 --port 8090 --token <공유 비밀>` (`--trellis ~/TRELLIS.2` 기본값, `sys.path`에 추가).
- 모든 요청은 헤더 `X-Worker-Token`이 `--token`과 같아야 한다 (아니면 401). 인터넷(Tailscale)으로 노출되므로 필수.
- API:
  | 메서드 | 경로 | 설명 |
  |---|---|---|
  | GET | `/health` | `{"ok": true, "loaded": bool, "queue": n}` |
  | POST | `/jobs` | multipart `image`(jpg/png, 20 MB 이하), `seeds`(쉼표 구분 정수, 1~4개), `faces`(기본 1500) → `{"jobId"}` 202 |
  | GET | `/jobs/{id}` | `{"status": "queued"|"running"|"done"|"failed", "done": k, "total": n, "error"}` |
  | GET | `/jobs/{id}/{k}.glb` | k번째 후보 GLB (0부터) |
  | GET | `/jobs/{id}/cut.png` | 배경 제거 결과 (확인용) |
- 시드마다 `pipe.run` 전체를 다시 돈다. 한 시드가 실패해도(예외) 나머지는 계속, 그 후보는 없음으로 표시 (`/jobs/{id}`에 `"candidates": [true, false, true]`).
- 결과는 `~/scanlab/jobs/{id}/`에 두고 1시간 지난 작업 폴더는 지운다. 작업기 재시작 시 진행 중 작업은 잃어도 된다 (서버가 실패로 처리).
- CUDA OOM이면 `torch.cuda.empty_cache()` 후 그 시드만 실패.

### 3. 서버: 사진 작업 (scans.py)
- 설정: 작업기 주소·토큰은 환경 변수 `TRELLIS_WORKER_URL`, `TRELLIS_WORKER_TOKEN` (main.py가 읽어 `ScanJobs`에 넘김). 비어 있으면 사진 업로드는 503 `"3D 생성 PC가 설정되지 않았어요"`.
- `PhotoJob` (dataclass, `Job`과 같은 사전에 보관, `kind: "photo"`):
  `status`: `queued` → `generating`(작업기 진행 `done/total` 함께) → `converting` → `choose` | `failed` → (`done` | `discarded`)
  `candidates: list[{"index", "thumb": "/api/scans/jobs/{id}/candidates/{k}.png", "triangles", "ok", "error"}]`
- 흐름 (기존 `_run` 스레드와 **다른 스레드**: 생성은 원격이라 Blender 대기열을 막지 않게. 변환 단계만 기존 Blender 대기열에 넣는다):
  1. `POST {worker}/jobs` (시드 3개 = `secrets.randbelow(2**31)`), 5초마다 상태 확인, 전체 제한 **10분**.
  2. 후보 GLB를 받아 각각 기존 converter(`convert_scan.py`)로 변환 → `glb.inspect` 통과한 것만 후보로 남김. 후보 GLB·썸네일은 `work_dir/{jobId}/`에 둔다 (아직 등록 안 함).
  3. 통과한 후보가 0개면 `failed` ("3D로 만들지 못했어요. 정면에서 조금 위로 다시 찍어 주세요").
  4. 1개 이상이면 `choose`.
- `choose(job_id, index)`: 상한 확인(기존 잠금) → 그 후보로 `store.add(glb, thumb, info)` (`sourceName` = 사진 파일 이름, info에 `"seed"` 추가) → `done`, 작업 폴더 삭제.
- `discard(job_id)`: 후보 모두 버림 → `discarded`. `choose` 상태로 **30분** 지나면 자동 discard.
- 상한 계산: `choose` 대기 중인 작업도 1개로 센다 (기존 `pending` 계산에 `generating`·`converting`·`choose` 추가).
- 작업기 연결 실패·401·시간 초과 → `failed`, 오류 문구 그대로 (`"3D 생성 PC에 연결할 수 없어요 (…)"`).

### 4. API (main.py)
| 메서드 | 경로 | 설명 |
|---|---|---|
| POST | `/api/scans/photo` | form `name`(1~12자, 기존 검사 재사용) + `image`(jpg/png, 20 MB 이하) → `{"jobId"}` 202. 상한이면 409 |
| GET | `/api/scans/jobs/{jobId}` | 기존. 사진 작업이면 `kind`, `progress`(`done/total`), `candidates` 포함 |
| GET | `/api/scans/jobs/{jobId}/candidates/{k}.png` | 후보 썸네일 |
| POST | `/api/scans/jobs/{jobId}/choose` | JSON `{"index": k}` → 등록, 응답은 등록 항목. 상태가 `choose`가 아니면 409 |
| POST | `/api/scans/jobs/{jobId}/discard` | 후보 버리기 |
| GET | `/api/scans/worker` | 작업기 `/health` 결과 중계 (`{"configured", "ok", "loaded", "queue"}`) — 페이지 상단 표시용 |

- 고르기·버리기는 업로드한 운영자 폰에서 해야 하므로 `canManage` 제한을 걸지 않는다 (삭제만 서버 PC 전용 그대로).

### 5. WSL 작업기 설치 절차 (`Server/worker/README.md`에 정리)
시험 때 실제로 한 순서. Ubuntu-24.04 (기본 배포판이 아니면 `wsl -d Ubuntu-24.04`):
1. `sudo apt install -y build-essential ninja-build libjpeg-dev zlib1g-dev python3.12-venv python3-dev wget`
2. CUDA 12.4: WSL 전용 저장소 `cuda-keyring` 후 `sudo apt install -y cuda-compiler-12-4 cuda-libraries-dev-12-4 cuda-cudart-dev-12-4 cuda-nvtx-12-4` (`cuda-toolkit-12-4` 묶음은 24.04에서 `nsight-systems`의 `libtinfo5` 의존성 때문에 실패)
3. `git clone --recursive https://github.com/microsoft/TRELLIS.2 ~/TRELLIS.2`, venv, `torch==2.6.0 torchvision==0.21.0` (cu124), 기본 패키지(`setup.sh --basic` 목록, pillow-simd 대신 pillow), **`transformers==4.57.3` 고정** (최신은 DINOv3 `layer` 속성 오류)
4. 확장: `CUDA_HOME=/usr/local/cuda-12.4 TORCH_CUDA_ARCH_LIST=8.9`(이 GPU 기준)로 nvdiffrast v0.4.0, CuMesh, FlexGEMM, o-voxel, `flash-attn==2.7.3`. nvdiffrec은 미리보기 영상용이라 생략
5. Hugging Face: `facebook/dinov3-vitl16-pretrain-lvd1689m` 사용 승인 + Read 토큰 `hf auth login`. 가중치: `microsoft/TRELLIS.2-4B`, `microsoft/TRELLIS-image-large`(ss_dec만), `ZhengPeng7/BiRefNet` (약 16 GB)
6. 원격 접속: 서버 PC와 GPU PC 모두 Tailscale. 작업기 주소는 GPU PC의 Tailscale IP. WSL 포트는 Windows의 `localhost`로만 열리므로 WSL `networkingMode=mirrored`(`.wslconfig`)로 설정하거나 Windows에서 `netsh interface portproxy`로 8090을 넘긴다 — Claude Code가 확인 후 README에 확정.

### 6. 업로드 페이지 (scan.html)
- 맨 위 상태 줄: "3D 생성 PC: 연결됨 / 모델 준비 중 / 연결 안 됨" (`/api/scans/worker`, 10초마다).
- **사진 모드(기본)**: 이름 + `<input type="file" accept="image/*" capture="environment">` + 보내기. 아래 촬영 안내 3줄: "정면에서 조금 위(20~30°)에서", "물건이 화면 절반 이상", "단색 배경, 바로 위에서 찍지 않기".
- 진행: "만드는 중 1/3 …" → "정리하는 중" → 후보 썸네일 최대 3개를 크게(폰 폭 기준 한 줄 1~2개), 누르면 확인 창 후 `choose` → "등록했어요". [다시 만들기] = `discard` 후 같은 사진으로 새 작업 (사진은 페이지가 들고 있다가 다시 보냄). [버리기].
- 접힌 "GLB 파일로 올리기"에 기존 업로드 그대로 (예비).
- 기존 목록·지우기 그대로.

## 완료 조건
- [x] `cd D:/Unity/3D_Paninting/Server && uv run pytest` 통과
- [x] 테스트 (가짜 작업기 = httpx `MockTransport` 또는 주입한 함수, 가짜 converter):
  - 사진 업로드 → generating → choose, 후보 3개 썸네일 200
  - 후보 중 하나 변환 실패 → 나머지 2개만 후보
  - 모두 실패 → failed
  - choose → 목록에 등록, 작업 폴더 삭제 / choose 두 번 → 409
  - discard → 등록 안 됨, 30분 자동 discard (시계 주입)
  - choose 대기 작업이 상한에 포함됨 → 409
  - 작업기 미설정 → 503, 연결 실패 → failed
  - `glb.inspect`: 삼각형 2,001개 → 문제 보고
- [x] 작업기는 서버 패키지(`pyproject.toml`)에 의존성을 추가하지 않는다 (TRELLIS venv에서만 실행)
- [x] 서버의 작업기 요청은 표준 `urllib` 또는 이미 있는 `httpx`(dev 전용이면 쓰지 말 것) — 새 런타임 의존성 추가 금지

## Claude Code가 할 확인
- WSL에서 작업기 실행 → Windows에서 `curl -H "X-Worker-Token: …" http://localhost:8090/health`.
- 서버를 `TRELLIS_WORKER_URL=http://localhost:8090`으로 실행 → 폰으로 `/scan`에서 실제 사진 업로드 → 후보 3개 → 고르기 → 색칠 앱 스캔 탭에 나타나는지.
- 시간 측정: 사진 1장 → 후보 3개까지 (예상 3~4분).
- Tailscale 경유 접속(`networkingMode=mirrored` 또는 portproxy) 확정 후 worker/README 갱신.
- Quest에서 장식 색이 사진보다 어둡지 않은지 (썸네일이 어둡게 나옴 — 셰이더 문제인지 텍스처 문제인지 판단).

## 결과 기록 (2026-11-10 Codex)

### 변경 파일
`D:/Unity/3D_Paninting/` 기준:
- `Server/scans.py`: 인증된 urllib 작업기 클라이언트, 별도 원격 생성 스레드, 기존 Blender 대기열에서 후보 검사, 선택/버리기/만료·잠금·자리 예약.
- `Server/main.py`: 환경 변수 설정, 사진 업로드·상태·후보 썸네일·선택/버리기·작업기 상태 API, 기존 이름 검사 재사용.
- `Server/glb.py`: 새 스캔 등록 시 2,000 삼각형 상한 검사.
- `Server/tools/convert_scan.py`: 2,000면 초과 시 1,500면 목표로 감량.
- `Server/static/scan.html`: 사진 기본 입력·촬영 안내·진행·후보 선택·다시 만들기·버리기·작업기 상태, 기존 GLB 업로드는 접힌 영역으로 유지.
- `Server/tests/test_api_v2.py`: 사진 성공/부분·전체 실패/상한/30분 만료/유효성/10분 제한/중복·동시 선택/실제 로컬 HTTP 작업기 왕복 테스트.
- `Server/tests/test_trellis_worker.py` (추가): GPU 없이 작업기 인증·단일 모델 로드·시드별 실패·파일·1시간 만료·입력·모델 로드 실패 검사.
- `Server/worker/trellis_worker.py` (추가): TRELLIS 생성 코드를 옮긴 FastAPI 작업기, 토큰 인증·단일 GPU 스레드·시드별 실패·OOM 캐시 정리·결과 만료.
- `Server/worker/README.md` (추가): 지시서의 WSL 설치 순서·실행·API·실장비 확인·미확정 Tailscale 연결 방식 정리.
- `Server/README.md`: 사진 API·설정·운영·제한·변경된 경량화 기준.
- `Contract/CONTRACT.md`: 2,000면/1,500면 기준·후보 선택 전 미등록·예약/만료·사진 후보 썸네일 정책.

VR 저장소: `AGENTS.md`에 기준·새 서버 흐름 요약, 이 지시서에 진행/결과, `docs/BOARD.md`에 완료·인계를 기록했다. 공유 패키지·색칠 앱·VR 구현·`ScanStore`·런타임 의존성은 바꾸지 않았다. 커밋·푸시는 하지 않았다.

### 지시서 보완·판단
- 사진 후보는 썸네일이 있어야 고를 수 있으므로 썸네일 생성 실패도 해당 후보 실패로 처리했다. 기존 GLB 업로드는 원래대로 썸네일 없이 등록할 수 있다.
- 별도 `test_trellis_worker.py`를 추가해 서버 가짜 작업기 테스트와 작업기 자체의 CPU 테스트를 나눴다.
- Tailscale 전달 방식은 실 연결로 확인하지 못했으므로 README에 확정한 것처럼 쓰지 않고 mirrored/portproxy의 확인 절차를 남겼다.

### 검증
- 변경 전 기준선: 82 passed.
- 사진 API·2,001면 검사 테스트 13개를 먼저 실행해 미구현 실패를 확인한 뒤 구현, 통과 확인.
- 작업기 테스트는 모듈 미구현 실패 확인 후 구현, 8 passed.
- 모든 시드 실패를 연결 오류로 표시한 분기를 추가 테스트로 재현 후 재촬영 안내로 수정, 회귀 통과.
- 최종 실제 저장소: `uv run pytest -q --tb=short -p no:cacheprovider --basetemp=C:/Users/user/AppData/Local/Temp/codex-scan-011/final-repo-tests` → **106 passed in 19.19s** (설치된 Blender의 기존 실변환 테스트 포함).
- 실제 로컬 HTTP 작업기 + urllib + 서버 + 가짜 GPU 생성기/변환기로 인증·사진 multipart·후보 수신·선택 등록 검증.
- `node --check`로 페이지 JS 문법 통과, 임시 Node DOM 대체 환경 + 실제 로컬 서버 API로 사진 → 후보 3개 → 다시 만들기 → 선택, 버리기, 기존 GLB 업로드 동작 확인. 이 검사는 브라우저 렌더링 검증이 아니다.
- `git diff --check` 통과, 변경 파일 해시 확인 후 외부 저장소에 반영. 기존 VR 미커밋 변경 유지.

### 미확인·주의
- 위 `Claude Code가 할 확인`의 실 GPU/폰/색칠 앱/Quest/Tailscale/소요 시간은 수행하지 않았다. 실제 생성은 TRELLIS venv·가중치·GPU 연결 후 확인해야 한다.
- 브라우저 연결 호스트를 사용할 수 없었고 네이티브 Chrome 접근은 앱 승인 대기 시간 초과로 실패했다. 폰 폭·썸네일 크기·실제 브라우저 시각 QA는 남아 있다.
- 이번 작업은 Python·HTML·문서만 변경하여 Unity refresh/Play는 실행하지 않았다. 실행 중인 다른 Unity 프로젝트도 사용하지 않았다.
- 서버와 작업기 상태는 메모리에 있으며 서버/작업기 재시작 중의 사진 작업은 이어받지 않는다. 기존 등록 스캔은 자동 재경량화하지 않는다.

## 실기기 검증 중간 저장 — 사용자 요청으로 중단 (2026-11-10)

- 실제 WSL GPU 생성·Blender 변환·후보 3개·등록 성공: 410.26초, 선택 결과 1,410면·512²·60,456B. 폰에서도 업로드 후 `테스트` 스캔(1,450면) 등록 확인.
- Quest APK 최신 빌드·Quest 3 설치·서버 접속·캐릭터 선택·GLB 다운로드 완료까지 확인했으나, 사용자는 거울에 장식이 안 보인다고 보고했다. Head y=0.15 → 0.45(v2)로 올린 직후 중단했으므로 표시 문제는 미해결이다.
- 색칠 앱 최신 빌드는 성공했고 실행했지만 스캔 탭 실제 화면은 확인 전이다. Tailscale·Quest 색/방향/성능도 남아 있다.
- 상세 재개 지점·보존 데이터·주의는 `docs/evidence/011-photo-scan-2026-11-10/CHECKPOINT.md`. 검증 데이터 스캔 2개와 캐릭터 7 v2, 로그를 보존했다. 토큰은 저장소에 넣지 않았다.
- 사용자 요청대로 프로세스와 Unity Play를 종료했다. 커밋/푸시는 하지 않았다.

## 재개 결과 — 로컬 실기기 연동 확인 완료 (2026-11-10)

- 사용자가 Quest에서 토끼 장식 표시, 정상 색·방향을 확인했다.
- 색칠 앱의 꾸미기 → 스캔에서 `실물 토끼`·`테스트` 두 장식과 썸네일 표시도 확인했다.
- 미표시 원인은 검증 데이터의 낮은 부착 위치였다. Head pos.y=0.15 → 0.45(v2), scale=0.35에서 정상 표시. 에디터 바운드 측정도 이전 배치가 머리 높이와 겹쳤음을 뒷받침했다. VR 로더 소스 추가 변경은 하지 않았다.
- 상세 수치와 사용자 확인은 `docs/evidence/011-photo-scan-2026-11-10/RESUMED.md`·`verification.json`에 기록했다.
- Tailscale 별도 PC 연결, 10~20명 부하 및 Quest 72fps 성능은 이후 현장 검증으로 남긴다.
