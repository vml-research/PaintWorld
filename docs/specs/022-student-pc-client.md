# 022 — 학생 PC에서 게임 플레이

상태: 완료
<!-- 담당: Claude / Codex / 누구나. 검토: 필요 / 생략 (필요면 구현 완료 → 다른 에이전트가 검토 완료) -->
담당: Claude
검토: 생략

## 목표
VR이 어지러운 학생이 자기 자리 PC(학생 PC 20대)에서 같은 월드에 들어와 계속 논다. 데스크톱 클라이언트는 지금 테스트용이라 조작이 불편하고 배포 방법이 없다.

사용자 결정 (2026-11-25): 학생 PC 20대에서 한다.

## 범위
- 수정할 파일 (PaintWorld):
  - `Assets/_Project/Scripts/Player/PlayerLocomotion.cs` — 데스크톱 마우스 잠금 시선
  - `Assets/_Project/Scripts/Config/AppConfig.cs` — `-characterId` 인수
  - `Assets/_Project/Scripts/Title/TitleMenu.cs` (또는 `LocalPlayerChoice`) — 미리 고른 캐릭터
  - `Assets/Editor/BuildScript.cs` — 클라이언트 bat 정리
  - `docs/server-pc-setup.md`, `AGENTS.md`
- 새로 만들 파일 (PaintWorld): `Assets/_Project/Scripts/Player/DesktopMenu.cs` + `Assets/_Project/UI/Resources/DesktopMenu/` (UXML·USS) — Esc 메뉴와 조작 힌트
- 수정할 파일 (`3D_Paninting/Server`): `paintapp_dist.py` 방식으로 게임 클라이언트 zip 배포, `/download` 페이지 버튼, README
- 건드리면 안 되는 것: VR 입력 경로, 네트워크 프로토콜

## 재사용할 기존 코드
- `Builds/WindowsClient` (`BuildScript` "Build Windows Client"), `-client -serverIp` 인수 (`AppConfig.cs:93-114`)
- `paintapp_dist.py` — PC 번호와 서버 주소를 config에 넣은 zip을 만드는 방식
- `PlayerLocomotion` 데스크톱 모드 (WASD, Space, Q/E), `PhotoCamera`·`PlayerPaintGun` 데스크톱 키
- `NetworkPlayer.MoveRigToSpawnPoint` — "광장으로 돌아가기"
- UI Toolkit 토큰 `Assets/_Project/UI/Theme/Tokens.uss`, 폰트 Pretendard (`SpectatorView` 방식)

## 설계
- **네트워크** (사용자가 직접): ASUS 포트포워딩에 UDP 7777 → `192.168.50.100:7777`을 추가한다. 학생 PC는 `10.50.119.78`로 접속한다. `server-pc-setup.md`에 반영한다.
  - 행사 전 학생 PC 1대로 UDP가 통하는지 먼저 확인한다. 학교망이 막으면 이 지시서는 멈춘다.
- **배포**: `/download` 페이지에 "게임(PC) 받기"를 둔다.
  - `GET /download/GameClient_{n}.zip`: `Builds/WindowsClient` 전체 + `StreamingAssets/config.json`(`serverIp` = 요청 Host의 주소) + `게임_시작.bat`(`-client -characterId {n}`, 창 모드 1600×900)
  - zip은 서버가 처음 요청 때 기본 zip을 만들어 캐시하고, 번호별로 config와 bat만 바꿔 넣는다.
  - 업데이트 zip(`PaintWorldServer_update.zip`)에 `WindowsClient` 빌드를 포함한다.
- **캐릭터 미리 고르기**: `-characterId n` → `LocalPlayerChoice.CharacterId = n`. 타이틀에서 그 캐릭터를 고른 상태로 시작한다. 목록에 없으면 지금처럼 고르게 한다.
- **시선**:
  - 게임 화면을 왼쪽 클릭하면 `Cursor.lockState = Locked`, 마우스 이동 = 시선(감도 0.15°/px)이다. 이때 왼쪽 클릭은 총·카메라에 그대로 쓴다.
  - Esc로 잠금을 풀고 메뉴를 연다.
  - 오른쪽 드래그 시선은 잠금이 아닐 때 유지한다 (테스트용).
- **Esc 메뉴** (UI Toolkit): 조작법 표, "광장으로 돌아가기"(다운 중이 아니면), "계속하기", "종료".
- **조작 힌트**: 화면 아래 한 줄. 구역마다 다르다 (광장: P 카메라, 경기장: 클릭 쏘기·1~6 무기·C 색·G 필살기).
- VR 기기에서는 이 메뉴가 붙지 않는다 (`IsDesktopMode`).

## 완료 조건
- [x] 컴파일 오류 없음, Windows 클라이언트 빌드
- [x] 마우스 잠금 시선·Esc 메뉴·광장으로·종료 동작
- [x] `/download/GameClient_7.zip`을 받아 풀고 실행 → 7번 캐릭터로 입장
- [x] 서버 pytest 통과 (zip 안 config·bat 내용 테스트)
- [ ] 학생 PC 1대에서 학교망으로 실제 접속 (사용자와 함께, 포트포워딩 UDP 7777 뒤)

## 확인 절차
- 에디터 Server Play + 빌드 클라이언트 2개(`-serverIp 127.0.0.1`)
- 로컬 캐릭터 서버 `/download`에서 zip을 받아 다른 폴더에 풀고 실행

## 구현 메모 (2026-12-14, Claude)
- 지시서와 다른 점: 서버 주소는 zip 안 `config.json`을 바꾸지 않고 `게임_시작.bat` 실행 인수(`-serverIp {접속한 호스트} -httpPort {포트}`)로 넘긴다. zip에 같은 이름 파일을 덧붙이면 항목이 둘이 되고, 실행 인수가 config.json보다 우선이라 결과가 같다. `BuildScript` bat 정리는 하지 않음 (zip이 빌드 폴더의 `.bat`·`.log`·`*_DoNotShip`·`RuntimeActionBindings.json`을 뺀다).
- `-characterId`는 `AppConfig`가 아니라 `LocalPlayerChoice` 처음 값으로 읽는다 (World를 바로 열어도 적용).
- 메뉴는 게임을 멈추지 않는다 (멀티플레이). "종료" 확인 창은 없음.
- 확인: 로컬 캐릭터 서버 `/download/GameClient_7.zip`(98 MB, 약 10초) → Windows 압축 풀기(한글 bat 이름 정상) → bat 실행 → 타이틀에 7번 미리 선택 → 시작 → 에디터 Host에 clientId 1 = 캐릭터 7, 화면 클릭 후 마우스 이동으로 시선 회전, 에디터에서 메뉴·광장으로(경기장 → 스폰) 확인.
