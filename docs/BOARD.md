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
| [033 저장 실패 시 포인트와 인덱스 일관성](specs/033-storage-write-failure.md) | 누구나 | R1 · 저장 실패·재시도 모의 테스트 |
| [037 색칠 앱의 장식 누락 안내](specs/037-paint-upload-warning.md) | 누구나 | R8 · 3D_Paninting 색칠 앱 |
| [040 행사 최종 빌드·배포 묶음 검증과 리허설](specs/040-event-release-check.md) | 누구나 | F1 · 최종 반영 뒤 배포본·현장 확인 구분 |
| [044 Quest 일괄 관리와 무선 배포](specs/044-quest-device-management.md) | 누구나 | 042·043과 독립 · 개발 PC ASUS 망에서 배포(행사장 망과 분리) · USB/무선 중복 제거·선택 설치·실행·종료 |
| [045 내 사진 받기 번호 골라 받기](specs/045-photo-number-select.md) | 누구나 | 041 확장 · 서버 `viewNumber`·`numbers` + 색칠 앱 번호 버튼 줄. 12/18 행사 전, 040 실기 확인에 포함 |
| [052 레이스 동시 출발 파티 라운드](specs/052-race-party-rounds.md) | 누구나 | 024 "동시 출발 안 함" 결정 변경 · 기획 → 승인 → 구현 |
| [053 아레나 더 재밌게](specs/053-arena-more-fun.md) | 누구나 | 기존 틀 유지 · 관찰 → 개선안 승인 → 구현 |
| [054 미로 협동 탐색·귀신 종류](specs/054-maze-coop-horror.md) | 누구나 | 025 "긴장감만" 상한 재결정 · 새 귀신은 승인 대상 |
| [055 디자인 마무리](specs/055-design-unify.md) | 누구나 | 052~054 뒤 전체 화면 통일 |

## 검토 대기 (`구현 완료`)
| 지시서 | 구현 | 메모 |
|---|---|---|
| (없음) | | |

## 최근 완료 (10개 유지)
| 지시서·작업 | 담당 | 날짜 |
|---|---|---|
| [051 디자인 기반](specs/051-design-foundation.md) 토큰 통일·UiPalette·ui-guide·VR 기준 | Claude | 2026-12-15 |
| 새 PC 작업 준비 문서 [dev-setup](dev-setup.md)·AGENTS.md 사본 [agent-rules](agent-rules.md)·README | Claude | 2026-12-15 |
| [050 서버 관제 앱 UI·UX](specs/050-server-console.md) UI Toolkit으로 다시 만들기 | Codex·Claude | 2026-12-15 |
| [049 런처 다운로드 페이지](specs/049-launcher-download.md) | Codex | 2026-12-15 |
| [048 설치 마법사·로컬 관리자 화면](specs/048-launcher-setup.md) | Codex | 2026-12-15 |
| [047 학생 런처 라이브러리와 PC 관리 화면](specs/047-launcher-library.md) | Codex | 2026-12-15 |
| [046 세 콘텐츠 개선](specs/046-multiplayer-play.md) 레이스 분기·5분 물감 경기·미로 협력 홀 | Codex | 2026-12-15 |
| [042 학생 PC 런처](specs/042-student-pc-launcher.md)·[043 중앙 관리](specs/043-student-pc-management.md) 구현 (실기 확인 남음) | Claude | 2026-12-15 |
| [044](specs/044-quest-device-management.md) 배포망·행사망 구분 반영, Wi-Fi QR 제외 | Claude | 2026-12-15 |
| 042·043 검토 의견 반영 및 [044 Quest 일괄 관리](specs/044-quest-device-management.md) 지시서 작성 | Codex | 2026-12-15 |

## 인계 기록 (최신이 위, 20개 넘으면 오래된 것 삭제)

### 2026-12-15 Claude — 051 디자인 기반
- 한 일: `Tokens.uss` 색 묶음을 런처 색 하나로 합치고 USS 3종을 따라가게 했다. uGUI·OnGUI용 `Scripts/UI/UiPalette.cs`와 같은 값인지 보는 EditMode `UiPaletteTests`(2/2 통과), `docs/design/ui-guide.md`(결정: VR 판 = 혼합, 글꼴 = 웹만 Pretendard), 개인 스킬 `game-ui/references/vr.md`를 만들었다. 관제·관전·데스크톱 메뉴 전후 캡처 비교 완료([기록](specs/051-design-foundation.md)).
- 남은 일: VR 판 실제 모양·웹 글꼴은 055에서. 관전 강조색 `#70ccff`는 040·055에서 프로젝터 실물로 확인한다.
- 주의: 색을 바꿀 때는 `Tokens.uss`와 `UiPalette.cs`를 함께 고친다(한쪽만 고치면 테스트 실패). `Library/Captures051/`에 캡처가 있다(git 무시).

### 2026-12-15 Claude — 디자인·콘텐츠 개편 지시서 051~055
- 한 일: 사용자 순서대로 지시서를 썼다. 051 디자인 기반 → 052 레이스 파티 라운드 → 053 아레나 → 054 미로 협동·귀신 → 055 디자인 마무리. 052~054는 기획 → 사용자 승인 → 구현 → 검증 순서다.
- 남은 일: 052는 024 결정("동시 출발 안 함"), 054는 025 결정("긴장감만")을 바꾸므로 시작할 때 사용자에게 다시 확인한다.
- 주의: 이 PC는 집 PC 역할이다(`docs/dev-setup.md`). 동기화 필드가 바뀌면 12/18 행사 배포본(040)과 섞이지 않게 한다.

### 2026-12-15 Claude — 새 PC 작업 준비 문서
- 한 일: 로컬 전용 `AGENTS.md`의 git 사본 `docs/agent-rules.md`와 새 PC 준비 문서 `docs/dev-setup.md`(브랜치·설치 프로그램·로컬 파일 복원·저장소 밖 키·MCP 연결·확인 절차)를 만들고 README에 연결했다.
- 남은 일: 다른 PC에서 `docs/dev-setup.md` 순서대로 준비해 보고 빠진 것을 채운다.
- 주의: `AGENTS.md`를 고치면 `Copy-Item AGENTS.md docs/agent-rules.md`로 사본도 덮어써 커밋한다(AGENTS.md 본문에도 적음).

### 2026-12-15 Codex·Claude — 050 서버 관제 앱 UI·UX
- 한 일: Codex가 관제 앱을 UI Toolkit으로 다시 만들고 접속자·경기 운영·서버 관리·로그 탭으로 나눴다. 마지막 접속자가 나갈 때 공지 초안이 남는 것까지 확인했다. 사용량 소진 뒤 Claude가 `Builds/Verify050` 빌드 성공·콘솔 0건을 확인하고 [기록](specs/050-server-console.md)을 마무리했다.
- 남은 일: 040에서 `Builds/Verify050/서버_관제.bat`(또는 최종 서버 빌드)을 실행해 창 배치·탭·확인창과 클라이언트 접속 상태를 확인한다.
- 주의: Play 중 `Pretendard-*-SDF.asset`에 커닝 정보가 쌓여 수만 줄짜리 변경이 생긴다. 커밋하지 말고 되돌린다. `Title_Fade.mat` 렌더 큐가 또 3000으로 바뀌어 4000으로 원복했다.

### 2026-12-15 Codex — 049 런처 다운로드 페이지
- 한 일: /download에 런처 배너·공통 PC 번호 선택·파일명 확인·설치 안내를 적용했다. 서버 테스트 35개와 Chrome에서 4종 모의 파일 다운로드 및 6개 화면 폭을 [확인했다](specs/049-launcher-download.md).
- 남은 일: 040에서 학생 PC의 실제 서버 주소로 접속해 브라우저 다운로드 정책과 설치 과정을 확인한다.
- 주의: 서버 갱신 때 main.py와 Server/static의 다운로드 HTML·CSS·JS 및 그림 두 장을 함께 반영한다. 운영 배포 없음.

### 2026-12-15 Codex — 048 설치 마법사·로컬 관리자 화면
- 한 일: 3D_Paninting/Launcher 설치 2단계, 관리자 설정 4개 메뉴, 인증창을 047 디자인으로 통일했다. [검증 결과](specs/048-launcher-setup.md)와 운영 문서 갱신. Release 빌드·xUnit 47개·WinForms 17개 통과.
- 남은 일: 040에서 운영 키로 빌드한 뒤 학교 PC 배율·설치·자동 시작·바로가기·데이터 이동·복구를 확인한다.
- 주의: 연결 확인 중 주소를 바꾸면 다시 확인해야 한다. 관리자 설정의 자동 시작은 즉시 반영되며 관리 모드 다운로드는 서버 PC에서 한다. 운영 배포 없음.

### 2026-12-15 Codex — 047 런처 라이브러리·학생 PC 관리
- 한 일: 3D_Paninting 런처에 앱 목록·내장 배너·단계별 시작 버튼을 넣고, 관리 화면을 PC 현황·기기 등록·배포 관리·설정으로 나눴다. 선택 범위·취소 표시를 수정하고 [검증 결과](specs/047-launcher-library.md)를 기록했다. xUnit 47개·서버 22개 통과.
- 남은 일: 040에서 운영 공개키로 빌드·승인한 뒤 학교 PC 배율·실제 앱 실행·동시 업데이트를 확인한다.
- 주의: 목록의 체크 상자만 필터를 따른다. 전체 업데이트와 실패 전체 재시도는 필터와 무관하다. 운영 배포·키 생성은 하지 않았다.

### 2026-12-15 Codex — 046 레이스·물감 경기·미로 개선
- 한 일: World의 레이스·미로 내부만 갱신했다. 레이스 분기·선두와의 차이, 물감 5분·시작/결과·실제 다운 보상, 미로 시야·폭·두 홀의 공동 길 안내와 복귀를 구현했다. [Host Play 검증 기록](specs/046-multiplayer-play.md).
- 남은 일: 040에서 서버·PC·Quest 동시 재빌드, 여러 대의 안내 동기화·72fps·손전등·합류 난이도와 실제 코인 적립을 확인한다.
- 주의: NGO 동기화 필드와 RPC가 달라 구버전과 섞지 않는다. 에디터도 5분이며 빠른 결과 확인은 관제 [지금 끝내기]를 쓴다.

### 2026-12-15 Claude — 042·043 학생 PC 런처·중앙 관리 구현
- 한 일: 3D_Paninting `Launcher/`(C# net48 exe, 서명 목록 검증·설치·복구·자기 업데이트·관리 보고, xUnit 29개), 서버 `launcher_release.py`(keygen·prepare·approve·backup·restore)·`launcher_dist.py`·`launcher_management.py`·`/launcher/manage` 화면, `/download` 런처 칸. 임시 키로 런처 빌드 → 서버 승인 → 번호별 zip → 설치·실행, 관리 모드 등록·일괄 승인·업데이트 전송까지 이 PC에서 확인.
- 남은 일: 실제 배포 키 `keygen`(서버 PC)·공개키 커밋·`build.ps1` 빌드, 실제 Unity 빌드 두 개와 학교 PC(일반 계정·SmartScreen·재부팅·자동 시작·UDP)로 042·043 확인 항목 실기 시험.
- 주의: `Launcher/trust/release-public.json`이 없으면 `build.ps1`이 멈춘다(개발용 키를 넣지 말 것). 배포 개인키·`data/launcher/`는 배포 zip에 넣지 않는다. 3D_Paninting `.gitignore`에 `!Launcher/**/*.csproj` 추가.

### 2026-12-15 Claude — 044 배포망·행사망 구분
- 한 일: 044에 Quest 설치는 개발 PC ASUS 망(`192.168.50.31`), 행사는 행사장 공유기 망(지금 ipTIME)이라는 구분을 넣었다. Wi-Fi QR은 범위에서 빼고 사진 카드 QR을 쓰며, 서버 접속 확인은 040으로 옮겼다. 설정 `serverIp`가 개발 PC 주소면 설치를 막는 조건을 추가했다.
- 남은 일: 행사 때 ASUS를 행사장으로 옮길 예정(확정 전)이라 `AGENTS.md`·`docs/server-pc-setup.md`의 "A PC = ASUS"는 그대로 두었다. 옮기는 순서·확인 항목은 `docs/event-1218.md` 3절. 044는 구현 대기다.
- 주의: 이 PC의 빌드 IP 자동 적용은 꺼져 있다(APK `serverIp` = `192.168.50.100`). 공유기를 바꾸면 학생 PC 바깥 주소(config.json `serverUrl`)가 바뀐다. 공유 ZIP 경로 `/download/PaintWorldServer.zip`은 아직 열려 있다.

### 2026-12-15 Codex — 042·043 보완과 044 Quest 지시서 작성
- 한 일: 042·043에 최초 설치 검증, 관리 전환·서버 이전, 등록·취소 재전송, 게임 주소 처리를 반영했다. 044에 Quest 등록·배터리·Wi-Fi QR·무선 재연결·선택 배포·실행·종료와 검증 절차를 작성했다.
- 남은 일: 세 지시서 모두 구현 대기다. 043은 042 이후, 044는 독립 진행할 수 있다.
- 주의: QR은 Wi-Fi 연결용이다. 044 에디터 설치의 자동 삭제 방지는 구현 전이다. 기존 배포 스크립트는 서명 불일치·버전 하락 시 앱을 삭제할 수 있다.

### 2026-12-15 Codex — 042·043 수정안 검토와 Quest 배포 조사
- 한 일: [검토 기록](reviews/042-043-deployment.md)에 관리 모드 전환·승인 복구·첫 설치 확인과 Quest 배포 절차를 정리했다. 모의 무선 ADB 2대에 설치·설정 전송 명령을 확인했다.
- 남은 일: 042·043은 구현 대기다. 040에서 새 APK로 Quest Wi-Fi QR·무선 설치·재부팅 후 실행을 실기 확인한다.
- 주의: 개발 PC의 Server/data/share/PaintWorldServer.zip에 사진·캐릭터·로그 항목이 있다. 해당 경로는 인증 없이 제공되므로 A PC 공유 폴더를 확인한다. USB와 무선 동시 연결 시 같은 Quest가 중복 표시된다.

### 2026-12-15 Claude — 3D_Paninting 장식 29개·체형·코인 반영
- 한 일: 3D_Paninting main pull(로컬 미커밋 031/041·자동 업데이트 변경은 stash 후 복원, PaintUI.cs 충돌은 코인 표시·내 사진 받기 둘 다 유지). VR CharacterAppearance가 body.build로 Slim·Chubby 적용, HUD·관제 "포인트" → "코인".
- 남은 일: Quest에서 장식 29개 위치·날개 시야·체형 1/5 확인, 전체 재빌드·배포(Quest·서버·학생 게임·색칠 앱), A PC 서버 코드·item_ids.json 교체.
- 주의: 3D_Paninting stash@{0}에 pull 전 로컬 변경 사본이 남아 있다(확인 뒤 drop). 서버 테스트 test_downloads_survive_concurrent_reuploads가 가끔 PermissionError(단독 재실행 통과).

### 2026-12-15 Codex — 학생 PC 런처 개선 지시서 작성
- 한 일: 042에 배포 승인·검증·복구를 반영하고, 043에 20대 중앙 관리와 행사 운영 절차를 작성했다.
- 남은 일: 042 → 043 순서로 구현·시험한다. 두 지시서 모두 대기 중이다.
- 주의: 기본 동시 다운로드는 4대다. 학교망에서 조정하고 설치 일치·실행 확인·게임 접속을 구분한다.

### 2026-12-15 Codex — 042 학생 PC 런처 설계 검토
- 한 일: 지시서와 배포·설정 코드를 대조하고 임시 캐시에서 현 빌드의 공용 ZIP 생성과 버전·실행 파일·백업 제외를 확인했다. 색칠 39.34 MiB, 게임 94.15 MiB.
- 남은 일: 20대 준비 현황과 일괄 사전 다운로드, 배포본 검증·복구, 행사 버전 고정안을 제안했다. 지시서와 코드는 그대로이며 042 구현은 대기 중이다.
- 주의: 이 PC에서 게임 ZIP 최초 생성에 9.88초가 걸렸다. 배포 전 ZIP을 미리 만들고 학교망에서 동시 다운로드와 게임 접속을 따로 확인할 것.

### 2026-12-15 Codex — PaintWorld 브랜치 푸시
- 한 일: origin/codex/paintworld-round-input-travel 푸시 후 원격과 로컬 23c40be 일치 확인.
- 남은 일: 기존 미커밋 변경은 작업 폴더에 보존.
- 주의: 기존 e488d26 포함. 원격 main은 9e4e371 유지.

### 2026-12-15 Codex — 034·036·038 PaintWorld 우선 작업
- 한 일: 라운드 발표 고정·4천 건 복원·초기화, Esc 입력 차단·광장 번호 제한, 관제 이동과 페이드 복구. Host·화면 있는 서버·Windows 검증 클라이언트 확인. 세부 결과는 각 지시서 참고.
- 남은 일: 3D_Paninting 협업 변경 동기화 뒤 033·037. 040에서 실제 캐릭터 전환·Quest·통신 단절 후 자동 재접속 확인.
- 주의: 게임 RPC가 바뀌어 서버·Quest·PC를 함께 재빌드해야 한다. Builds/Verify034는 자동 입력을 넣은 테스트 전용으로 배포 금지. 3D_Paninting 수정 없음.

### 2026-12-15 Claude — 색칠 앱 자동 업데이트
- 한 일: 학생 PC zip에 `색칠앱_시작.bat`·`update.ps1`·`version.txt` 추가, 서버 `/api/paintapp`에 `version`, `/download/PaintApp_base.zip` 추가(3D_Paninting Server). 테스트 2개, 서버 136건 통과, 이 PC에서 가짜 빌드로 갱신·변경 없음·서버 꺼짐 확인.
- 남은 일: 학교 학생 PC 실기 확인(실행 정책·백신·SmartScreen), 기존 PC는 새 zip을 한 번 다시 받아야 함. 게임 클라이언트(`GameClient`)는 적용 안 함.
- 주의: 학생은 exe 대신 bat로 켜야 갱신됨. 새 빌드에서 사라진 파일은 지우지 않음. 20대 동시 갱신이면 서버 업링크로 빌드 전체(수백 MB)×20.

### 2026-12-14 Codex — 041 색칠 앱 내 사진 받기
- 한 일: 자리 승인·현재 조 QR·사진 수 표시와 닫기·초기화 처리. 서버 134건 통과, 색칠 앱 Unity Play 확인.
- 남은 일: 040에서 서버·색칠 앱 함께 갱신, 학교망 20대 승인 및 휴대폰 두 종류로 화면 QR 확인.
- 주의: [사진 카드]에서 행사 발급 후 PC 대조·일괄 승인. 촬영 중지 전에 화면 QR을 연다. 인쇄 선택.

### 2026-12-14 Codex — 031 조별·자리별 사진 QR
- 한 일: 관제 PC 카드 발급·인쇄·조 전환·종료, 조·번호별 사진 열람, 손 카메라 조 확인과 지연분 분리. 서버 전체 132건, Chrome A4 조별 5쪽, Play 7번 재전송 검증.
- 남은 일: 다음은 033. 040에서 서버와 기기 앱 동시 배포, 실물 카드와 아이폰·안드로이드 수령 확인.
- 주의: 3D_Paninting/Server/photo_sessions.py 신규 파일 포함. data/와 카드·발급 정보는 배포 제외. 조 교대 전 전송 확인 후 기기 세션 종료. 수령 종료는 양쪽 조 모두 만료.

