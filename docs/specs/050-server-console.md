# 050 — 런처와 통일한 서버 관제 앱

상태: 완료
담당: Codex
검토: 생략

## 목표
서버 PC에서 관전 중에도 접속 상태와 대상자를 바로 확인하고 공지·이동·경기 운영을 처리한다. 새 런처와 학생 PC 관리 화면의 로고, 색, 선택 표시를 따른다.

## 범위
- PaintWorld의 `Assets/_Project/Scripts/Server/ServerConsole.cs`, 관제용 UI Toolkit 리소스, `UI/Theme/Tokens.uss`, 운영 문서.
- 씬·프리팹, 클라이언트, 관전 자막, 서버 API·프로세스 정책과 배포본은 변경하지 않는다.

## 재사용할 기존 코드
- ServerObserverCamera, SpectatorDirector/View, ServerMessages, CharacterServerProcess와 각 경기의 서버 명령을 유지한다.

## 설계
- 1600×900 창 기준 왼쪽 상시 상태 표시와 접속자·경기 운영·서버 관리·로그 탭. 오른쪽은 관전, Tab으로 전체 관전. 운영자 입력과 카메라 키를 분리한다.
- 구역 필터와 개인별 관리, 전체 이동 대상 수, 공지 글자 수·최근 내역, 서버·런처 바로가기와 로그 자동 스크롤 제어를 제공한다. 퇴장·일괄 이동·초기화·중지 시 확인한다.
- 기존 0.5초 상태 갱신을 활용한다. 런타임에만 UI를 만들고 서버 권한과 입장·다운 중 이동 제한을 유지한다.

## 완료 조건 및 확인 절차
- [x] Unity MCP 컴파일·오류 확인
- [x] Server Play에서 화면 배치, 탭·입력·관전, 확인창과 목록 갱신 검증
- [x] 운영 문서와 변경 범위 점검

## 구현 및 확인 기록 (2026-12-15)
- `ServerConsole`을 UI Toolkit(`UI/Resources/ServerConsole/` UXML·USS·TSS)으로 다시 만들고 접속자(`ServerConsolePlayers`)·경기 운영(`ServerConsoleMatches`)을 나눴다. `Tokens.uss`에 관제 색을 더했다.
- Codex: Server Play에서 마지막 접속자가 나간 상황을 재현해 공지가 전송되지 않고 초안이 남는 것을 확인. Unity 콘솔 오류 0건.
- Claude: 사용량 소진으로 Codex가 끝낸 뒤 마무리. 커밋 `9d56b23` 이후 코드 변경 없음, Windows 검증 빌드 `Builds/Verify050/`(기존 배포본 `Builds/Server`는 그대로) 성공, 콘솔 오류 0건. 변경 범위는 `Scripts/Server`·관제 UI 리소스·`Tokens.uss`·문서뿐(씬·프리팹 없음).
- Play 중 동적 폰트 `Pretendard-*-SDF.asset`에 커닝 정보가 쌓이는 변경과 빌드 중 `ProjectSettings` preloadedAssets 추가는 부산물이라 커밋하지 않았다. `Title_Fade.mat` 렌더 큐 3000 변경도 4000으로 되돌렸다.
- 남은 일: `Builds/Verify050/서버_관제.bat` 실행 확인(창 배치·탭·확인창, 클라이언트 접속 상태)은 040 최종 빌드 때 함께 한다.
