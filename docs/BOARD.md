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
| 025 공포 미로 (AI 귀신) | Claude | 추가 예정 (2026-12-14), 024가 포털·구역 자리를 남김 |

## 검토 대기 (`구현 완료`)
| 지시서 | 구현 | 메모 |
|---|---|---|
| (없음) | | |

## 최근 완료 (10개 유지)
| 지시서·작업 | 담당 | 날짜 |
|---|---|---|
| 024 장애물 레이스 방(`RaceShift` z +600, 막대·망치·문·꺼지는 발판, `RaceTimer`·`RaceRecords` 기록판·관제 상위 3·초기화) + 구역 일반화(`ZoneKind`, `JE.ToZone`, 관제 구역별 이동), 025 미로 자리(x −22·z 10, `MazeShift`) — 미커밋 | Claude | 2026-12-14 |
| 022 학생 PC 게임(`/download/GameClient_{n}.zip` + `게임_시작.bat` `-characterId n`, `DesktopMenu` 마우스 잠금·Esc 메뉴·힌트) — 미커밋, 학교망 접속은 사용자 | Claude | 2026-12-14 |
| 021 사진 QR(`/photos/{n}`·zip·`/photos/cards` A4 카드, `segno`, 관제 [사진 카드], 광장 안내 문구) — 미커밋, 휴대폰 왕복은 리허설 | Claude | 2026-12-14 |
| 027 광장 거울 5개 한 줄 + 거울마다 캐릭터 패널, 스폰을 정면으로, 목록 4초 캐시 — 미커밋 | Claude | 2026-12-14 |
| 023 물감 라운드(`ArenaMatch`: 카운트다운 5초 → 3분 → 결과 15초, 점수판·HUD·관전 타이머, 관제 자유/라운드·지금 끝내기, 초기화 때 벽·몸 자국도 지움) — 미커밋 | Claude | 2026-12-14 |
| AGENTS.md·CLAUDE.md git 추적 해제(로컬 유지, `.gitignore`), 사람용 `README.md` 추가 | Claude | 2026-12-07 |
| 020 광장 거울 5개 · 기기별 반사 전환 · 관제 대상 선택 | Codex | 2026-12-02 |
| 색칠 앱 장식 서랍 부위별 묶음 + UX/UI 검토 11개 모두 수정(마우스 안내·미리보기 기즈모·비활성 대비·포인트 부족·글자 18px·서랍 높이/부위 칩·빼기 강조·머리글·모드 버튼·붓 크기·장식 아이콘 다시 굽기) — 미커밋 | Claude | 2026-11-29 |
| 026 장식 포인트 예산제(가격 16종·스캔 50·기본 100, 색칠 앱 회색·`포인트 n / 예산`, 서버 `/api/points`·`OverBudget`) + 경기장 적립(100칸 +5, 다운 +10, `PointsReporter`), 관제 [포인트 초기화] — 미커밋 | Claude | 2026-11-29 |
| 019 기본 장식 11개 추가(총 16개, 아이콘 포함), 색칠 앱 빌드 갱신 | Claude | 2026-11-25 |

## 인계 기록 (최신이 위, 20개 넘으면 오래된 것 삭제)

### 2026-12-14 Claude — 024 장애물 레이스 + 구역 일반화
- 한 일: `Scripts/Race/`(RaceObstacle·RaceTimer·RaceRecords), `ZoneKind`·`KindAt`·`HallOf`, `JE.ToZone`(옛 `JE.ToArena` 유지), 관제 구역별 이동·레이스 기록·초기화, `WorldBuilder.BuildRaceRoom/BuildRaceGate/ApplyRaceRoom`(World.unity에 적용·저장), 디버그 순간이동 9번, `TutorialCheckpoint.Rearm`.
- 남은 일: Quest 72fps·멀미 체감, 데스크톱 클라이언트로 완주·장애물 위치 비교, 025 미로(입구 x −22·z 10, `MazeShift`, `ZoneKind.Maze` 자리만), 서버 갱신 zip에 새 게임 서버·WindowsClient, 커밋(021~024·027 모두 미커밋).
- 주의: `WorldBuilder.Portal()`은 x 방향 아치만 된다. 레이스 기록은 서버 메모리뿐. `RaceObstacle` 기준 위치는 Awake(옮긴 뒤) 값.

### 2026-12-14 Claude — 022 학생 PC 게임
- 한 일: 서버 `paintapp_dist.py`에 `GameClientDist`(빌드 `../../PaintWorld/Builds/WindowsClient`, zip 안 `PaintWorldGame/게임_시작.bat` = `-client -serverIp {접속 호스트} -httpPort -characterId n`, `.bat`·`.log`·`_DoNotShip` 제외), `/api/gameclient`·`/download/GameClient_{n}.zip`, `/download` 페이지 게임 영역, 테스트 2개(전체 142 통과). VR 앱: `DesktopMenu`(UI Toolkit `UI/Resources/Desktop/`), `PlayerLocomotion` 마우스 잠금 시선·메뉴 중 입력 막기(총·카메라도), `LocalPlayerChoice` `-characterId`, 타이틀 미리 고르기. zip 받아 실행 → 7번으로 입장 확인.
- 남은 일: (사용자) ASUS UDP 7777 포트포워딩, 학생 PC 1대 학교망 접속, 업데이트 zip에 `PaintWorld/Builds/WindowsClient` 포함. 커밋.
- 주의: 서버 `data/dist_game/`에 약 100 MB 캐시가 생긴다. 메뉴는 게임을 멈추지 않는다.

### 2026-12-14 Claude — 021 사진 QR
- 한 일: `3D_Paninting/Server` `photos.py`(`list_for`·`path_of`(이름 규칙 정규식)·`zip_for`), 새 `photo_pages.py`(휴대폰 페이지·A4 카드·Wi-Fi 이스케이프·카드 주소), `main.py` 라우트 4개(segno는 카드에서만 import → 없으면 그 페이지만 503), `segno` 의존성, 테스트 12개(전체 140 통과). 임시 서버로 업로드→`/photos/7`→파일·zip·카드 200, Edge로 카드 렌더(QR 42 mm, A4 4장). PaintWorld 관제 [사진 카드], 광장 안내 "찍은 사진은 자리의 QR로 휴대폰에 받아요"(씬 반영).
- 남은 일: (사용자) A PC 환경 변수 3개·`uv sync`·카드 인쇄·휴대폰 왕복. 커밋(두 저장소).
- 주의: 3D_Paninting은 지금 `feature/builtin-accessories-019` 브랜치에서 작업함. 카드 Wi-Fi QR은 WPA만.

### 2026-12-14 Claude — 027 광장 거울 한 줄
- 한 일: 빌더 `PlaceMirrorRow`(거울·패널 5쌍), `BuildPhotoSign`(스폰 동쪽 독립 판), 스폰 z 2.7~7.5, 광장 구역 roots를 컴포넌트로 찾음, 거울 유리 0.4~1.6 m. `WorldBuilder.ApplyPlazaMirrorRow()`로 World 씬 광장만 적용(두 번 실행해도 개수 같음). `CharacterSelectPanel` ←→ 한 프레임 한 패널, `CharacterService.LoadList` 4초 캐시. Host Play: 스폰 즉시 가까운 거울(_1) 반사, 가운데 앞으로 가면 가운데로 바뀜, 한 번 넘기면 5패널·거울 같이 바뀜, 목록 요청 20초 4회, 경기장에서 패널 5개 Canvas 꺼짐.
- 남은 일: Quest에서 거울·패널 높이 체감(리허설), Quest·서버 빌드는 최종 배포 때, 커밋(사용자 요청 시).
- 주의: 동·서·남 거울은 없앰. 원본 거울을 다시 만들면 복제본 크기가 안 맞으므로 `ApplyPlazaMirrorRow`가 마을 거울을 다시 복제함. 전체 `WorldBuilder.Build`도 같은 배치로 만든다.

### 2026-12-14 Claude — 023 물감 게임 라운드
- 한 일: `Paint/ArenaMatch.cs`(`PaintTurf`에 붙음, 씬 반영·빌더 추가). 카운트다운 때 `TurfManager.ServerReset` + 아레나·다운한 사람 `ServerRoundStart`, 카운트다운·결과 중 `ServerCanAct`·클라 입력이 `ArenaMatch.CanFire`로 막음, 결과 때 필살기 끊음. `ClearRpc`가 벽·바닥 자국(`PaintArena.ClearWorldSplats`)·몸 물감(`AvatarPaint.ClearAll`)도 지움. 점수판 타이머·결과(1~3위·MVP), VR HUD·데스크톱 화면 위·관전 점수 제목, 삑·호루라기(`PaintSfx` Beep·Whistle), 관제 [자유/라운드 모드]·[지금 끝내기]. 에디터 Host로 대기→카운트다운→진행→결과→다음·자유 모드·자국 지우기 확인, 새 Windows 클라이언트가 진행 중 접속해 남은 시간 받음·라운드 전환 예외 없음.
- 남은 일: 실제 사격 막힘·점수판 결과 화면·소리는 눈·귀로 안 봄. Quest·서버 빌드는 최종 배포 때. 커밋(사용자 요청 시).
- 주의: 에디터·debug 빌드는 라운드 30초(`DebugFlags.Enabled`). World 씬 저장 때 Unity가 순서·Text `m_MaxSize`를 다시 써서 diff가 큼(내용 변경은 `ArenaMatch` 추가뿐). `Builds/WindowsClient`를 이번 코드로 다시 빌드함.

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
