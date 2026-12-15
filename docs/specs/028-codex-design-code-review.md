# 028 — 기획·구현 전체 검토 (Codex)

상태: 완료
<!-- 담당: Claude / Codex / 누구나. 검토: 필요 / 생략 (필요면 구현 완료 → 다른 에이전트가 검토 완료) -->
담당: Codex
검토: 생략

## 목표
12/18 2차 행사 전에 기획(체험 흐름·운영)과 구현(VR 앱·캐릭터 서버·색칠 앱)을 처음 보는 눈으로 검토한다. 행사 당일 멈추거나 학생이 막히는 문제를 먼저 찾고, 고칠 것과 미룰 것을 나눈다.

행사까지 며칠 남지 않았다. **안정성이 기능·구조보다 먼저다.** 큰 리팩터는 제안만 하고 행사 뒤로 미룬다.

## 진행 방법
1. **검토**: 아래 "검토 관점" 순서로 본다. 코드는 고치지 않는다.
2. **보고서**: `docs/reviews/028-codex-review.md`에 쓴다 (형식은 아래 "보고서 형식").
3. **사용자 확인**: 보고서를 사용자에게 보여 주고 고칠 항목을 고르게 한다.
4. **개선**: 사용자가 고른 항목만 고친다. 항목이 여러 파일·설계 결정이면 지시서(029~)로 나눠 현황판 "대기"에 올린다.
5. 이 지시서는 보고서 + 사용자가 고른 항목을 끝내면 `완료`로 바꾼다.

## 범위
- 검토 대상:
  - `PaintWorld`: `Assets/_Project/Scripts/`(약 1.7만 줄), `Assets/Editor/`(빌더·빌드·서버 창), `tools/deploy.ps1`
  - `3D_Paninting`: `Server/`(FastAPI, 테스트 `Server/tests/`), `Packages/com.wonju.character-shared`(공유 패키지·규약 코드), `Assets/_Project/Scripts/`(색칠 앱)
  - 기획 문서: `AGENTS.md`("프로젝트 개요"·"체험 월드"), `docs/event-1218.md`, `docs/server-pc-setup.md`, 지시서 019~027
- 새로 만들 파일: `docs/reviews/028-codex-review.md`
- 건드리면 안 되는 것:
  - 025 공포 미로(Claude 대기 작업): `Scripts/Maze/`, `WorldLayout.MazeShift`·`MazeGatePoint`, 미로 입구 자리
  - `World.unity`·`Title.unity`는 빌더 생성물이다. 손으로 고치지 말고 `WorldBuilder`를 고친다. 씬을 다시 만드는 수정은 사용자에게 먼저 묻는다.
  - 완료된 지시서(기록), `Contract/CONTRACT.md`(규약은 바꾸기 전에 묻는다)
  - Unity 에디터는 한 번에 한 에이전트만 쓴다. Claude가 025로 에디터를 쓰는 중이면(현황판 "Unity 사용 중") 코드 읽기만 한다.

## 기획 요약 (검토할 대상)
- **누구·얼마나**: 중학생, 약 40분, 동시 10~20명. 학생 PC 20대(색칠 앱) + Quest 여러 대 + 서버 PC 1대(A PC).
- **흐름**: 학생 PC에서 캐릭터 색칠·장식(예산 포인트 안에서) → 캐릭터 서버 업로드 → Quest 타이틀에서 캐릭터 고름 → 월드 입장 → 구역 돌며 놀기 → 경기장 적립 포인트로 다시 장식 → 손 카메라 사진을 자리 QR로 휴대폰에 받음.
- **구역** (모두 포털 또는 걸어서):
  - 광장: 스폰 20곳, 거울 5개 + 캐릭터 패널 5개, 사진 안내판
  - 동쪽 마을(포토존), 북쪽 정원 공원(분수), 북동 호수(다리), 남쪽 캐릭터 전시관(20명)
  - 물감총 경기장 방(x −600): 무기 6종·필살기·라운드(카운트다운 5초 → 3분 → 결과 15초)·관전석
  - 장애물 레이스 방(z +600): 막대·망치·문·꺼지는 발판, 기록판 상위 10
  - 공포 미로(x +600): 025에서 만들 예정, 입구 자리만 있음
- **조작·안전**: 앉아서, 회전 의자, 스틱 회전 없음(멀미), 비네트 약/중/강, 왼손잡이 설정. 데스크톱(학생 PC 게임)은 WASD·마우스 잠금·Esc 메뉴.
- **운영**: 서버 PC `서버_관제.bat` 관제 앱(접속자·구역 이동·퇴장·공지·라운드·초기화·관전 화면을 프로젝터로). 학생 PC는 학교망에서 ASUS 바깥 주소로 접속.
- **제약**: Quest 72fps, 인터넷 없음(Relay·Lobby 안 씀), IP 하드코딩 금지(`config.json`), 앱은 행사 전에 한 번만 빌드.

## 구현 지도
- 네트워크: NGO + Unity Transport, 서버 PC가 Server(관제 앱은 화면 있는 Server). 서버 권한 기본, 머리·손만 소유자 권한 NetworkTransform. 캐릭터는 ID(int)만 동기화하고 각 기기가 HTTP로 받는다.
- 큰 파일 (검토 비중):

| 파일 | 줄 | 역할 |
|---|---|---|
| `Scripts/Paint/PlayerPaintGun.cs` (+ `.Special.cs`) | 1340 | 무기 6종 발사·판정 요청·필살기 |
| `Scripts/Paint/PaintArena.cs` | 886 | 경기장 영역·공·자국·물줄기 표시 |
| `Scripts/Server/ServerConsole.cs` | 818 | 관제 앱 OnGUI 패널 |
| `Scripts/Paint/PaintPlayerState.cs` | 594 | HP·잉크·다운·부활·포인트 적립(서버 권한) |
| `Scripts/Player/PlayerLocomotion.cs` | 529 | VR·데스크톱 이동, 눈높이 보정, 비네트 |
| `Scripts/Character/CharacterService.cs` | 509 | 캐릭터 목록·다운로드·캐시·스캔 GLB 참조 카운트 |
| `Scripts/Paint/TurfManager.cs` | 435 | 칸 색 기억·점수·늦게 들어온 사람 동기화 |
| `Scripts/Server/CharacterServerProcess.cs` | 416 | 캐릭터 서버 자동 시작·재시작 |
| `Scripts/World/WorldZones.cs` | 385 | 구역 판단·다른 구역 렌더 끄기 |
| `Assets/Editor/WorldBuilder.cs` | 약 3000 | 월드 씬 전체를 코드로 생성 |

- 서버 쪽: `3D_Paninting/Server/main.py`(라우트), `storage.py`(캐릭터·version), `points.py`, `scans.py`(Blender 변환·TRELLIS 작업기), `photos.py`·`photo_pages.py`, `paintapp_dist.py`(학생 PC zip). pytest 142개.
- 테스트: PaintWorld에는 자동 테스트가 없다(에디터 Play·Windows 클라이언트로 확인해 왔다). 색칠 앱 EditMode 33개.

## 검토 관점 (우선순위 순)
1. **행사 당일 장애**
   - 서버 PC: 게임 서버·캐릭터 서버가 죽거나 느려질 때 Quest·학생 PC가 어떻게 되는가 (재접속, 기본 텍스처, 재시도 3회, 로그 전송 실패 보관).
   - 20명 동시: `TurfManager` 기록 4천 개·`NetworkList` 크기, RPC 빈도(호스·개틀링 초당 12발), `/api/characters` 폴링(패널 5개 + 갤러리 + 타이틀), 사진 업로드 재시도.
   - 학생 PC 게임(022): 학교망 UDP 7777이 막힐 때 사용자가 보는 화면, 재접속 루프.
   - 라운드(023)·레이스 기록(024): 서버 재시작 때 상태, 진행 중 접속, 0명이 될 때.
2. **서버 권한·입력 검증**: 클라이언트가 보내는 RPC(`FireRpc`·`SwingRpc`·`WipeRpc`·`StartSpecialRpc`·`RaceRecords.SubmitRpc` 등)를 서버가 믿는 부분. 캐릭터 서버 업로드 검증(`contract.py`)·127.0.0.1 제한(`/api/points`)·경로 처리(`/photos/file/{이름}`).
3. **누수·정적 상태**: 머티리얼·텍스처·RenderTexture `Destroy`(캐릭터 교체·퇴장·version 갱신), 도메인 리로드 꺼짐에 따른 정적 필드·이벤트 초기화(`SubsystemRegistration`), 코루틴·구독 해제.
4. **Quest 성능**: 거울 5개(스텐실·한 개만 반사), `WorldZones` 렌더 끄기, Terrain 풀·자연물, 경기장 물감(RenderTexture·자국 250개·발자국 160개), Daniel 소품 LOD. 실기 측정은 못 하므로 코드에서 의심 지점만 적는다.
5. **기획**: 40분 안에 학생이 무엇을 하고 어디서 막힐까. 첫 입장 안내, 구역 간 이동 동선, 멀미 위험(레이스 망치·문, 미로), 무서움·안전(025 설계 포함), 운영자 1명이 관제 앱으로 감당할 수 있는가, 포인트 예산제가 공정·이해 가능한가.
6. **구조·유지보수** (제안만, 행사 뒤): 큰 파일 나누기, 중복 코드, `WorldBuilder` 크기, 테스트 넣을 만한 곳(순수 계산: `PaintBallistics`, `PaintWeapons`, `RaceObstacle` 모양, `CharacterContract`).

## 알려진 미해결 (다시 찾지 않아도 됨, 판단만)
- 026 검토에서 미룬 Minor 8개: 포인트 초기화·적립 순서 경합, 타임아웃 재전송 중복, 초기화 실패가 로그만 남음 등 (`PointsReporter`, `Server/points.py`).
- 레이스 기록은 서버 메모리에만 있다(서버 재시작 시 사라짐).
- `WorldBuilder.Portal()`은 x 방향 아치만 만든다.
- 3D_Paninting `ProjectSettings.asset`의 Input System `preloadedAssets` 변경을 커밋할지 정하지 않았다. (019 브랜치는 2026-12-14 `main`에 병합됨)
- 실기 확인이 남은 것: Quest 72fps(거울 5개·레이스), 학교망 게임 접속, 휴대폰 사진 QR 왕복 (`docs/event-1218.md` "리허설").

## 보고서 형식 (`docs/reviews/028-codex-review.md`)
- 맨 위: 요약 3줄 (가장 위험한 것, 행사 전 꼭 고칠 개수, 미뤄도 되는 개수).
- 항목마다 한 줄 머리 + 짧은 본문:
  - `[행사 전 필수 | 행사 전 권장 | 행사 뒤]` `[버그 | 보안 | 성능 | 누수 | 기획 | 구조]` 제목
  - 위치: `경로:줄`
  - 무엇이 문제인가 / 언제 일어나는가 (재현 조건)
  - 고치는 방법 (가장 작은 안전한 수정) / 예상 범위(파일 수)
- 확인한 근거를 적는다(코드 읽음 / 테스트 실행 / Play 확인). 추측이면 추측이라고 쓴다.
- 마지막: 검토하지 못한 부분.

## 완료 조건
- [x] [검토 보고서](../reviews/028-codex-review.md) 작성 (2026-12-14, 검토 관점 1~5와 구조 제안)
- [x] 사용자에게 보고하고 고칠 항목을 받음 (필수 6건 + 권장 10건)
- [x] 선택한 16건을 029~040으로 분리했다. 구현·컴파일·서버 검증은 해당 지시서에서 진행한다.
- [x] 현황판 "최근 완료"·"인계 기록" 갱신

## 후속 지시서

2026-12-14 사용자 선택에 따라 F1~F6과 R1~R10을 아래 지시서로 나눴다. 031은 조별·자리별 전용 QR 방식으로 결정했다. 행사 뒤 제안 D1~D4는 이번 구현 범위에서 제외했다.

| 보고서 항목 | 구현·검증 지시서 |
|---|---|
| F2 · R2 | [029 빈 목록 입장과 캐릭터 복구](029-entry-character-recovery.md) |
| F3 | [030 촬영 번호 고정과 사진 재전송](030-photo-capture-owner.md) |
| F4 · F5 | [031 조별·자리별 전용 사진 QR과 관제 인쇄](031-photo-group-qr.md) |
| F6 | [032 경기장 입력 소유자 확인](032-arena-owner-rpc.md) |
| R1 | [033 저장 실패 시 포인트와 인덱스 일관성](033-storage-write-failure.md) |
| R3 · R4 | [034 라운드 결과 확정과 물감 기록 복원](034-round-result-history.md) |
| R5 · R7 | [035 발판 경고 복구와 Quest 부하 확인](035-race-warning-quest.md) |
| R6 | [036 Esc 메뉴 입력 차단과 번호 전환 제한](036-desktop-menu-input.md) |
| R8 | [037 색칠 앱의 장식 누락 안내](037-paint-upload-warning.md) |
| R9 | [038 다운 중 관제 이동과 페이드 복구](038-operator-move-recovery.md) |
| R10 | [039 레이스·미로 기록판 분리와 025 연동](039-activity-records.md) |
| F1 | [040 행사 최종 빌드·배포 묶음 검증과 리허설](040-event-release-check.md) |

## 확인 절차
- 서버: `cd ../3D_Paninting/Server && uv run pytest`
- 유니티 수정 시: `refresh_unity` → `read_console`(Error). 네트워크 변경은 에디터 Host + `Builds/WindowsClient` 클라이언트 1대로 확인.
- `git status`로 범위 밖 변경이 없는지 본다.
