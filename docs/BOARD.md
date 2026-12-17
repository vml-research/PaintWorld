# 작업 현황판

Claude Code·Codex가 함께 보는 현황판. 규칙은 `AGENTS.md` "작업 방식".
작업을 시작할 때 "진행 중"에 쓰고, 끝내면 "최근 완료"로 옮기고 "인계 기록"을 남긴다.

**12/18 2차 행사 남은 일 전체 목록: [`docs/event-1218.md`](event-1218.md)** (지시서 외 현장·배포·리허설 포함)

## 진행 중
| 작업 | 담당 | 시작 | 범위·메모 |
|---|---|---|---|
| (없음) | | | |

## 대기
**작업 순서 (2026-12-14 사용자 결정, 025 미로 이번 행사에 포함):** 039 → 025 → 030 · 032 · 035 → 029 → 031 → 033 · 037 → 034 · 036 → 038 → 040. 2026-12-15 사용자 요청으로 PaintWorld 034·036·038을 먼저 완료했다. 033·037은 색칠 앱 협업 변경을 먼저 동기화한 뒤 진행한다.

| 지시서 | 담당 | 메모 |
|---|---|---|
| [040 행사 최종 빌드·배포 묶음 검증과 리허설](specs/040-event-release-check.md) | Claude | 묶음 제작 완료(12-17 13:47 zip·13:41 APK, 059 포함) · 남은 것: A PC 반영, Quest 설치, 현장·리허설 |
| [044 Quest 일괄 관리와 무선 배포](specs/044-quest-device-management.md) | 누구나 | 042·043과 독립 · 개발 PC ASUS 망에서 배포(행사장 망과 분리) · USB/무선 중복 제거·선택 설치·실행·종료 |

## 검토 대기 (`구현 완료`)
| 지시서 | 구현 | 메모 |
|---|---|---|
| (없음) | | |

## 최근 완료 (10개 유지)
| 지시서·작업 | 담당 | 날짜 |
|---|---|---|
| [061 사진 관리 단순화: 날짜 + 파트, 승인·카드 삭제](specs/061-photo-parts.md) | Claude | 2026-12-17 |
| [060 관리 화면 개선·코인 조회·사진 카드와 스캔 바로가기](specs/060-manage-dashboard.md) | Codex | 2026-12-17 |
| 관제 앱 중복 실행 막기(Mutex) · 관리 화면 [캐릭터]·[사진] 탭 · A PC 현장 문제 2건 문서화 | Claude | 2026-12-17 |
| [059 캐릭터 미리보기 사진·로고 Paint World](specs/059-character-preview-logo.md) | Claude | 2026-12-17 |
| [045 내 사진 받기 번호 골라 받기](specs/045-photo-number-select.md) | Claude | 2026-12-16 |
| [037 색칠 앱 장식 누락 안내](specs/037-paint-upload-warning.md) | Claude | 2026-12-16 |
| [033 저장 실패 시 코인·인덱스 일관성](specs/033-storage-write-failure.md) | Claude | 2026-12-16 |
| 광장 서쪽 아레나·미로 입구 갈림길 정렬 · 안내판 글 개조식·문구 다듬기(찰칵 → 촬영) | Claude | 2026-12-16 |
| [058 관제 앱 업데이트 버튼](specs/058-server-update-button.md) | Claude | 2026-12-16 |
| [056 미로 키우기·함정·목표 표시·레이스 삭제](specs/056-maze-traps-merge.md) · [055 전체 화면 통일](specs/055-design-unify.md) · [검증 기록](design/055-056-results.md) | Codex (정리 Claude) | 2026-12-16 |

## 인계 기록 (최신이 위, 20개 넘으면 오래된 것 삭제)

### 2026-12-17 Claude — 061 사진 관리 단순화 (날짜 + 파트)
- 한 일: 3D_Paninting 서버 `photo_sessions.py`를 `PhotoParts`로 교체(발급·승인·카드·중지·종료 삭제, 업로드 키·열람 코드는 `data/photo_parts.json` 비밀값으로 계산, `data/photos/{날짜}/{파트}/`), `POST /api/photos/part`, `/photos/cards` → `/manage?tab=photos`, 관리 화면 [사진] 탭 날짜·파트 선택 + [◀ 이전 파트]·[다음 파트 ▶] + Wi-Fi 설정 경고. 색칠 앱·Quest 응답 모양은 그대로라 앱 재빌드 없음. pytest 183 통과, 임시 서버 curl·headless Chrome 화면 확인.
- 남은 일: A PC [업데이트 적용](`PaintWorldServer_update_20261217-1855.zip` 전송함, 커밋 PaintWorld `0d136fd`·3D_Paninting `cec9ffa`) → 색칠 앱 [내 사진 받기]·휴대폰 수령 실기 확인. 관제 앱 버튼 이름 "사진 카드"는 그대로(바꾸려면 게임 서버 재빌드).
- 주의: PC 승인이 없어 번호만 알면 누구나 그 번호 QR을 받음(사용자 결정). `photo_parts.json`을 지우면 이미 준 QR이 안 열림. 예전 `photo_sessions.json`은 더 안 읽음.

### 2026-12-17 Claude — A PC 업데이트 전송 (060·Mutex 포함)
- 한 일: 게임 서버 다시 빌드(18:34, Mutex·"관리 화면" 버튼 반영) → `push_server_update.ps1` → `PaintWorldServer_update_20261217-1835.zip`(233 MB) Taildrop 전송.
- 남은 일: A PC 관제 앱 [서버 관리] → [업데이트 적용], 이후 `/manage` [코인] 탭·관제 앱 두 번 실행 막힘 확인. 미커밋 변경 커밋.
- 주의: zip은 두 저장소 미커밋 상태(`a23bbf4+`·`b03d299+`)로 만듦. Windows 클라이언트·색칠 앱·런처는 다시 빌드하지 않음(바뀐 코드 없음).

### 2026-12-17 Codex — 060 관리 화면·코인 조회
- 한 일: Claude의 미커밋 `/manage` 변경 위에 PC 요약 필터·작은 창 대응·캐릭터 검색·사진 첫 선택 수정·[코인]과 관리 전용 GET `/api/points`·사진 카드와 스캔 새 탭 링크를 추가했다. 서버 pytest 187개와 임시 서버 Chrome 확인을 통과했다.
- 남은 일: 040에서 최신 서버 업데이트 묶음을 만들어 A PC에 반영하고 실제 PC·코인 갱신을 확인한다.
- 주의: 코인은 장식 예산 합계다. 5초마다 조회하며 적립 전송에 최대 한 주기(10초)가 더 걸릴 수 있다. 로그는 관제 앱에 유지했다.

### 2026-12-17 Claude — 관리 화면 [캐릭터]·[사진] 탭
- 한 일: `/launcher/manage`에 [캐릭터](번호·별명·미리보기 사진)·[사진](행사·조·번호 필터, 번호별 묶음, 클릭하면 원본) 탭, `?tab=photos`로 바로 열기. 새 API `GET /api/photos/manage/{경로}`(require_manage, `PhotoStore.file_at` 경로 검사), `GET /api/photos`에 `current`. 아래 항목의 `/characters` 단독 페이지는 지움. pytest 185 통과, 임시 데이터로 화면 확인.
- 남은 일: A PC 반영(업데이트 zip). 후보: 코인 표 탭, 사진 카드·스캔 화면 바로가기.
- 주의: [사진] 탭은 모든 학생 사진을 열람 코드 없이 보여 줌 → `127.0.0.1` 주소로만 열림(관리 화면과 같은 조건).
- 추가(같은 날): 관리 화면 주소 `/launcher/manage` → **`/manage`**(자산 `/manage.js`·`.css`, 예전 주소는 307로 넘김, API `/api/launcher/manage/*`는 그대로). 관제 앱 버튼 "학생 PC 관리" → "관리 화면". 060(Codex)과 같은 파일이라 Claude는 여기서 멈춤.

### 2026-12-17 Claude — 관제 앱 중복 막기 · `/characters` 페이지
- 한 일: `NetworkBootstrap.EnsureSingleServer`(Windows 빌드만, Mutex `PaintWorld.GameServer`, 두 번째 서버는 안내 창 후 종료). 3D_Paninting `GET /characters` + `static/characters.html`(번호·별명·미리보기 사진, 5초 갱신) + 테스트. pytest 185 통과, 에디터·Windows 플레이어 스크립트 컴파일 오류 0.
- 남은 일: 게임 서버 다시 빌드 → `push_server_update.ps1` → A PC [업데이트 적용]. 사진 QR은 A PC 환경 변수 `EVENT_WIFI_SSID`·`EVENT_WIFI_PASSWORD`·`EVENT_PUBLIC_HOST` 설정 후 관제 앱 재시작(코드 아님).
- 주의: 중복 막기는 실제 빌드로 두 번 켜 보지 않음. `/characters`는 누구나 열 수 있음(`/api/characters`와 같은 정보).

### 2026-12-17 Claude — A PC 현장 문제 문서화
- 한 일: 관제 앱 두 개 실행으로 게임 서버 "꺼짐"(UDP 7777 중복), 런처 [시작하기] "대기 중" = 체험 단계 "준비"를 `docs/server-pc-setup.md` "문제가 생기면" 표에 추가. 사용자가 A PC에서 둘 다 해결 확인.
- 남은 일: 없음 (코드 변경 없음).
- 주의: 관제 앱 중복 실행을 막는 코드는 없다 — 두 번째 창은 7777을 못 잡고 "꺼짐"으로만 보인다.

### 2026-12-17 Claude — 040 059 포함 다시 빌드
- 한 일: 059 커밋(PaintWorld `8e4e0b6`, 3D_Paninting `b03d299`) 뒤 게임 서버·Windows 클라이언트·Quest APK(13:41, 릴리스 키)·색칠 앱 다시 빌드, `Builds/Dist/PaintWorldServer_update_20261217-1347.zip`. 푼 zip으로 받기·사진 업로드·게임 접속(로고·목록 사진·광장 패널 사진·거울) 확인.
- 남은 일: zip → A PC 적용(처음 한 번 손으로)·`uv sync`·런처 `publish`, Quest 모두 설치, 학생 PC 게임 다시 받기, 리허설. 이미 올린 캐릭터는 다시 보내야 사진이 생김.
- 주의: 12-16 APK·zip은 쓰지 않는다. `Title_Fade.mat`·`Pretendard-*-SDF.asset` 변경은 Play·빌드 부산물이라 커밋하지 않는다.

### 2026-12-17 Claude — 059 미리보기 사진·로고
- 한 일: 색칠 앱이 앞모습 244×270 PNG를 `preview`로 함께 올리고 서버가 저장·목록 `preview` URL, VR 타이틀 목록·광장 패널(가운데·이전·다음)에 사진. 타이틀 로고 "PAINT WORLD"로 교체(AI 생성, 같은 크기·meta).
- 남은 일: 040 최종 빌드 4종·업데이트 zip 다시 만들기(059가 서버·색칠 앱·APK·클라이언트 모두 바꿈). 이미 올린 캐릭터는 다시 보내야 사진이 생김.
- 주의: 미커밋. Quest 실기에서 사진 칸 미확인. 예전 로고 사본은 세션 임시 폴더에만 있음(git 이력에 있음).

### 2026-12-16 Claude — 040 최종 빌드 묶음
- 한 일: 커밋(PaintWorld `6d84846`, 3D_Paninting `e1d8d11`) 뒤 게임 서버·Windows 클라이언트·색칠 앱·Quest APK(릴리스 키 확인)를 같은 커밋에서 빌드하고 `Builds/Dist/PaintWorldServer_update_20261216-1742.zip`을 만들었다(`-NoSend`). 풀어서 구성 검사, 임시 서버에서 PC 7 zip 받기, 푼 게임 서버 + 7번 게임 접속·장식 표시까지 확인.
- 남은 일: zip을 A PC로 보내 적용(`push_server_update.ps1` 또는 USB, 처음 한 번은 손으로 덮어쓰기)·`uv sync`·런처 `publish`, Quest 모두 설치(`Quest Devices`, config 칸 비움), 학생 PC 20대 게임 다시 받기(또는 런처), 리허설(event-1218 §5).
- 주의: PaintWorld `Pretendard-*-SDF.asset` 변경은 에디터를 닫고 되돌린다(커밋 금지). 3D_Paninting `ProjectSettings.asset` `preloadedAssets`는 결정 대기. Meta DevAgent가 빌드에 개발 PC 주소·토큰을 넣으니 행사 중 Meta AI Agent Bridge 서버를 켜지 않는다. 예전 APK·zip은 이름을 바꿔 보관.

### 2026-12-16 Claude — 033 저장 실패 일관성 · 037 장식 누락 안내 · 045 사진 번호 골라 받기
- 한 일: 033 서버 저장(코인·캐릭터·스캔)을 "복사본 → 파일 교체 성공 → 메모리 교체"로 바꾸고 Windows 일시 잠김만 20·50 ms 재시도, `/api/points`는 스레드풀로(pytest `test_storage.py` 8개). 037 색칠 앱이 성공 응답의 저장 장식 수·경고 코드를 읽어 빠진 장식을 이유별로 안내(자동 닫기 안 함, `TextureUploaderTests` 11개). 045 `/api/photos/station`에 `viewNumber`·`seat`·`numbers`, 색칠 앱 [내 사진 받기]에 번호 버튼 줄(`PhotoDialogTests` 3개). pytest 182/182, 3D_Paninting EditMode 112/112, 임시 서버로 Play에서 번호 전환·닫고 열기·누락 안내 배치 확인.
- 남은 일: 040에서 실제 업로드로 장식 누락 → 고쳐 재전송, 휴대폰으로 다른 번호 QR을 열어 그 번호 사진만 나오는지 확인. 서버 갱신 zip·색칠 앱 빌드에 이번 변경을 넣는다(최종 빌드 전).
- 주의: 3D_Paninting 변경은 커밋 안 함. 045는 서버·색칠 앱이 같이 바뀌어야 번호 줄이 보인다(예전 서버면 줄 숨김, 예전 색칠 앱은 그대로 동작). AGENTS.md API 표·`docs/agent-rules.md` 사본 갱신.

### 2026-12-16 Claude — 광장 서쪽 입구 정렬 · 안내판 개조식
- 한 일: 광장 서쪽 길(z 0)을 x −19.5에서 남북으로 갈라 x −26의 두 문(아레나 z −6 · 미로 z 6)까지 흙길로 이음. 두 문 사이에 점수판·무서움 주의 판을 나란히 두고 뒤 벽을 한 줄로 이음. 무기 거치대·연습장은 아레나 갈래 남쪽으로 옮김(거치대 004·005 뺌). 도착점 `HubGatePoint`·`MazeGatePoint`도 옮김. 안내판 7개(아레나 입구·물감총 규칙·미로 규칙·무서움 주의·사진·포토존·탈출 성공) 글을 개조식으로 바꿈. 여러 줄 본문은 왼쪽 정렬하고 본문 칸을 넓힘(`Sign`). 오른손 고정 문구·귀신·무서움 줄이기 누락·작은 글자도 고침. 이어서 안내판·손 카메라 상태 글·PC Esc 조작표의 "찰칵"을 "촬영"으로 바꾸고 문구를 다듬음(카메라 넣기 안내는 왼손잡이면 X). `WorldBuilder.Build(false)`로 World 다시 지음. 콘솔 Error 0, 스크린샷으로 확인함.
- 남은 일: 실제 Play·VR에서 포털 왕복과 판 글자 크기 확인.
- 주의: 씬 NetworkObject는 그대로지만 포털 도착점이 바뀌었으므로 서버·Quest·PC 클라이언트를 같은 빌드로 맞춘다.

### 2026-12-16 Claude — 058 관제 앱 업데이트 버튼
- 한 일: 개발 PC `tools/push_server_update.ps1`(zip + `update-info.json` + Taildrop), A PC 관제 앱 [서버 관리] "서버 업데이트" 칸·[업데이트 적용](`ServerConsoleUpdate.cs`), 적용 스크립트 `tools/server_update.ps1`(빌드 때 `Builds/Server`로 복사). 임시 폴더에서 적용·데이터 보존·중간 실패 되돌리기 확인, Unity 컴파일 오류 없음.
- 남은 일: 이 기능이 든 게임 서버를 빌드해 처음 한 번은 손으로 덮어써야 한다. 관제 화면의 칸·버튼은 실제 빌드에서 확인 필요.
- 주의: 버튼을 누르면 접속이 모두 끊긴다(자동 적용 없음). 새 게임 서버는 054·056 코드라 Quest APK(11-20)·학생 PC 게임(12-14)과 맞지 않으니 함께 다시 빌드.

### 2026-12-16 Claude — 055·056 마무리 (Codex 구현, 사용량 소진으로 멈춤)
- 한 일: Codex 구현분을 재확인했다(콘솔 Error 0, EditMode 38/38, 레이스 grep·씬 0건). 검증 기록 [`055-056-results.md`](design/055-056-results.md)를 쓰고(Codex 마지막 확인: 함정 동기화 61구간 일치·형광등 PC 밀림 약 1.4 m·출구 줄무늬 5~8), 두 지시서를 완료로 바꿨다. `server-pc-setup.md`의 레이스 문구를 지웠다.
- 남은 일: 한 판 시간(혼자·3명)은 040 리허설. 데스크톱 목표 줄 상태 전환·함정 되돌림 방향(양방향, 병 유지)·VR 형광등 Stun은 확인 기록이 없다. 서버·Quest·Windows 최종 빌드(`docs/release.md`).
- 주의: 변경 111개가 커밋되지 않았다(지시서는 056a~d 따로 커밋을 요구했지만 이미 섞여 있음). 레이스 NetworkObject가 없어졌으니 056 이전 빌드와 섞지 않는다. 055 전후 캡처는 없다.

### 2026-12-16 Claude — 런처 배포 키 생성·A PC 전송
- 한 일: 개발 PC `build.ps1`로 실제 배포 키 생성(지문 `2295aa121249a8b8`, 개인키 `%USERPROFILE%\.paintworld`)·런처 빌드. 키 두 파일과 `Builds/Dist/PaintWorldServer_update_launcher.zip`(서버 코드·Contract·색칠 앱·Windows 클라이언트·런처, 게임 서버·data 제외)을 Taildrop으로 A PC에 보냄.
- 남은 일: A PC에서 키 넣기·zip 덮어쓰기·`uv sync`·관리 모드 켜기·`publish`. 키 USB 백업, `Launcher/trust/release-public.json`·3D_Paninting 057 변경 커밋.
- 주의: zip 속 색칠 앱(11-25)·Windows 클라이언트(12-14)는 최신이 아니다 → 최종 빌드 뒤 다시 `publish`(r2). 게임 서버는 A PC의 11-20 그대로.

### 2026-12-16 Claude — 057 런처 승인 줄이기·원격 주소 변경
- 한 일: 사용자 결정대로 해시 손 대조·설치 확인 코드·기기 등록 승인을 없앴다(배포 서명은 유지). 서버는 새 런처를 바로 승인(같은 번호가 접속 중이면 "번호 중복 대기", 꺼진 예전 설치는 교체), 관리 화면 [선택 서버 주소 바꾸기] → 보고 응답 `moveServer` → 런처가 새 서버의 서명·승인 번호를 확인한 뒤 전환, 실패는 `moveResult`로 보고. `launcher_release.py publish`(준비 + 승인). 서버 pytest 173개, 런처 dotnet test 48개 통과.
- 남은 일: 실제 서버 2대 사이 주소 변경·설치 마법사 화면은 실행해 보지 않았다. `build.ps1`이 공개키가 없으면 이 PC에서 배포 키를 만든다(스크래치로 확인) → 실제 첫 빌드 뒤 `%USERPROFILE%\.paintworld`를 A PC로 복사·USB 백업·공개키 커밋.
- 주의: 원격 주소 변경은 관리 모드에서만 동작하고, 새 서버에 같은 배포 키·이력(`restore`)과 관리 모드가 있어야 한다. Codex 055가 같은 `Server/static`을 동시에 고치는 중(내 변경은 download.html/js·launcher-management.html/js/css의 해당 부분만).

### 2026-12-16 Claude — 배포 검토·절차 정리
- 한 일: 빌드 스크립트·deploy.ps1·서버 배포 코드·기존 산출물을 대조해 [`docs/release.md`](release.md)(대상 표, 검토 결과 7건, 동결 → 빌드 → zip → A PC → Quest → 학생 PC 순서, zip 명령은 robocopy 목록 모드로 확인)를 썼다. `event-1218.md` §4에 링크.
- 남은 일: 최종 빌드는 055·056 완료 뒤. 런처(042)를 이번 행사에 쓸지 결정 — 쓰면 배포 키 `keygen`부터(`Launcher/trust/` 비어 있음). 040 검증은 그대로 대기.
- 주의: 지금 산출물(APK·서버 11-20, 클라이언트 12-14)과 `Builds/Dist/PaintWorldServer_update.zip`(11-20)은 054 이전이라 쓰면 안 된다. 학생 PC 게임은 자동 갱신이 없어 다시 받아야 한다.

### 2026-12-16 Codex — 055·056 설계 검토
- 한 일: [검토안](design/055-056-review.md)과 [목표 표시 시안](design/055-056-preview.html)을 작성했다. 코드 대조와 300시드 격자 실험으로 휴게실 겹침·병 운반 거리·함정 뒤 병 후보를 비교했다.
- 남은 일: 055·056 모두 구현 대기. 목표 표시와 미로 확장부터 검증하고, 함정 검증 뒤 레이스 입구를 닫는 안을 제안했다.
- 주의: 격자 계산은 플레이 시간 측정이 아니다. 시안 7상태 로직만 확인했고 브라우저 표시·Unity·Quest 실기는 미확인이다.

### 2026-12-16 Claude — 054 공포 미로 협동 탐색·귀신 3종
- 한 일: 관찰·기획 후 사용자 결정(무서움 중간·판마다 새 지도·그림자/경비/마네킹·행사 전 전체)대로 구현. `MazeGrid(seed)` + `MazeMap`(실행 중 사무소 지도) + `MazeRun`(시드·물감 병·문·팀 기록·코인·손도장) + `MazeBeams`, 귀신 종류별 `MazeDirector`·`MazeGhost`·셰이더 `MazeGhost`·소리, 잡힘 회색 연출, "무서움 줄이기"(VR 설정 창·데스크톱 Esc), 관제 [새 지도]. EditMode 64/64, 에디터 Host + 데스크톱 클라이언트 2개로 지도 동기화·병 줍기/붓기·문·탈출 기록·귀신 3종 잡기·마네킹 굳기·경비 발견 확인.
- 남은 일: Quest 실기 프레임(미로 안 20명, 지도 생성 순간 끊김)·VR 손도장 트리거·설정 창 버튼 3칸 배치·사람 리허설에서 무서움 정도 확인. 경비 "놓침"은 코드만(직접 관찰 못 함).
- 주의: 새 씬 NetworkObject(`MazeRun`, 귀신 3) → 054 이전 빌드와 섞지 않는다. 서버·Quest·Windows 클라이언트 모두 다시 빌드. `Art/Meshes/Maze_Walls.asset`은 안 쓰지만 지우지 않음. 미로 방만 다시 짓기 `WorldBuilder.ApplyMazeInterior()`.

### 2026-12-16 Claude — 053a 아레나 순위·물감 폭풍·칭호
- 한 일: 클라이언트 4개 + 봇으로 5분 경기를 관찰(내 순위를 모름, 마지막 2분 뒤집힘 없음, 필살기 잦음, 슈터 독주, 코인 빠름)해 개선안 4개를 냈다. 승인된 안 1~3을 넣었다: HUD 순위 줄 "2위 · 1위와 −4.3", 남은 60초 물감 폭풍(칠하기 ×1.5·잉크 회복 ×2), 결과 칭호 칠하기왕·다운왕·막판왕(+10 코인). 순수 규칙 `ArenaRules` + EditMode 47/47. 같은 봇 조건 재실행에서 마지막 1분 1위 바뀜 0 → 3번.
- 남은 일: 사람 리허설로 순위 줄을 보고 행동이 바뀌는지, 폭풍 3초 알림·VR 손 판 순위 줄 확인. 안 4(필살기 900칸·개틀링/호스 반지름)는 리허설 뒤 결정. 코인 쌓이는 속도는 053과 따로.
- 주의: `ArenaMatch._titleOwners` 네트워크 변수 추가 → 053a 이전 빌드와 섞지 않는다. 칭호는 한 사람당 하나·순위 줄 %는 후속 변경(EditMode만 확인, `Builds/WindowsClient`는 그 전 빌드). 관찰 봇 스크립트·기록은 `Library/Captures053/`(sampler.cs = execute_code 본문, bots.ps1).

### 2026-12-16 Claude — 052c 레이스 새 장애물·코인·관전 모드 (052 완료)
- 한 일: 술통(골인 앞 가로로 굴러옴)·닭(문 뒤를 오감)·진흙 우회길(속도 ½, `RaceMud`) 추가, 완주·통과·우승 코인(한 판 최대 40), 관전 레이스 모드(선두 ↔ 통과선 바로 밖). Server 역할 + 클라이언트 3개로 장애물 모습·코인 적립·관전 칩·관제 레이스 칸 확인, EditMode 27/27.
- 남은 일: 실제 사람 플레이로 술통·닭 맞음, 진흙 길 속도, 한 판 길이 확인. VR 기기 확인(멀미·맞음 느낌·발판 흔들림).
- 주의: 레이스 방을 다시 지어 World.unity 변경이 크다(레이스 방만). 새 머티리얼 `Race_Mud`·`Race_MudDark`·`Race_Chicken*`. `PlayerLocomotion.SurfaceSpeedScale`은 `OnDisable`에서 1로 돌아간다.

### 2026-12-16 Claude — 052b 레이스 파티 3라운드 판
- 한 일: 한 판 = 레이스 → 버티기 → 결승, 통과자만 다음 라운드, 결승 1등 왕관. 버티기 판 `RaceSurvivalPad`(시드 + 서버 시간으로 발판이 흔들리고 사라짐, 떨어지면 둘레 길)와 `NetworkPlayer.MoveRigTo`를 추가했다. Host + 클라이언트 3개로 한 판 전체와 다음 판까지 확인. EditMode 27/27. 레이스 구덩이 슬라임이 바깥 잔디에 가려 땅처럼 보이던 것도 고쳤다.
- 남은 일: 052c(술통·닭·진흙 지름길, 코인 적립, 관전 레이스 모드). 실제 사람이 달리는 한 판 길이, 버티기 4명 이상 조기 종료, 관제 화면 글자, VR에서 발판 흔들림이 보이는지 확인.
- 주의: `RaceParty` 네트워크 변수가 늘어 052a 빌드와도 섞으면 안 된다. 레이스 구역 범위가 북쪽으로 넓어졌다(`WorldBuilder.RaceZoneBounds`). 레이스 방만 다시 지을 때는 `WorldBuilder.ApplyRaceInterior()`.

### 2026-12-16 Claude — 052 레이스 파티 라운드 기획 + 052a
- 한 일: 데스크톱 클라이언트 2개로 기존 코스를 관찰하고 기획안 A(탈락형 3라운드, 탈락자는 유령으로 계속)를 승인받아 지시서에 기록. 052a로 동시 출발 레이스 1라운드(`RaceParty`·`RacePartyRules`·출발 문·서버 순위·유령 색·VR 맞음 = 잠깐 멈춤·날아가는 아바타·관제 버튼)를 만들고 Host + 클라이언트 3개로 한 판 흐름을 확인했다. EditMode 19/19.
- 남은 일: 052b 버티기·결승·3라운드 판, 052c 새 장애물·코인·관전 모드. VR 기기에서 멈춤·비네트 느낌, 머리 가까운 아바타 숨김, 사람 플레이 시간(120초·20초 유예) 확인.
- 주의: 새 씬 NetworkObject `RaceParty`가 생겨 12/18 배포본과 섞지 않는다. 레이스 방만 다시 지을 때는 저장된 World에서 `WorldBuilder.ApplyRaceInterior()`. Windows 빌드 때 `Mobile_RPAsset` 등 설정 파일이 바뀌어 되돌렸다.
