# 018 — 관전 화면(자동 관전) + 경기장으로 모으기

상태: 완료
<!-- 담당: Claude / Codex / 누구나. 검토: 필요 / 생략 (필요면 구현 완료 → 다른 에이전트가 검토 완료) -->
담당: Claude
검토: 생략

## 목표
Quest는 10대인데 참가자는 더 많아서 돌아가며 체험한다. 기다리는 학생이 심심하지 않게 **서버 PC 화면을 프로젝터로 띄워 관전**하게 한다. 학생 PC와 Quest는 다른 네트워크라 미러링은 쓸 수 없다.
서버 관제 앱(017)에서 `Tab`으로 패널을 숨기면 그 화면이 관전 화면이 된다. 카메라는 플레이어를 자동으로 돌아가며 비추고(경기장만 / 광장만 / 전체), 그 위에 UI Toolkit으로 만든 관전 자막을 띄운다. 운영자는 플레이어를 한 명씩 또는 모두 경기장으로 모을 수 있다.

사용자 결정 (2026-11-20):
- 서버 PC 모니터는 1대이고 프로젝터는 같은 화면을 복제한다. 두 번째 모니터 출력은 하지 않는다. 운영할 때는 패널을 띄우고, 관전할 때는 `Tab`으로 숨긴다.
- 자동 관전은 경기장에 있는 플레이어와 광장에 있는 플레이어를 나눠서 볼 수 있고, 둘 다 보는 모드도 있다.
- 관전 화면 UI는 **UI Toolkit**(UXML + USS)으로 만든다. 사용자가 UI 작업은 UI Toolkit을 선호한다. 기존 관제 패널(OnGUI)은 그대로 둔다.
- 운영자가 플레이어를 경기장으로 모으는 기능을 추가한다.
- 서버 관제 창에서 캐릭터가 실제로 렌더링되는지 확인한다.

## 범위
- 수정할 파일:
  - `Assets/_Project/Scripts/Server/ServerConsole.cs` — 패널에 "관전" 구역(모드 버튼·다음 사람·모두 경기장으로), 접속자 행에 `[경기장으로]`, 키 `O`·`N`, 관전 화면이 켜지면 "Tab: 관제 패널 보이기" 안내를 숨김
  - `Assets/_Project/Scripts/Server/ServerObserverCamera.cs` — 자동 관전용 방송 카메라 따라가기(뒤에서, 벽 피하기), 빈 화면용 천천히 도는 전경, 직접 조작하면 알림(`ManualInput` 이벤트)
  - `Assets/_Project/Scripts/Server/ServerMessages.cs` — `JE.ToArena` 메시지, `SendToArena(clientId)`
  - `Assets/_Project/Scripts/Network/NetworkPlayer.cs` — `MoveRigToArena()` (`MoveRigToSpawnPoint`와 같은 자리)
  - 물감 그리기 RPC의 `IsClient` 조건 (`Paint/TurfManager.cs`, `Paint/PlayerPaintGun.cs`, `Paint/PlayerPaintGun.Special.cs`, 필요하면 `Paint/InkPackSpawner.cs`·`Paint/PaintPlayerState.cs`) — 화면 있는 서버도 그리게
  - `AGENTS.md` — 관전 화면·경기장으로 모으기·`Assets/_Project/UI/` 폴더
- 새로 만들 파일:
  - `Assets/_Project/Scripts/Server/SpectatorDirector.cs` — 자동 관전: 누구를 언제 비출지
  - `Assets/_Project/Scripts/Server/SpectatorView.cs` — UI Toolkit 관전 자막 (UIDocument 뷰)
  - `Assets/_Project/Scripts/Network/NetworkVisuals.cs` — `Renders(NetworkBehaviour)` 판단 하나 (아래)
  - `Assets/_Project/UI/Theme/Tokens.uss`, `Assets/_Project/UI/Theme/Spectator.tss`
  - `Assets/_Project/UI/Resources/Spectator/Spectator.uxml`, `Spectator.uss`, `SpectatorPanelSettings.asset` (관제 오브젝트는 실행 중에 만들어져 씬 참조가 없으므로 `Resources.Load`)
  - `Assets/_Project/UI/Fonts/Pretendard-Regular.otf`·`Pretendard-SemiBold.otf`·`Pretendard-LICENSE.txt`(3D_Paninting에서 복사, OFL) + TextCore Font Asset(Dynamic)
- 건드리면 안 되는 것: 씬(`World.unity`·`Title.unity`)·프리팹, `WorldBuilder`, 공유 패키지, Quest 쪽 동작(클라이언트 판단·VR UI), 서버 판정 로직(맞음·칠하기·점수 계산), 헤드리스 서버(`graphicsDeviceType == Null`) 동작.

## 재사용할 기존 코드
- `ServerConsole` — `_rows`(접속자·구역·HP), `Confirm(...)` 확인 창, `_visible`(Tab), `Scale`
- `ServerObserverCamera.Follow/GoToPreset/GoToOverview`, `BlockedArea`/`KeyboardBlocked`
- `WorldZones.Instance.ZoneAt(pos)` — 0 광장(경기장 방 밖 전부: 마을·공원·전시관 포함), 1 경기장 방
- `PaintArena.Instance.Contains(pos)` — 경기장 안(로비·관전석 제외)
- `PaintPlayerState` — `Hp`, `IsDown`, `ColorIndex`, `Downs`, 정적 이벤트 `Downed(attacker, victim, weapon)`(Everyone RPC라 서버에서도 불림)
- `TurfManager.Instance.Percent(color)`, `PaintPalette.Colors/Names`
- `NetworkPlayer.DisplayName`, `CharacterId`, `Feet`
- `ZonePortal.Travel` — 페이드(`WorldZones.FadeTo`) → `PlayerLocomotion.TeleportTo` → `SetRespawnPoint` → `WorldZones.Refresh` 순서를 경기장으로 모으기에서 그대로 따른다
- `WorldLayout.ArenaHallPoint`, `ArenaHallYaw`

## 설계

### 0. 붙이는 곳
`ServerConsole`이 관제를 켤 때(관찰 카메라를 만드는 곳) 같은 오브젝트에 `SpectatorDirector`를 붙이고, 자식 오브젝트에 `UIDocument`(`Resources/Spectator/SpectatorPanelSettings` + `Spectator.uxml`) + `SpectatorView`를 만든다. 헤드리스·클라이언트에서는 만들지 않는다. 머리 방향은 `NetworkPlayer.Head`.

### 1. 화면 상태
| 상태 | 화면 | 누가 보나 |
|---|---|---|
| 운영 (패널 보임) | 왼쪽 OnGUI 패널 + 3D. 관전 자막 숨김 | 운영자 (프로젝터에도 그대로 나감) |
| 관전 (Tab으로 패널 숨김) | 3D + UI Toolkit 관전 자막. 운영 정보(IP·로그·버튼·Tab 안내) 없음 | 기다리는 학생 |

- 관전 상태에서 운영 정보가 보이면 실패다(반대 목표). Tab 안내 문구는 숨긴 뒤 3초만 작게 보이고 사라진다.
- 자동 관전이 꺼진 채 Tab으로 숨겨도 관전 자막은 나온다(그때는 보고 있는 사람 카드만, 따라가는 사람이 없으면 카드 없음).

### 2. 관전 자막 레이아웃 (UI Toolkit, 기준 1920×1080, Scale With Screen Size, match 0.5)
프로젝터를 멀리서 보므로 글자를 키운다: caption 24 / body 32 / title 44 / display 64 (px, 1080 기준).

```
┌──────────────────────────────────────────────────────────────────┐
│ ● 경기장 관전                                    민수 ▶ 지우  슈터 │ ← 모드 칩(왼쪽 위) / 킬 알림(오른쪽 위, 최대 3줄, 4초)
│                                                                  │
│                          (3D 화면, 가운데 비움)                     │
│                                                                  │
│ ▌ 7번 민수                                  경기장 점수            │
│ ▌ ■ 빨강 · HP ████████░░ · 다운시킨 수 3      ■ 빨강 32%  민수     │ ← 사람 카드(왼쪽 아래) / 점수판(오른쪽 아래)
│ ▌ 경기장                                    ■ 파랑 21%  지우·하늘  │
│ ▔▔▔▔▔▔▔▔▔▔▔▔▔ (다음 사람까지 남은 시간, 얇은 띠)  ■ 노랑  9%  서준     │
└──────────────────────────────────────────────────────────────────┘
```
- 정보 계층: 1층 = 3D 화면(가운데 비움) / 2층 = 사람 카드(지금 누구를 보나) / 3층 = 점수판·킬 알림.
- 사람 카드: 왼쪽 띠 = 그 사람 물감 색(경기장 밖이면 흰색). 줄 1 "{캐릭터 번호}번 {별명}"(title), 줄 2는 경기장 안이면 "■ 색 이름 · HP 막대 · 다운시킨 수 N", 다운이면 "다운 — 곧 부활"(warning 색), 경기장 밖이면 줄 없음. 줄 3 = 구역("광장"/"경기장 로비"/"경기장"). 색은 항상 색 이름 글자와 함께(색만으로 구분하지 않음).
- 점수판: 경기장 모드이거나 지금 보는 사람이 경기장 방에 있을 때만. 칠한 % 큰 순서 상위 5색, % 숫자 오른쪽 정렬(고정폭). 아무도 안 칠했으면 숨김.
- 모드 칩: "● 경기장 관전" / "● 광장 관전" / "● 전체 관전". 자동 관전이 꺼져 있으면 칩 없음.
- 빈 화면: 모드 대상이 0명이면 가운데 아래 한 줄 "경기장에 아무도 없어요"(광장: "광장에 아무도 없어요", 전체: "아직 들어온 사람이 없어요") + 카메라는 그 구역 전경을 천천히 돈다.
- 판 배경: `surface` 반투명(대략 rgba(12,14,18,0.72)) + 둥근 모서리 12px, 글자 그림자로 밝은 하늘 위에서도 4.5:1 이상.
- 움직임: 사람이 바뀌면 카드가 아래에서 올라오며 나타남(opacity·translate, 0.2s). 킬 알림은 오른쪽에서 들어옴(0.2s), 사라질 때 opacity 0.35s. 남은 시간 띠는 `scale` x로만 줄임(width 애니메이션 금지).
- 토큰은 `Tokens.uss` 한 곳(색 `bg/surface/text/text-muted/accent/positive/warning/danger`, 글자 크기, 간격 4의 배수, 시간 fast/normal/slow). 클래스는 BEM(`spectator__card--down` 등). C#에서 색·크기를 직접 넣지 않는다. 예외: 플레이어 물감 색은 데이터라 `style.backgroundColor`로 넣는다.
- 모든 요소 `picking-mode="Ignore"`(마우스를 막지 않음 — 관찰 카메라 드래그가 그대로 동작).
- 갱신: 사람 바뀜·HP/다운 변화·킬·점수(0.5초마다 바뀐 경우만)에서만 글자를 바꾼다. 매 프레임 바인딩하지 않는다.
- 한글: Pretendard Font Asset(Dynamic)을 `Tokens.uss`의 `-unity-font-definition`으로 지정.

### 3. 자동 관전 (`SpectatorDirector`)
- 모드: `Off / Arena / Plaza / All`. 대상 = 발(`Feet`)이 있는 플레이어 중
  - Arena: `ZoneAt(feet) == 1` (경기장 방 = 로비·관전석·경기장)
  - Plaza: `ZoneAt(feet) == 0`
  - All: 전부
- 한 사람을 **8초** 보고 다음 사람으로 넘어간다(`Dwell = 8f`). 다음 사람 고르기:
  1. 최근 5초 안에 "볼거리"가 있었던 사람 먼저 — 맞음(HP 줄어듦), 다운시킴, 다운됨. 서버가 0.25초마다 `Hp`를 보고, `Downed` 이벤트를 받아 기록한다.
  2. 같으면 경기장 안(`PaintArena.Contains`) 사람 먼저 (All 모드에서 경기장이 우선)
  3. 같으면 가장 오래 안 본 사람
  - 지금 보던 사람은 다른 후보가 없을 때만 다시 고른다.
- 끼어들기: 대상 안에서 누가 다운시키면, 지금 사람을 3초 이상 봤을 때 바로 **다운시킨 사람**으로 바꾸고 그 사람을 8초 본다.
- 지금 보는 사람이 다운되면 2초 뒤 다음 사람(관전석으로 순간이동하는 장면을 오래 비추지 않음). 연결이 끊기면 바로 다음 사람.
- 대상 0명: 그 구역 전경을 천천히 돈다(경기장 = 경기장 중심 위, 광장 = `GoToOverview` 자리). 대상이 생기면 바로 그 사람.
- 직접 조작(오른쪽 드래그·WASD·Q/E·숫자 키·`[보기]`)을 하면 자동 관전을 끈다(모드 `Off`). 다시 켜려면 `O`나 패널 버튼.
- 키(패널이 숨어 있어도 동작, 입력창 포커스 중엔 무시): `O` = 모드 순환(끔 → 경기장 → 광장 → 전체 → 끔), `N` = 바로 다음 사람.
- 서버에서만 돈다. 네트워크 추가 없음.

### 4. 방송 카메라 (`ServerObserverCamera`)
- 자동 관전 따라가기: 그 사람 몸이 바라보는 방향(머리 yaw, 1초 정도로 부드럽게) 뒤 4 m·위 2.5 m에서 가슴(발 + 1.2 m)을 본다. 대상에서 카메라 쪽으로 SphereCast(반지름 0.3, 기본 레이어)해서 벽에 막히면 그 앞까지 당긴다.
- 사람이 바뀌면 끊어서 바로 옮긴다(560 m 떨어진 경기장 방 사이를 날아가지 않게). 같은 사람 안에서는 부드럽게.
- 기존 `[보기]`(수동 따라가기)는 지금처럼 방향 고정 그대로.
- 전경 돌기: 중심에서 반지름 25 m, 높이 14 m, 한 바퀴 90초.

### 5. 경기장으로 모으기
- `ServerMessages.ToArena = "JE.ToArena"`, `SendToArena(ulong clientId)` — `SendToPlaza`와 같은 모양.
- 클라이언트 처리: `NetworkPlayer.Local.MoveRigToArena()` → `ZonePortal.Travel`과 같은 순서(페이드 0.25초 → `TeleportTo(ArenaHallPoint, ArenaHallYaw)` → `SetRespawnPoint(같은 곳)` → `WorldZones.Refresh` → 페이드 인) + `AnnouncementDisplay.Show("운영자가 경기장으로 옮겨 줬어요", 3f)`. 다운 중이면 무시.
- 이미 경기장 방에 있는 사람(서버가 `ZoneAt(feet) == 1`로 판단)은 보내지 않는다.
- 패널:
  - 접속자 행에 `[경기장으로]` (경기장 방에 있으면 회색).
  - "관전" 구역에 `[모두 경기장으로]` → 확인 창 "광장에 있는 N명을 경기장 로비로 옮길까요?" (왼쪽 취소 / 오른쪽 "옮기기").
- 돌아갈 때는 지금처럼 로비 동쪽 포털 → 광장 입구(`HubGatePoint`).

### 6. 서버 화면에서 물감 보이기 (`NetworkVisuals`)
```csharp
public static class NetworkVisuals
{
    /// <summary>이 기기가 화면에 그려야 하나: 클라이언트, 또는 화면 있는 서버(관제 앱).</summary>
    public static bool Renders(NetworkBehaviour b) =>
        b.IsClient || (b.IsServer && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null);
}
```
- 물감 **그리기만** 하는 곳의 `IsClient`를 `NetworkVisuals.Renders(this)`로 바꾼다: `TurfManager.ImpactRpc`(+ 같은 모양의 다시 보내기 RPC), `PlayerPaintGun`의 공(`ShotRpc`)·빔·폭탄·휘두르기·`HitRpc` 몸 물감, 다른 사람 손의 총 모양(`PlayerPaintGun` 221행 부근), 필살기 연출(`PlayerPaintGun.Special`), 필요하면 잉크팩 모양.
- 판정·칸 색 갱신(`ApplyCells`의 `!IsServer` 등), 입력·소유자 로직의 `IsClient`는 바꾸지 않는다. 하나씩 읽고 "그리기만 하나"를 확인한 뒤 바꾼다.
- 데미지 숫자(`PaintDamageNumbers`)는 쏜 기기 전용이라 서버에선 안 보여도 된다.

### 7. 서버 화면 캐릭터 렌더링 확인
017에서 `NetworkPlayer.OnNetworkSpawn`이 화면 있는 서버도 캐릭터를 받게 바꿨지만 실제로 본 적이 없다. 확인할 것: 캐릭터 텍스처, 기본 장식, 스캔(GLB) 장식, 이름, 전시관 받침대(`CharacterGallery`, 관찰 카메라가 30 m 안일 때), 버전이 올랐을 때 다시 입히기. 안 되면 원인을 이번 범위에서 고친다.

## 완료 조건
- [ ] 컴파일 오류 없음 (`refresh_unity` → `read_console` Error 0)
- [ ] 관제 화면에서 Tab → 관전 자막만 보이고 IP·로그·버튼이 하나도 안 보임
- [ ] `O`로 경기장/광장/전체 모드가 바뀌고, 각 모드가 그 구역 사람만 8초씩 돌아가며 비춤
- [ ] 다운이 나면 3초 규칙에 맞게 다운시킨 사람으로 바뀜
- [ ] 대상 0명이면 "…아무도 없어요" + 전경 돌기, 사람이 들어오면 바로 그 사람
- [ ] 직접 조작하면 자동 관전이 꺼짐
- [ ] `[경기장으로]`·`[모두 경기장으로]`(확인 창)로 클라이언트가 로비 홀로 옮겨지고, 공지가 뜨고, 로비 포털로 광장에 돌아갈 수 있음
- [ ] 서버 화면에서 경기장 바닥 물감·공·몸 물감·다른 사람 총이 보임, 헤드리스 서버(`-batchmode -nographics`)는 오류·경고 없이 그대로
- [ ] 서버 화면에서 캐릭터 텍스처·장식·스캔 장식·전시관이 보임
- [ ] 16:9 1920×1080과 1600×900(관제 bat 기본 창), 4:3에서 자막이 안 깨짐

## 확인 절차
- 에디터: Server Control 창 "게임 서버로 Play"(Server 역할) + Windows 클라이언트 빌드 2개(`클라이언트_이PC서버.bat`)로 접속, 캐릭터 1·3번 선택. 한 클라이언트는 경기장, 하나는 광장.
- 관제 화면에서 위 완료 조건을 차례로 확인하고 Game 뷰 캡처를 남긴다.
- Windows 서버 빌드(`Tools/Build/Build Server (Windows)`)를 `서버_관제.bat`으로 한 번 실행해 UI Toolkit 자막·한글 폰트가 빌드에서도 나오는지 확인(Resources 누락 확인).
- 헤드리스 확인: 서버 빌드를 `-batchmode -nographics -server`로 실행, 클라이언트 1개 접속 후 경기장에서 쏘기 → `server.log`에 예외 없음.

## 남은 판단 (구현자 몫)
- 볼거리 점수의 세부 가중치, 전경 돌기 위치·속도, 카메라 거리는 실제 화면을 보고 조정해도 된다(조정하면 이 문서에 적는다).
- 킬 알림 문구의 무기 이름은 `PaintWeapons.Get(type).Name`("슈터" 등)을 쓴다.

## 구현 기록 (2026-11-20 Claude)
- 한 일: `SpectatorDirector`(자동 관전)·`SpectatorView`(UI Toolkit 자막)·`NetworkVisuals`, `ServerObserverCamera.Broadcast/Orbit/ManualInput`, `ServerConsole` "관전" 구역·행 `[경기장]`·`[모두 경기장으로 (N명)]`, `ServerMessages.SendToArena`·`JE.ToArena`, `NetworkPlayer.MoveRigToArena`, 물감 그리기 `IsClient` 11곳 → `NetworkVisuals.Renders(this)`(`TurfManager` 3, `PlayerPaintGun` 6, `Special` 1, `PaintPlayerState` 이름표 1). UI 에셋 `Assets/_Project/UI/`(Tokens.uss, Spectator.tss, Resources/Spectator/{uxml,uss,PanelSettings}, Pretendard Regular·SemiBold + Dynamic Font Asset).
- 지시서와 다르게 한 점:
  - 확인 창 버튼은 기존 `ServerConsole.Confirm`("예" 왼쪽 / "아니요" 오른쪽)을 그대로 썼다. 다른 확인 창과 순서를 맞추려고.
  - 폰트 경로는 USS 변수(`var()`)로 넘기면 적용되지 않아 `Tokens.uss`·`Spectator.uss`에 `url()`로 직접 썼다. Font Asset 파일 이름은 공백 없이 `Pretendard-*-SDF.asset`.
  - UXML을 감싸는 `TemplateContainer`가 높이 0이라 `SpectatorView`가 `spectator-host` 클래스(flex-grow 1)를 붙인다.
  - 경기장으로 모으면 한 점에 겹쳐서, 번호대로 0.9 m 간격(옆 7칸 × 뒤 3줄, 로비 z ±5·광장 포털 x −16 안쪽)으로 벌린다.
  - 접속자 표 이름 칸 190 → 165, 패널 폭 560 → 600 (버튼 하나 추가).
  - (017부터 있던 버그) 빌드에서 `Tab`을 누르면 IMGUI가 공지 입력창으로 포커스를 옮기고 그 뒤 `O`·`N`이 입력창에 들어갔다 → `Tab`은 `ServerConsole.OnGUI`(`HandlePanelKeys`)에서 가로채 패널을 토글하고 입력 포커스를 비운다. `Esc` = 입력창에서 빠져나오기.
- 확인한 것 (에디터 Server Play + Windows 클라이언트 2개, 캐릭터 7·8): 서버 화면 캐릭터 텍스처·기본 장식·스캔 장식(`scan_73777767` 다운로드), 관전 자막(모드 칩·사람 카드·남은 시간 띠·경기장 점수·킬 알림·한글 폰트), 전체/경기장 모드, `JE.ToArena`로 두 클라이언트가 경기장 방(구역 1)으로 이동, 서버 화면 바닥 물감·다운 물감 터짐·이름표·잉크팩, 3초 미만이면 안 끼어들고 넘으면 다운시킨 사람으로 끼어듦. 콘솔 오류 없음.
- 추가 요청(2026-11-20): 별명이 겹칠 수 있어 관전 자막의 이름 옆에 접속 번호(관제 패널 id)를 붙였다 — 카드 "7번 민수 #1"(번호는 흐린 글자), 점수판·킬 알림 "민수 #1", 패널 "보는 중: 민수 (id 1)". 에디터에서 확인.
- 빌드 확인: Windows 클라이언트·서버 빌드 성공. 빌드된 관제 앱(1600×900 창)에서 `Tab` → 관전 화면, `O` → "경기장 관전" + "경기장에 아무도 없어요" + 경기장 전경 돌기 → "광장 관전" + 8번 지우 카드 (UI Toolkit·한글 폰트가 빌드에 들어감). 헤드리스 서버(`-batchmode -nographics -server`)에 클라이언트 접속, 예외 없음.
- 확인 못 한 것: 실제 사람이 쏘는 공·물줄기·빔의 서버 화면 표시(서버에서 `ServerPaint`·`ServerApplyHit`를 직접 불러 바닥 물감·몸 맞음·다운만 확인), 서버 화면에서 다른 사람 손의 총(데스크톱 클라이언트는 총을 안 든 자세라 못 봄), 빌드에서 `[경기장]`·`[모두 경기장으로]` 버튼 클릭과 줄 세우기(에디터에서 메시지로만 확인, 줄 세우기는 빌드에 들어갔지만 실제 배치 미확인), 4:3 화면, Quest 실기기에서 `JE.ToArena`, 실제 프로젝터 가독성.
