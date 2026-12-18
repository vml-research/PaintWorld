# 작업 현황판

Claude Code·Codex가 함께 보는 현황판. 규칙은 `AGENTS.md` "작업 방식".
작업을 시작할 때 "진행 중"에 쓰고, 끝내면 "최근 완료"로 옮기고 "인계 기록"을 남긴다.

**2차 행사는 2026-12-18에 진행하고 끝났다.** 준비 기록은 [`docs/event-1218.md`](event-1218.md)에 그대로 두고 더 갱신하지 않는다. 다음 행사는 미정.

## 진행 중
| 작업 | 담당 | 시작 | 범위·메모 |
|---|---|---|---|
| (없음) | | | |

## 대기
| 지시서 | 담당 | 메모 |
|---|---|---|
| [044 Quest 일괄 관리와 무선 배포](specs/044-quest-device-management.md) | 누구나 | 042·043과 독립 · 개발 PC ASUS 망에서 배포(행사장 망과 분리) · USB/무선 중복 제거·선택 설치·실행·종료 |

## 검토 대기 (`구현 완료`)
| 지시서 | 구현 | 메모 |
|---|---|---|
| (없음) | | |

## 최근 완료 (10개 유지)
| 지시서·작업 | 담당 | 날짜 |
|---|---|---|
| 행사 종료 정리: 현황판·040 종료·문서의 "남은 일" 표현 | Claude | 2026-12-18 |
| [040](specs/040-event-release-check.md) 종료 (행사 진행, 미체크 항목은 기록 안 됨) | Claude | 2026-12-18 |
| `/scan` 사진 입력: 카메라 강제(`capture`) 빼고 보관함 이미지 첨부 허용 | Claude | 2026-12-18 |
| 관제 앱 [서버 관리] [Quest 모두 실행] 버튼(USB + Wi-Fi 무선 ADB) · 서버 빌드에 adb 포함 | Claude | 2026-12-18 |
| 실습 안내 10쪽 스캔 장식 장 추가·14장으로 정리 | Claude | 2026-12-18 |
| 실습 안내 기존 12·13쪽 삭제·13장으로 정리 | Codex | 2026-12-18 |
| 실습 안내 기존 14쪽 장소별 조작 설명 삭제·15장으로 정리 | Codex | 2026-12-18 |
| 실습 안내 15쪽 Quest 3 컨트롤러 그림과 16쪽 실습 시작 화면 정리 | Codex | 2026-12-18 |
| 실습 안내 16장 개조식 정리·조작법 4장·마지막 장 삽화 3종 | Codex | 2026-12-18 |
| Paint World 실습 안내 12장 디자인·실습 순서 정리, PDF 재출력 | Codex | 2026-12-18 |

## 인계 기록 (최신이 위, 20개 넘으면 오래된 것 삭제)

### 2026-12-18 Claude — 행사 종료 정리
- 한 일: 현황판 맨 위 안내를 "행사 종료"로, 대기에서 040을 빼고 지시서 상태를 `종료`로 바꿨다. `event-1218.md` 맨 위에 종료 표시, README·dev-setup의 "남은 일"을 "준비 기록"으로 고쳤다. 에디터를 닫고 폰트 SDF 2개·`Title_Fade.mat` 부산물을 HEAD로 되돌렸다.
- 남은 일: 미커밋 변경(Quest 모두 실행·`docs/slides/`·문서) 커밋. A PC `3D_Paninting/Server/data/`(캐릭터·사진·코인·로그) 백업.
- 주의: 040의 미체크 항목(Quest 설치·리허설 결과)은 기록되지 않은 채 닫았다. 044는 대기로 남겨 둠.

### 2026-12-18 Claude — `/scan` 이미지 첨부 허용
- 한 일: `3D_Paninting/Server/static/scan.html` 사진 입력에서 `capture="environment"` 삭제, `accept`를 `image/jpeg,image/png`로(아이폰 HEIC → JPEG 자동 변환).
- 남은 일: 실제 휴대폰(아이폰·안드로이드)에서 보관함 선택 확인, A PC 서버에 반영.
- 주의: 서버 쪽 검사(JPG/PNG·20MB)는 그대로.

### 2026-12-18 Claude — 관제 앱 Quest 모두 실행
- 한 일: 관제 앱 [서버 관리]에 [Quest 모두 실행] 카드(`ServerConsoleQuest.cs`: USB 기기 `tcpip 5555` → 사설망 /24에서 5555 열린 기기 `adb connect` → `ro.serialno`로 묶어 `monkey -p com.jobexperience.world`, 끝나면 `kill-server`로 adb.exe 잠금 해제). `BuildServer`가 Unity SDK platform-tools의 adb를 `Builds/Server/adb/`에 복사. 배치 모드 컴파일 오류 없음.
- 남은 일: 서버 빌드 다시 만들어 A PC에 반영(`push_server_update.ps1`), A PC에 Quest USB 연결해 실기 확인.
- 주의: Quest를 재부팅하면 무선 ADB가 꺼져 USB로 한 번 다시 꽂아야 함. Quest마다 A PC에서 처음 연결할 때 헤드셋 안 "USB 디버깅 허용"(항상 허용)이 필요(관제 화면에 "승인 필요 N대"로 뜸). A PC에 Quest USB 드라이버가 없으면 기기가 안 보일 수 있음. 실기 미확인.

### 2026-12-18 Claude — 실습 안내 스캔 장 추가
- 한 일: docs/slides/ Paint World 실습 안내_개선본 PPTX·PDF 9쪽(색칠 앱 조작법) 뒤에 10쪽 "내 물건을 3D 장식으로" 추가(4쪽 틀 복제, 영상 S2-6·7·8 이어 붙인 30초·소리 없음, 3단계 + 노트). 컨트롤러 장 글자 쪽 번호 12 → 13.
- 남은 일: 현장 PC에서 10쪽 영상 클릭 재생 확인. 스캔 작업기를 안 켜면 10쪽 건너뛰기(노트에 적음).
- 주의: 이제 14장. 13쪽 컨트롤러, 14쪽 색칠 앱 열기. 9·13쪽 쪽 번호는 글자라 장을 더 넣으면 손으로 고쳐야 함.

### 2026-12-18 Codex — 실습 안내 13장으로 정리
- 한 일: docs/slides/ Paint World 실습 안내_개선본 PPTX·PDF에서 기존 12쪽 VR 컨트롤러 기본 조작과 13쪽 내 번호로 입장하기 삭제, 그림 쪽 번호 갱신.
- 남은 일: 현장 PC에서 영상 재생 확인.
- 주의: 12쪽은 컨트롤러 그림, 13쪽은 색칠 앱 열기. 남은 슬라이드의 노트와 영상 3개 유지.

### 2026-12-18 Codex — 실습 안내 15장으로 정리
- 한 일: docs/slides/ Paint World 실습 안내_개선본 PPTX·PDF에서 기존 14쪽 장소별 오른손 버튼 사용법 삭제, 컨트롤러 그림 쪽 번호 갱신.
- 남은 일: 현장 PC에서 영상 재생 확인.
- 주의: 14쪽은 컨트롤러 그림, 15쪽은 색칠 앱 열기. 장소별 조작은 컨트롤러 발표자 노트에 유지.

### 2026-12-18 Codex — 실습 안내 15·16쪽 수정
- 한 일: docs/slides/ Paint World 실습 안내_개선본.pptx 15쪽 PC 키 설명을 Quest 3 Touch Plus 모델 렌더 3개와 버튼 안내로 교체, 16쪽은 로고와 ‘색칠 앱 열기’만 표시. PDF 재출력.
- 남은 일: 현장 PC에서 영상 재생 확인.
- 주의: 최신 PPTX의 1~14쪽과 영상 그대로 유지. 15쪽은 오른손잡이 기준. 기존 mascots/ 원본 보존.

### 2026-12-18 Codex — 실습 안내 개조식·조작법과 마지막 장 삽화
- 한 일: docs/slides/의 Paint World 실습 안내_개선본 PPTX·PDF 16장. 9쪽 색칠, 12쪽 VR 기본, 14쪽 장소별 버튼, 15쪽 PC 조작 추가. 16쪽 삽화 원본은 mascots/ PNG 3개.
- 남은 일: 현장 발표 PC에서 4·5·11쪽 영상 클릭 재생 확인.
- 주의: VR 조작은 오른손잡이 기준. 12쪽에 왼손잡이 전환 안내. 기존 12장 발표자 노트와 영상 파일 유지.

### 2026-12-18 Codex — 실습 안내 12장 디자인 개선
- 한 일: docs/slides/의 Paint World 실습 안내_개선본.pptx 시연 화면 확대·실습 단계와 안전 약속 정리 후 PowerPoint에서 PDF 재출력.
- 남은 일: 현장 발표 PC에서 4·5·10쪽 영상 클릭 재생 확인.
- 주의: 현재 PPTX 12장이 기준. 발표자 노트와 영상 3개 유지. 이전 26장 HTML 사본과 별개.

### 2026-12-17 Claude — 실습 안내 개선본 검수·개조식 정리
- 한 일: `docs/slides/Paint World 실습 안내_개선본.pptx` 26장 제목·본문·표·발표자 노트를 개조식으로 바꾸고 PDF를 PowerPoint로 다시 뽑았다. 수치(코인 가격·스캔 50·물감 폭풍 ×1.5/×2·미로 17칸·코인 적립)와 UI 문구는 코드와 대조해 맞음. 7쪽 "어떤 색이 가장 넓게 칠했는지" 호응 오류 고침.
- 한 일(추가): 설명 자료로 성격을 맞춤 — 옛 6쪽(앱 설치·빌드) 삭제, 수업용 질문·생각해 보기 문구 제거, 16쪽에 헤드셋 쓰는 영상(`Builds/Video/clips/S3-1.mp4`, 17초·소리 없음, 클릭 재생) 장 추가, 17쪽 첫 화면 설명에서 헤드셋 맞추기 중복 제거. 26장 유지. 이어서 설명 영상 클립을 8장에 넣음(4 Unity S1-3·4·2 이어 붙임, 5 나무통 S1-5, 11 색칠 S2-2·3, 12 장식 S2-4, 13 스캔 S2-7·8, 14 보내기 S2-5 잘라 냄, 21 경기장 S3-8, 24 카메라 S3-6). 옛 화면이라 뺀 클립: S3-2(로고 PAINT SURVIVOR), S3-7(옛 경기장 문), S3-5(미로 없는 지도). 이어서 13장으로 재구성: 점수 동기화·의견 반영 장 삭제, 4쪽 영상 마을 구간 컷(S1-3 앞 6.3초 + S1-2), 5쪽 컴포넌트 설명(S1-5 + S1-6), 6쪽 기술을 카드 6장으로, 색칠 앱·게임 플레이는 직접 시연용 체크리스트 2장(세부 수치는 노트)으로 줄여 VR 안전·헤드셋 영상 뒤에 둠. 최종 12장(사용자 PowerPoint 수정 반영): 4쪽 S1-3 앞+S1-4 배치+S1-2, 5쪽 S1-5만(스크립트는 글), 7쪽 직업 카드, 11쪽 게임 플레이 간지(세부는 노트), 12쪽 마무리(오린 캐릭터·로고·단계 알약). 미션 장 삭제.
- 남은 일: 그림 안 글(3쪽 "받아서 입혀요", 18쪽 "쏘기 · 찰칵")은 이미지라 그대로. 12쪽은 색칠 앱의 ① 체형 단계를 안 다룸. 발표 PC에서 영상 재생 확인.
- 주의: 원본 HTML(`docs/slides/project`)·온라인 아티팩트는 그대로라 개선본과 문장이 다르다.

### 2026-12-17 Codex — Paint World 실습 안내 발표자료 개선
- 한 일: 원본 PDF와 docs/slides 사본을 바탕으로 발표용 PPTX와 PDF를 만들었다. 안전 안내를 착용 앞으로 옮기고 사진 수령 절차를 갱신했다. PowerPoint에서 26장과 표 6개를 확인하고 발표자 노트와 PDF 본문을 대조했다.
- 남은 일: 현장 운영에 따라 14쪽 스캔과 19쪽 PC 게임 시연을 선택한다.
- 주의: 원본 PDF와 HTML, 온라인 아티팩트는 그대로다. 수정본은 docs/slides의 별도 파일이며 발표자 노트는 PPTX에 있다.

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
