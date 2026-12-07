# 작업 현황판

Claude Code·Codex가 함께 보는 현황판. 규칙은 `AGENTS.md` "작업 방식".
작업을 시작할 때 "진행 중"에 쓰고, 끝내면 "최근 완료"로 옮기고 "인계 기록"을 남긴다.

**12/18 2차 행사 남은 일 전체 목록: [`docs/event-1218.md`](event-1218.md)** (지시서 외 현장·배포·리허설 포함)

## 진행 중
| 작업 | 담당 | 시작 | 범위·메모 |
|---|---|---|---|
| (없음) | | | |

## 대기
| 지시서 | 담당 | 메모 |
|---|---|---|
| 021 사진 QR로 휴대폰 받기 | 누구나 | `3D_Paninting/Server` 위주 |
| 022 학생 PC에서 게임 플레이 | Claude | ASUS UDP 7777 포트포워딩 필요(사용자) |
| 023 물감 게임 라운드 | 누구나 | 3분 라운드 자동 반복 |
| 024 장애물 레이스 + 구역 일반화 | Claude | 025보다 먼저 |
| 025 공포 미로 (AI 귀신) | Claude | 024 구역 일반화 필요 |

## 검토 대기 (`구현 완료`)
| 지시서 | 구현 | 메모 |
|---|---|---|
| (없음) | | |

## 최근 완료 (10개 유지)
| 지시서·작업 | 담당 | 날짜 |
|---|---|---|
| AGENTS.md·CLAUDE.md git 추적 해제(로컬 유지, `.gitignore`), 사람용 `README.md` 추가 | Claude | 2026-12-07 |
| 020 광장 거울 5개 · 기기별 반사 전환 · 관제 대상 선택 | Codex | 2026-12-02 |
| 색칠 앱 장식 서랍 부위별 묶음 + UX/UI 검토 11개 모두 수정(마우스 안내·미리보기 기즈모·비활성 대비·포인트 부족·글자 18px·서랍 높이/부위 칩·빼기 강조·머리글·모드 버튼·붓 크기·장식 아이콘 다시 굽기) — 미커밋 | Claude | 2026-11-29 |
| 026 장식 포인트 예산제(가격 16종·스캔 50·기본 100, 색칠 앱 회색·`포인트 n / 예산`, 서버 `/api/points`·`OverBudget`) + 경기장 적립(100칸 +5, 다운 +10, `PointsReporter`), 관제 [포인트 초기화] — 미커밋 | Claude | 2026-11-29 |
| 019 기본 장식 11개 추가(총 16개, 아이콘 포함), 색칠 앱 빌드 갱신 | Claude | 2026-11-25 |
| 관제 화면 거울: 관전 중이면 그 사람, 아니면 거울 앞 6 m 안 가장 가까운 사람, 없으면 숨김 (`CharacterPreview`), 에디터 서버 + 데스크톱 클라이언트로 확인, 게임 서버 재빌드 → `PaintWorldServer_update.zip`(GameServer 교체 + 색칠 앱 빌드 16:34 추가, 446개) A PC에 Taildrop, server-pc-setup 업데이트 zip 구성 갱신 | Claude | 2026-11-20 |
| 거울 T자세 신고 조사: 에디터 Host·Client·Title 경로(로컬 15:12 서버 빌드)로 재현 안 됨, Quest 재확인 결과 정상 — 코드 변경 없음 | Claude | 2026-11-20 |
| 설명영상 내레이션 제거, 자막 포함 영상 8,848프레임 동일 확인 | Codex | 2026-11-20 |
| 설명영상 4:10 자막 문구 수정, 두 줄 자막 24곳 배경 통합 | Codex | 2026-11-20 |
| 체험 설명영상 자막 59개 수정, MP4·SRT 반영 및 원본 음성 일치 확인 | Codex | 2026-11-20 |

## 인계 기록 (최신이 위, 20개 넘으면 오래된 것 삭제)

### 2026-12-02 Codex — 020 광장 거울 5개
- 한 일: 월드 빌더·씬에 거울 5개 배치. Host Play에서 다섯 거울과 경기장 왕복, 한 화면의 두 거울 중 한쪽만 반사하는 장면 확인. 에디터 관제 서버에 무화면 클라이언트 2개를 연결하고 서버에서 머리 위치를 지정해 가까운 사람과 관전 대상 우선 선택을 확인.
- 남은 일: 두 클라이언트 각각의 화면, Quest 양쪽 눈, 드로우콜·72 fps 확인. 배포용 APK·서버·클라이언트 빌드는 행사 배포 때 갱신.
- 주의: 월드 재생성에 필요한 Daniel 상자 FBX 두 개의 Read/Write를 켰다. 재생성 결과 중 거울과 구역 목록을 기존 월드 씬에 반영했다.

### 2026-11-29 Claude — 색칠 앱 장식 서랍 위치별 묶기 + UX/UI 검토
- 한 일: `3D_Paninting/.../UI/PaintUI.cs` 장식 탭을 `DefaultBone` 기준 머리·몸통·허리·손(+기타) 머리글로 묶음(`DrawerGroups`, 행 그리기는 `AddBuiltinRow`). Play로 순서·높이 1184 확인, EditMode 33 통과. 화면 캡처로 UX/UI 검토.
- 남은 일: 검토 11개 모두 고침. 높음: 꾸미기 모드 마우스 안내, 보내기 미리보기 기즈모·윤곽선 빼기(두 프레임 대기), `DisabledAlpha` 0.55(대비 3.6:1), 포인트 부족 "20P 부족" 빨강. 중간·낮음: 도구·스캔 글자 18px, 장식 서랍을 처음 보기 버튼 위까지 늘림(1080p 712) + 부위 칩(머리·몸통·허리·손 눌러 스크롤), 빼기 빨간 글자·테두리, 머리글 "학생 n · 꾸미기", 모드 버튼 52px·22 굵게, 도구 막대 120px·붓 크기 버튼 30×40, 장식 아이콘을 모양 영역에 맞춰 다시 구움(`BakeIcons` 2단계 촬영, 첫 렌더가 비면 다시). 선택 막대의 돌리기·크기 버튼과 기즈모 중복은 기능을 빼지 않고 둠. 1920×1080 실화면은 미확인. 커밋 안 함.
- 주의: 묶음 이름은 선택 막대 "붙일 부위" 버튼 말과 같게 둠. 새 본이 생기면 "기타"로 들어감.
### 2026-11-29 Claude — 026 장식 포인트 예산제 + 플레이 포인트
- 한 일: 공유 패키지 가격(`AccessoryPlaceholderBuilder.Prices`→DB·`item_ids.json`), `CharacterContract.BasePoints/TotalPrice/FitsBudget`. 캐릭터 서버 `points.py`·`/api/points`(GET 누구나, 적립·초기화 127.0.0.1만)·업로드 `OverBudget`, pytest 128 통과. 색칠 앱 `PointsClient`(5초)·버튼 가격/회색·보내기 경고, EditMode 33 통과 + Play 확인. PaintWorld `PaintPlayerState` 적립·`PointsReporter`(127.0.0.1로 10초마다)·HUD `포인트 +N`·관제 [포인트 초기화], Host Play로 서버 값 오름 확인. 계획 `docs/superpowers/plans/2026-11-29-accessory-points.md`.
- 남은 일: 커밋(두 저장소, 사용자 요청 시). 최종 배포 때 A PC zip에 새 `item_ids.json`·서버 코드, 색칠 앱·게임 서버·Quest 재빌드. 관제 버튼 클릭·Quest·두 기기 다운은 안 해 봄. 검토 Minor 8개(초기화·적립 순서 경합, 타임아웃 재전송 중복, 초기화 실패가 로그만 등)는 미룸.
- 주의: 가격만 바꿀 땐 3D_Paninting에서 `Tools/Character/Export Accessory IDs`(메쉬 안 구움). 샘플 `8.json`은 기본 100으로 예산에 걸림(테스트는 20 적립 후 검사).

### 2026-11-25 Claude — 12/18 2차 행사 계획(지시서 019~025) + 019 기본 장식
- 한 일: 2차 행사 보완을 지시서 7개(019 장식, 020 거울 여러 개, 021 사진 QR, 022 학생 PC 플레이, 023 물감 라운드, 024 장애물 레이스, 025 공포 미로)로 나눠 대기에 올림. 019: 장식 11개 추가(토끼 귀·곰 귀·천사 링·날개·물총 = 도형, 고양이 귀·악마 뿔·고양이 꼬리·악마 꼬리·검·지팡이 = Daniel 모델 구움), 16개 아이콘, 규약·샘플 갱신, 색칠 앱 빌드.
- 남은 일: 커밋(두 저장소, 사용자 요청 시). A PC 서버의 `Contract/item_ids.json`을 새 것으로 바꿔야 새 장식이 업로드 검사를 통과함 → 최종 업데이트 zip에 포함. Quest APK·서버 빌드 재빌드도 최종 배포 때.
- 주의: Daniel 모델 장식은 PaintWorld 에디터에서만 다시 구워진다. 3D_Paninting `ProjectSettings.asset`에 빌드가 Input System `preloadedAssets`를 넣은 변경이 남아 있음(되돌리지 않음).

### 2026-11-20 Claude — 관제 화면 거울
- 한 일: `World/CharacterPreview.cs`가 화면 있는 서버(`IsServer && !IsClient`, 그래픽 있음)에서 비출 사람을 고른다: 관전 대상(`ServerObserverCamera.Target`) → 거울 앞 6 m 안 가장 가까운 사람 → 없으면 거울 속 아바타 SetActive(false). Quest·Host는 그대로 `NetworkPlayer.Local`. 에디터 서버 Play + 데스크톱 클라이언트로 숨김·따라가기·가까운 사람·거울 뒤 확인.
- 남은 일: A PC에서 Taildrop 받은 `PaintWorldServer_update.zip`(19:06)을 `서버_관제.bat` 닫고 통째로 덮어쓰기 (게임 서버 18:10, 캐릭터 서버 코드 = `79c9ab0`, 색칠 앱 16:34 빌드). 업데이트 zip에 이제 색칠 앱 빌드도 넣는다(없으면 `/download` 실패).
- 주의: 거울에는 한 명만 비친다 (Quest에서도 남은 안 비침). 관전 대상이 경기장에 있으면 거울에는 사실상 안 보임.

### 2026-11-20 Claude — 거울 T자세 신고 조사 (변경 없음)
- 한 일: Quest 거울에 기본 캐릭터가 T자세로 보인다는 신고. 에디터 Host / Client(로컬 헤드리스 서버) / Title 경유 + 캐릭터 3번으로 거울 자세 복사·머리 추종·텍스처 정상 확인. 사용자 재확인 결과 Quest에서도 정상.
- 남은 일: 없음.
- 주의: 거울이 T자세 + 기본 모습이면 그 기기의 `NetworkPlayer.Local`이 없다는 뜻(접속 전, 또는 관제 서버 화면). 다시 보이면 그 순간 Quest 접속 상태부터 확인.

### 2026-11-20 Codex — 설명영상 내레이션 제거
- 한 일: 설명영상.mp4에서 내레이션 트랙을 제거했다. 최종 파일의 영상 8,848프레임과 재생 시각 및 패킷 해시가 원본과 일치한다.
- 남은 일: 없음.
- 주의: 무음 상영본은 Builds/Video/설명영상.mp4이며 기존 제작 스크립트는 음성이 포함된 영상을 생성한다.

### 2026-11-20 Codex — 설명영상 자막 배경과 4:10 문구
- 한 일: 51번 자막을 ‘광장에서’로 고치고 두 줄 자막 24개에 한 개의 반투명 상자를 적용했다. 4:10 화면과 배경 농도, 음성 해시, 영상 길이·프레임 수를 확인했다.
- 남은 일: 없음.
- 주의: 카메라 장면의 녹음 음성은 기존 문구를 사용한다. 편집본은 Builds/Video/설명영상.mp4와 설명영상.srt에 있다.

### 2026-11-20 Codex — 체험 설명영상 자막
- 한 일: 중학생이 체험 순서를 따라갈 수 있도록 자막 59개를 다듬고 원본 장면으로 MP4를 재조립했다. 원본과 음성 해시·프레임 수·길이가 같고 대표 장면 5개의 화면을 확인했다.
- 남은 일: 없음.
- 주의: 편집본은 Builds/Video/설명영상.mp4와 설명영상.srt에 있다. 기존 제작 스크립트를 다시 실행하면 TTS 대본에서 자막을 생성해 편집본을 덮어쓴다.

### 2026-11-20 Claude — 018 관전 화면 + 경기장으로 모으기
- 한 일: 관제 앱 Tab → UI Toolkit 관전 자막(`SpectatorView`, `Assets/_Project/UI/`, Pretendard), 자동 관전 `SpectatorDirector`(O 모드 끔/경기장/광장/전체, N 다음, 8초·볼거리·다운 끼어들기·빈 화면 전경), 방송 카메라, `[경기장]`·`[모두 경기장으로]`(`JE.ToArena`, 로비에 7×3 줄 세움), 물감 그리기 `IsClient` → `NetworkVisuals.Renders`(서버 화면에도 물감·이름표), Tab이 공지 입력창 포커스로 먹히던 버그 수정. 서버 화면 캐릭터·장식·스캔 장식 렌더링 확인. Windows 클라이언트·서버 빌드 갱신(`Builds/WindowsClient`, `Builds/Server`), 헤드리스 확인.
- 남은 일: Quest 기기에 새 APK 설치(`Builds/Quest/app.apk` 11-20 15:23, `JE.ToArena` 포함), A PC에서 Taildrop으로 받은 `PaintWorldServer_update.zip`을 서버 폴더 위에 풀기(`data/` 없음 → 학생 데이터 유지), 실제 사격·프로젝터 가독성 확인.
- 주의: 지금 Quest APK는 `JE.ToArena`를 모름 → 옛 APK 기기는 [경기장으로]가 동작하지 않음(받지 않는 메시지로 무시될 것으로 보나 확인 안 함). 로컬 캐릭터 서버는 테스트 뒤 껐음.

### 2026-11-20 Claude — 사진 생성 후보 피벗 검사 실패 수정
- 한 일: `3D_Paninting/Server/tools/convert_scan.py` `normalize_transform`이 bmesh·Decimate 뒤 갱신 안 된 `obj.bound_box`로 중심을 잡아 GLB 검사(`glb.py` 0.005 m)에서 2~3 cm 어긋나던 것 → 정점에서 직접 계산. 작업기 원본 GLB 3개로 Blender 5.2 재현·통과 확인, 서버 테스트 116 통과, A PC에 Taildrop 전송.
- 남은 일: A PC에서 받은 `convert_scan.py`를 서버 폴더 `Server\tools\`에 덮어쓰기(Blender를 매번 새로 띄우므로 재시작 불필요), 커밋(미커밋). 서버 zip 2곳(`Builds/Dist`, `Server/data/share`)은 갱신함.
- 주의: 크라운처럼 가는 장식이 많은 물건은 1500 삼각형 감량에서 조각나 보임(검사는 통과). 기존 등록 스캔은 다시 변환하지 않음.

### 2026-11-18 Claude — 사진 생성 시간 초과 기준 변경
- 한 일: `3D_Paninting/Server/scans.py` 10분 제한을 작업기 상태가 queued를 벗어난 때부터 셈(대기 상한 `QUEUE_TIMEOUT` 1시간), 테스트 2개 추가·기존 시간 초과 테스트 조정, Server README 문구, 서버 zip 2곳 갱신, A PC에 Taildrop 전송.
- 남은 일: A PC에서 받은 `scans.py`를 `D:\PaintWorldServerD_Paninting\Server\`에 덮어쓰고 캐릭터 서버 재시작, 사진 여러 장 연속 실제 확인, 커밋(미커밋).
- 주의: 작업기는 한 번에 한 장(약 7분)이라 처리량은 그대로 시간당 약 8장. 서버가 포기한 작업도 작업기는 끝까지 돌림.

### 2026-11-18 Claude — 서버를 A PC로 이전, AI 작업기는 개발 PC(Tailscale)
- 한 일: A PC(ASUS `192.168.50.100`)에 서버 묶음 설치 지원(uv·Blender 5.2.3·빠진 `Contract/item_ids.json`), ASUS 포트포워딩 8081 → 학생 PC(학교망)가 `10.50.119.78:8081`로 업로드 확인, 개발 PC 캐릭터 서버 끔·ipTIME UPnP 삭제(1·3·17번은 A PC로 다시 올림), 개발 PC WSL 미러 모드 + 방화벽(Windows·Hyper-V, 8090 ← `100.107.231.44`) + Tailscale로 작업기 연결(`/health` 200), Quest config `.50.100` push·게임 서버 접속 확인, APK 재빌드(.50.100), zip 2곳 수정, 문서 갱신.
- 남은 일: 실제 사진 → 후보 3개 → 등록 왕복을 이 구성에서 확인, 학생 PC 20대 `serverUrl` 확인, 다른 Quest 설치(새 APK), ASUS WAN `10.50.119.78` 고정 요청, 커밋(사용자 요청 시).
- 주의: 작업기 토큰은 두 PC 환경 변수에만(문서에 없음). 작업기는 Claude 세션 백그라운드로 켜 둠 → 세션 끝나면 꺼질 수 있음. 서버 zip 안 게임 서버 빌드는 19:09 것 그대로. 저장소에 미추적 `nul` 파일 있음(원인 불명, 안 지움).

### 2026-11-18 Claude — 서버 IP .100 전환, 이 PC 보조 IP 시도 취소
- 한 일: 서버 목표 IP를 192.168.0.100으로 바꾸고(.10 라즈베리파이·.20 ESP32 예약) Quest APK 재빌드. Quest Devices 설치는 config 칸이 비면 APK config.json을 기기에 push. 이 PC에 .100 보조 IP를 붙이려던 스크립트가 중간 실패해 이더넷이 IP 없이 남음 → DHCP로 되돌려 192.168.0.9·인터넷 복구 확인.
- 남은 일: 새 서버 PC에서 공유기 .100 예약 후 `docs/server-pc-setup.md` 진행, Quest 설치. 017 검토. 017·IP 변경 미커밋.
- 주의: 이 PC에는 .100을 붙이지 않음(새 PC와 충돌 방지). 빌드 IP 자동 적용(EditorPrefs)은 꺼진 채라 이 PC 빌드에도 .100이 들어감.

### 2026-11-18 Codex — Codex CLI 설치
- 한 일: 사용자가 준 명령의 테두리 문자 `│`를 제거해 공식 `https://chatgpt.com/codex/install.ps1`을 비대화식으로 실행. Codex CLI 0.169.0→0.170.0 갱신, 사용자 PATH 기존 등록 및 설치 실행 파일 `--version`의 `codex-cli 0.170.0` 출력 확인.
- 남은 일: 새 PowerShell 창에서 `codex` 실행. 로그인·실제 대화 실행은 확인하지 않음.
- 주의: 저장소 변경은 docs/BOARD.md뿐이며 기존 미커밋 변경 유지. Unity·씬·빌드·커밋 조작 없음. 샌드박스 내부 버전 조회 시 홈 디렉터리를 찾지 못해 PATH 별칭 생성 경고가 있었으나 버전 출력·종료 코드는 정상.

### 2026-11-18 Claude — 017 서버 관제 앱 구현
- 한 일: `Scripts/Server/`(ServerConsole·ServerObserverCamera·CharacterServerProcess·ServerMessages·AnnouncementDisplay) 추가, NetworkBootstrap(창 모드 Server면 관제, 공지·광장으로 처리기, 퇴장이면 재접속 안 함)·NetworkPlayer(화면 있는 서버도 캐릭터 받음, MoveRigToSpawnPoint internal)·CharacterGallery(관찰 카메라 거리)·BuildScript(`서버_관제.bat`) 수정. 에디터 Server Play + Windows 클라이언트로 공지·광장으로·퇴장 확인, 빌드 서버로 캐릭터 서버 자동 시작·재시작·종료 정리, 헤드리스 무관제 확인. 클라이언트·서버 Windows 빌드 새로 만듦.
- 남은 일: Codex 검토. 실제 키·마우스 조작(자유 비행·숫자 키·패널 클릭), 칠한 상태에서 물감 초기화, Quest APK 재빌드·설치 후 VR 공지 판·퇴장 안내 확인.
- 주의: 씬·프리팹 변경 없음(런타임 AddComponent). WorldZones는 이미 Camera.main 대체가 있어 안 고침. 서버 화면에 물감 자국은 안 보일 수 있음(범위 밖). 캐릭터 서버 로그는 `Builds/Server/Logs/character-server.log`에 이어 씀.

### 2026-11-18 Claude — 서버 관제 앱 지시서·새 서버 PC 설정 문서
- 한 일: 사용자와 설계 합의(방식 A: 게임 서버 exe 창 모드 = 관제 앱, 서버 PC 앞 운영자용, 공지·강제 퇴장·광장으로 보내기 포함) → `docs/specs/017-server-console.md` 작성. 새 서버 PC(목표 192.168.0.10) IP 예약·방화벽·절전·UPnP 이전·확인 명령 문서 `docs/server-pc-setup.md` 작성.
- 남은 일: 017 구현(대기, 검토 필요). 새 PC에서 setup 문서 실행. 두 문서는 미커밋이라 새 PC에서 보려면 커밋·푸시 필요.
- 주의: 코드·씬 변경 없음. 017은 Quest APK 재빌드·재설치가 필요(공지·퇴장 표시). 서버 화면의 물감 자국 표시는 범위 밖으로 둠.

### 2026-11-18 Claude — Quest 캐릭터 안 뜸 (서버 IP 변경)
- 한 일: 원인 = PC가 절전(11/17 20:25~11/18 15:37) 중 DHCP 임대(2시간) 만료, .6을 휴대폰이 가져가 PC가 192.168.0.9를 받음 → UPnP 매핑·APK 기본값(.6)이 빗나감. 사용자가 ipTIME A2004MU에서 .9(MAC 10-7C-61-49-A9-D8) DHCP 예약 등록. UPnP 10.50.119.77:8081/TCP·7777/UDP → 192.168.0.9로 다시 만듦(WAN /api/health 200, Quest→10.50.119.77:8081 TCP 연결 확인). Quest 2G0YC5ZH1G03C2에 serverIp=10.50.119.77 config.json push·앱 재시작.
- 남은 일: Quest가 절전이라 앱 안 캐릭터 목록 수신은 미확인(헤드셋 쓰고 확인). Quest 2G0YC5ZH1D01YG는 어제 config 그대로(10.50.119.77)라 따로 손대지 않음.
- 주의: 10.50.119.77은 학교망이 공유기에 주는 주소라 바뀔 수 있음 → 바뀌면 Quest config 재push·UPnP 재확인. Quest→서버 ping 약 90 ms. 행사 때는 같은 공유기 직결 권장. 코드·씬 변경 없음.

### 2026-11-17 Codex — Quest 앱 이름 PaintSurvivor→PaintWorld 실제 교체
- 한 일: 사용자 목표 이름 PaintWorld 확인. Product Name 설정은 PaintWorld이나 기존 Builds/Quest/app.apk의 aapt2 application-label(한국어 포함)은 PaintSurvivor였고, 기기 base.apk와 구 APK 해시 13231247… 일치로 예전 APK 재설치가 원인임을 확인. BuildScript.BuildQuest로 재빌드, 새 APK label=PaintWorld 확인 후 deploy.ps1 -Serial 2G0YC5ZH19054G로 단일 Quest 설치 성공. 기기 base.apk와 새 APK SHA-256 7c75a874a696d2597007069c555ebe6c342721ead29fdc02f96fa672f3ee8f49 일치 확인. Unity Error 0, Quest Devices 새로고침.
- 남은 일: 헤드셋 라이브러리에서 실제 표시 이름이 PaintWorld로 갱신됐는지 사용자 확인. 다른 Quest는 아직 새 APK를 설치하지 않음.
- 주의: 새 코드는 수정하지 않았고 추적 파일 변경은 docs/BOARD.md뿐(기존 미커밋 변경 유지), 빌드 산출물 Builds/Quest/app.apk 교체. 설치는 -r 갱신이며 명시적 삭제·숨기기·기기 재부팅·커밋 없음. Meta 라이브러리 캐시 때문에 이름이 안 바뀐 것이라는 앞선 추정은 근거가 없었음. 빌드 기본 서버 주소는 기존 BuildServerIp에 따라 192.168.0.6이며, 기기 persistent config가 있으면 우선함.

### 2026-11-17 Codex — Quest Devices 완전 삭제 버튼 연동 보강
- 한 일: QuestDeviceWindow의 기존 adb uninstall 버튼을 완전 삭제로 표시하고 config.json 포함 로컬 데이터 삭제·미복원 안내. 종료 코드와 독립된 Success 줄을 확인하고 pm list packages -u로 대상 패키지가 남지 않았는지 재검증. 예외 시 작업 잠금 해제·목록 갱신, 작업 중 새로고침 차단, 이름 변경 시 APK 재빌드 안내 추가. AGENTS.md 사용법 갱신. Unity refresh→Error 0, 비파괴 판정 8개 RED→GREEN 통과, git diff --check 통과.
- 남은 일: 설치된 Quest에서 사용자가 완전 삭제 버튼으로 실삭제 확인. 현재 연결된 Quest 3(2G0YC5ZH19054G)는 com.jobexperience.world 패키지 조회(-u 포함)가 이미 비어 있어 실제 삭제를 실행하지 않음. Quest Devices 창 열어 둠.
- 주의: 수정 파일은 Assets/Editor/QuestDeviceWindow.cs·AGENTS.md·docs/BOARD.md. 기존 미커밋 변경 유지, 씬·Play·APK·기기 데이터 변경 및 커밋 없음. 현재 기기에서 이름이 남아 보이는 UI는 직접 확인하지 않았으며, 재부팅이나 이름 변경 재빌드도 실행하지 않음.
