# 040 — 행사 최종 빌드·배포 묶음 검증과 리허설

상태: 종료 (2026-12-18 행사 진행. 아래 미체크 항목은 결과를 기록하지 않은 채 닫음)
담당: Claude
검토: 생략

## 목표
[028 검토 보고서](../reviews/028-codex-review.md) · F1

12월 18일 행사에 사용할 APK와 Windows 앱, 서버 코드를 같은 검증본으로 맞춘다. 기존 11월 20일자 업데이트 ZIP과 구분하고 A PC의 학생 데이터와 설정을 보존한다.

## 범위
- 선행 — 029~039의 반영 결과와 025의 이번 행사 포함 여부를 확인한다. 작업 도중 소스가 바뀌면 영향받는 빌드와 검증만 다시 한다.
- 산출물 — PaintWorld `Builds/Quest/app.apk`, `Builds/Server/`, `Builds/WindowsClient/`, `Builds/Dist/PaintWorldServer_update.zip`, `3D_Paninting/Builds/PaintApp/`.
- 기록 — `docs/event-1218.md`에 실제 검증 결과와 미확인 사항을 구분한다. 필요시 `docs/server-pc-setup.md`의 갱신 절차를 맞춘다.
- 코드·씬 재생성, 개발 데이터 복사, A PC 덮어쓰기·외부 전송, 실기기 설치와 실제 카드 인쇄는 묶음 제작에 포함하지 않는다. 현장 작업은 사용자와 진행하고 미실시 항목은 남긴다.

## 재사용할 기존 코드
- `Assets/Editor/BuildScript.cs`, `BuildServerIp.cs`, `QuestDeviceWindow.cs`, `tools/deploy.ps1`과 색칠 앱의 `Tools/Build/Paint App (Windows)`를 이용한다.
- `3D_Paninting/Server/main.py`의 `DEFAULT_PAINTAPP_DIR`·`DEFAULT_GAMECLIENT_DIR`, `paintapp_dist.py`, [서버 이전 절차](../server-pc-setup.md)와 [행사 목록](../event-1218.md)을 기준으로 한다.

## 설계
- 릴리스 서명 준비, 빌드 PC 주소 자동 적용 여부, APK 안의 설정과 기기 우선 설정, 디버그 비활성, Title→World 순서를 확인한다. 서명 키나 Wi-Fi 설정을 로그에 출력하지 않는다. 두 프로젝트의 빌드 대상·소스 기준과 산출물 시간·해시를 기록한다.
- 임시 배포 폴더에 `PaintWorldServer/GameServer/`로 Windows 서버를 넣는다. 같은 최상위 폴더 아래 `3D_Paninting/Server/`의 코드·정적 파일·의존성 정의와 잠금 파일, `3D_Paninting/Contract/item_ids.json`, `3D_Paninting/Builds/PaintApp/`, `PaintWorld/Builds/WindowsClient/`를 넣는다. APK는 별도 설치용이다.
- 개발 `data/`, 발급 정보·사진·로그·백업·가상환경·서명 파일·실제 비밀값을 제외한다. 기존 배포본은 보관하고 별도 경로에서 압축을 풀어 점검한 뒤 최종 업데이트 ZIP으로 확정한다. A PC용은 전체 설치 ZIP과 혼동하지 않게 한다.
- 새로 푼 묶음에서 게임 서버 실행 파일·관제 배치 파일, `points.py`, `photo_pages.py`, 031에서 모듈을 분리한 경우 해당 파일, `segno`, 장식 16개·기본 100·스캔 50, 양쪽 학생 앱 실행 파일과 런타임 파일을 검사한다. 기존 A PC 데이터와 분리한 임시 저장소로 시험한다.

## 완료 조건
- [ ] 두 프로젝트의 컴파일 오류가 없고 서버 전체 테스트와 대상별 빌드가 성공한다. ZIP 내부의 포함·제외 검사와 두 다운로드·실행 검증이 기록된다.
- [ ] 실제 장비로 확인한 결과와 남은 리허설 항목을 분리한다. 미확인인 경우 행사 배포 완료로 표시하지 않는다.

## 확인 절차
1. 각 Unity 프로젝트를 차례로 `refresh_unity` → `read_console`(Error) 확인하고 서버에서 `uv run pytest`를 실행한다. 최종 빌드 후 ZIP을 새 폴더에 풀어 파일 구성과 새 설정을 검증한다.
2. 임시 서버에서 `PaintApp_7.zip`, `GameClient_7.zip`을 받아 압축 해제한다. 7번으로 새 장식을 전송하고 게임에서 번호·이름·장식·포인트, 관제 이동, 라운드·레이스를 확인한다. 025 포함 시 두 기록판의 독립성도 검증한다.
3. 현장에서는 A PC의 기존 설정과 데이터 보존을 확인하고 인터넷 연결 중 서버 폴더에서 `uv sync`를 마친다. 학교망 학생 PC 1대에서 HTTP 다운로드와 UDP 게임 접속을 따로 확인한다. UDP가 막히면 PC 색칠과 Quest 체험으로 진행한다.
4. 학교망에서 학생 PC 20대의 색칠 앱 등록과 관제 일괄 승인을 확인한다. 촬영 중지 전 [내 사진 받기]에서 오전 7·8번과 오후 7번의 화면 QR을 이용해 재전송·조 전환·재시작 후 휴대폰 두 종류에서 개별 및 ZIP 수령을 확인한다. 앱을 종료하면 메모리에 남은 사진이 사라진다. 조 교체나 앱 종료 전에 기기별로 손 카메라를 꺼내 전송 대기가 없음을 확인하고 세션을 종료한다. 대기 중이면 앱을 켜 둔 채 서버 연결을 복구하고 재전송을 기다린다.
5. Quest 두 대 이상에서 거울 양안·회전 의자·시점 복귀·레이스 경고와 페이드, 035의 72fps 측정을 확인한다. 목표 10~20명으로 중간 접속과 관제 복구를 확인한다. 장비 수와 측정하지 못한 조건을 기록한다.
6. 035 실기 측정은 같은 Quest·빌드·그래픽 설정에서 진행한다. 기종, 인원, 측정 시간을 남기고 광장 대기 / 경기장 동시 플레이 중 광장 / 레이스 입장 / 경기장 중간 접속을 구분해 CPU·GPU 프레임 시간(ms), `Physics.SyncTransforms`, `BakeMesh`, 물감 그리기 비용을 기록한다. 72fps 기준(약 13.9ms)과 비교하고 측정할 수 없는 항목은 사유를 남긴다. 레이스 재진입 직후 충돌·경고 떨림·페이드 복귀를 실기에서 확인한다. 병목이 확인돼 최적화하면 같은 조건에서 전후 수치 및 관전·충돌 회귀를 확인한다.

## 031·041 사진 수령 인계 (2026-12-14)
- 임시 카드 Chrome A4 출력은 오전·오후 각각 5쪽. Unity에서 오전 7번 지연분과 오후 7번이 각 카드의 원본·ZIP에 한 장씩 저장됨.
- [ ] 학생 PC 화면 QR 스캔 결과(종이 카드 사용 시 인쇄본도 확인) — 미측정. 조·번호 가독성과 두 QR을 확인한다.
- [ ] 아이폰·안드로이드 수령 결과 — 미측정. 원본·ZIP, 다른 조·번호 분리, 재시작 후 재사용과 수령 종료 후 거부를 기록한다.

## 진행 기록 (2026-12-16 Claude) — 묶음 제작 완료, 현장 확인 남음
- 동결: 두 저장소 커밋(PaintWorld `6d84846`, 3D_Paninting `e1d8d11`), 빌드 IP 자동 적용 꺼짐, 씬 Title(0)·World(1), StreamingAssets config `192.168.50.100`·debug 없음. PaintWorld EditMode 38/38·콘솔 Error 0, 3D_Paninting EditMode 112/112, 서버 pytest 182/182.
- 빌드: 게임 서버 17:30, Windows 클라이언트 17:34, 색칠 앱 17:37, Quest APK 17:41(릴리스 키 인증서 일치, APK config 확인). 런처는 16:30 빌드(057 이후 런처 코드 변경 없음)를 그대로 넣음.
- 업데이트 zip `PaintWorldServer_update_20261216-1742.zip`: 새 폴더에 풀어 포함·제외 검사 통과. 푼 서버(8091, 빈 data)에서 `PaintApp_7.zip`·`GameClient_7.zip` 받기·풀기, 샘플 캐릭터 업로드 후 푼 게임 서버(헤드리스) + 7번 게임으로 타이틀(목록 7~10) → 시작 → 접속·월드 입장·거울에 7번 장식 표시, 서버·클라이언트 예외 0.
- zip의 `+`: PaintWorld는 Play·빌드 때 바뀐 `Pretendard-*-SDF.asset`(커밋 금지, 에디터를 닫고 되돌림)과 현황판, 3D_Paninting은 빌드가 넣은 `ProjectSettings.asset` `preloadedAssets`(Input System, event-1218 §2 결정 대기). 코드 변경 아님.
- 주의: Meta XR SDK Immersive Debugger(DevAgent)가 모든 빌드에 개발 PC 주소 `192.168.50.31`과 Meta 원격 에이전트 토큰을 넣는다(`DevAgentBuildProcessor`, SDK 기본 동작, 이전 빌드도 같음). 개발 PC의 그 서버(포트 48735)는 꺼져 있고 자동 시작도 꺼짐 → 행사 중 Meta "AI Agent Bridge"를 켜지 않는다.
- 남은 것(미확인, 배포 완료 아님): A PC 반영·`uv sync`·런처 publish, Quest 설치, 학생 PC 다운로드·학교망 UDP, 관제 이동·라운드, 사진 QR 휴대폰 수령(037·045 실기 포함), Quest 여러 대 72fps.

## 진행 기록 (2026-12-17 Claude) — 059 포함 다시 빌드
- 059(미리보기 사진·로고)를 커밋(PaintWorld `8e4e0b6`, 3D_Paninting `b03d299`)한 뒤 게임 서버·Windows 클라이언트·Quest APK(13:41, 릴리스 키)·색칠 앱을 다시 빌드하고 `Builds/Dist/PaintWorldServer_update_20261217-1347.zip`(`-NoSend`)을 만들었다. 런처는 바뀌지 않아 기존 빌드를 넣었다.
- 확인: zip 필수·금지 파일, 임시 서버 8091에서 `PaintApp_7.zip`·`GameClient_7.zip` 받기, 사진 붙은 업로드 → `preview` 200, 푼 게임 서버 + 클라이언트 7로 타이틀 로고·목록 사진 → 월드 접속·광장 패널 사진·거울, 예외 0.
- 12-16 17:41 APK·17:42 zip은 059 이전이라 쓰지 않는다. 남은 것은 그대로(A PC 반영, Quest 설치, 학생 PC 게임 다시 받기, 리허설).

