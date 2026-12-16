# 작업 현황판

Claude Code·Codex가 함께 보는 현황판. 규칙은 `AGENTS.md` "작업 방식".
작업을 시작할 때 "진행 중"에 쓰고, 끝내면 "최근 완료"로 옮기고 "인계 기록"을 남긴다.

**12/18 2차 행사 남은 일 전체 목록: [`docs/event-1218.md`](event-1218.md)** (지시서 외 현장·배포·리허설 포함)

## 진행 중
| 작업 | 담당 | 시작 | 범위·메모 |
|---|---|---|---|
| 광장 서쪽 아레나·미로 입구 정렬 + 갈림길 · 안내판 글 개조식 | Claude | 2026-12-16 | `WorldBuilder.cs`(서쪽 입구·로비 소품·길·안내판 글)·`WorldLayout.cs`·`DebugTeleports.cs`·`World.unity`(058 끝난 뒤 다시 짓기) |

## 대기
**작업 순서 (2026-12-14 사용자 결정, 025 미로 이번 행사에 포함):** 039 → 025 → 030 · 032 · 035 → 029 → 031 → 033 · 037 → 034 · 036 → 038 → 040. 2026-12-15 사용자 요청으로 PaintWorld 034·036·038을 먼저 완료했다. 033·037은 색칠 앱 협업 변경을 먼저 동기화한 뒤 진행한다.

| 지시서 | 담당 | 메모 |
|---|---|---|
| [033 저장 실패 시 포인트와 인덱스 일관성](specs/033-storage-write-failure.md) | 누구나 | R1 · 저장 실패·재시도 모의 테스트 |
| [037 색칠 앱의 장식 누락 안내](specs/037-paint-upload-warning.md) | 누구나 | R8 · 3D_Paninting 색칠 앱 |
| [040 행사 최종 빌드·배포 묶음 검증과 리허설](specs/040-event-release-check.md) | 누구나 | F1 · 최종 반영 뒤 배포본·현장 확인 구분 |
| [044 Quest 일괄 관리와 무선 배포](specs/044-quest-device-management.md) | 누구나 | 042·043과 독립 · 개발 PC ASUS 망에서 배포(행사장 망과 분리) · USB/무선 중복 제거·선택 설치·실행·종료 |
| [045 내 사진 받기 번호 골라 받기](specs/045-photo-number-select.md) | 누구나 | 041 확장 · 서버 `viewNumber`·`numbers` + 색칠 앱 번호 버튼 줄. 12/18 행사 전, 040 실기 확인에 포함 |

## 검토 대기 (`구현 완료`)
| 지시서 | 구현 | 메모 |
|---|---|---|
| (없음) | | |

## 최근 완료 (10개 유지)
| 지시서·작업 | 담당 | 날짜 |
|---|---|---|
| [058 관제 앱 업데이트 버튼](specs/058-server-update-button.md) | Claude | 2026-12-16 |
| [056 미로 키우기·함정·목표 표시·레이스 삭제](specs/056-maze-traps-merge.md) · [055 전체 화면 통일](specs/055-design-unify.md) · [검증 기록](design/055-056-results.md) | Codex (정리 Claude) | 2026-12-16 |
| [057 런처 승인 줄이기·원격 주소 변경](specs/057-launcher-simplify-remote-server.md) | Claude | 2026-12-16 |
| 배포 검토·[절차 문서](release.md) | Claude | 2026-12-16 |
| [055·056 설계 검토](design/055-056-review.md) · 300시드 비교와 [목표 표시 시안](design/055-056-preview.html) | Codex | 2026-12-16 |
| [054 미로 협동·귀신](specs/054-maze-coop-horror.md) 판마다 새 지도·물감 병 협동·귀신 3종·무서움 줄이기 | Claude | 2026-12-16 |
| [053a 아레나 순위·물감 폭풍·칭호](specs/053-arena-more-fun.md) 관찰·기획 + 구현 | Claude | 2026-12-16 |
| [052c 레이스 새 장애물·코인·관전](specs/052-race-party-rounds.md) 술통·닭·진흙 길 | Claude | 2026-12-16 |
| [052b 레이스 파티 3라운드 판](specs/052-race-party-rounds.md) 버티기·결승·왕관 | Claude | 2026-12-16 |
| [052a 레이스 동시 출발 라운드](specs/052-race-party-rounds.md) 기획 안 A + 1라운드 구현 | Claude | 2026-12-16 |

## 인계 기록 (최신이 위, 20개 넘으면 오래된 것 삭제)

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

### 2026-12-15 Claude — 051 디자인 기반
- 한 일: `Tokens.uss` 색 묶음을 런처 색 하나로 합치고 USS 3종을 따라가게 했다. uGUI·OnGUI용 `Scripts/UI/UiPalette.cs`와 같은 값인지 보는 EditMode `UiPaletteTests`(2/2 통과), `docs/design/ui-guide.md`(결정: VR 판 = 혼합, 글꼴 = 웹만 Pretendard), 개인 스킬 `game-ui/references/vr.md`를 만들었다. 관제·관전·데스크톱 메뉴 전후 캡처 비교 완료([기록](specs/051-design-foundation.md)).
- 남은 일: VR 판 실제 모양·웹 글꼴은 055에서. 관전 강조색 `#70ccff`는 040·055에서 프로젝터 실물로 확인한다.
- 주의: 색을 바꿀 때는 `Tokens.uss`와 `UiPalette.cs`를 함께 고친다(한쪽만 고치면 테스트 실패). `Library/Captures051/`에 캡처가 있다(git 무시). Play 뒤 바뀐 `Pretendard-*-SDF.asset`을 에디터가 켜진 채 `git checkout`하면 UI Toolkit 글자 그리기가 깨진다(`MeshGenerator.DrawText` NullReferenceException, 에디터 재시작으로 복구). 글꼴은 에디터를 닫고 되돌린다.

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
