# PaintWorld

대학교 직업 체험 프로그램에서 쓰는 Meta Quest VR 멀티플레이 앱이다. 참가자가 PC 색칠 앱에서 칠한 캐릭터를 입고, 같은 월드에서 10~20명이 함께 돌아다니며 물감총 놀이를 한다.

1. 참가자가 PC 색칠 앱(저장소 `3D_Paninting`)에서 캐릭터 텍스처를 칠하고 장식을 붙인다.
2. 결과물(PNG + JSON)이 서버 PC의 캐릭터 서버로 올라간다.
3. 각 Quest가 캐릭터 서버에서 데이터를 받아 입히고, 서버 PC의 게임 서버에 접속해 멀티플레이한다.

앱은 행사 전에 한 번만 빌드해서 설치한다. 캐릭터는 실행 중에 내려받으므로 참가자가 바뀌어도 다시 빌드하지 않는다.

## 시스템 구조

```
[색칠 앱 PC]  --HTTP POST-->  [서버 PC]  <--HTTP GET--  [Quest 앱 xN]
 (3D_Paninting)                - 캐릭터 서버 (FastAPI, 8081)
                               - 게임 서버 (NGO, UDP 7777)
                                       <--- NGO (UDP) --->
```

모든 기기는 행사용 공유기 한 대에 연결한다. 학교 Wi-Fi는 기기 간 통신을 막을 수 있어서 쓰지 않는다. 인터넷이 필요한 서비스(Unity Relay·Lobby)도 쓰지 않는다. 현장 배치와 서버 PC 준비는 [`docs/server-pc-setup.md`](docs/server-pc-setup.md)에 있다.

## 준비

- Unity 6000.3.23f1 (Android Build Support 포함)
- Meta XR SDK 207.0.0 (Core + Interaction), OpenXR 1.18.0, Netcode for GameObjects 2.13.3
- 캐릭터 서버용 Python 3.12 이상, `uv` 권장
- 페인팅 툴 저장소 `3D_Paninting`을 이 저장소와 **같은 폴더에 나란히** 둔다. 공유 패키지 `com.wonju.character-shared`(캐릭터 모델·장식 프리팹·데이터 규약)를 `Packages/manifest.json`에서 `file:../../3D_Paninting/...`로 참조하기 때문이다.

```
D:/Unity/
  PaintWorld/      # 이 저장소 (VR 앱)
  3D_Paninting/    # 색칠 앱, 캐릭터 서버(Server/), 공유 패키지, 규약(Contract/)
```

## 에디터에서 실행

1. 두 저장소를 위 구조로 받고 Unity로 `PaintWorld`를 연다.
2. `Tools/Server/Server Control` 창에서 "최초 설치"를 한 번 누른 뒤 캐릭터 서버를 시작한다. 샘플 캐릭터가 필요하면 "샘플 캐릭터 넣기"를 누른다.
3. `Assets/_Project/Scenes/Title.unity`를 열고 Play한다. 헤드셋이 없으면 키보드·마우스 데스크톱 모드로 돈다(WASD 이동, Space 점프, Q/E 회전, 마우스 오른쪽 드래그 시선).

`Title`·`World` 씬은 빌더가 만드는 결과물이다. 다시 만들려면 `Tools/Setup/Build Title Scene`, `Tools/Setup/Build World Scene`을 실행한다. 손으로 고친 내용은 다시 만들 때 사라진다.

캐릭터 서버만 터미널에서 띄우려면 이렇게 한다.

```
cd ../3D_Paninting/Server
uv run main.py --port 8081
```

서버 API와 데이터 규약은 `3D_Paninting/Server/README.md`, `3D_Paninting/Contract/CONTRACT.md`에 있다.

## 설정

서버 주소는 `config.json`에서 읽는다. 코드에 IP를 넣지 않는다.

```json
{ "serverIp": "192.168.50.100", "gamePort": 7777, "httpPort": 8081 }
```

우선순위는 실행 인수(`-serverIp`, Windows) > `Application.persistentDataPath/config.json`(adb로 넣음) > `StreamingAssets/config.json` 순이다. Quest·Windows 빌드는 빌드하는 PC의 LAN IP를 `serverIp`로 넣고 빌드가 끝나면 되돌린다. 그래서 서버로 쓸 PC에서 빌드하면 따로 설정할 것이 없다. 이 동작은 `Tools/Build/Use This PC IP As Server`로 끈다.

`"debug": true`를 넣으면(Windows는 `-debug`) 디버그 도구가 켜진다. 데스크톱은 F1 창, VR은 설정 창의 "디버그" 버튼으로 연다.

## 빌드

| 대상 | 메뉴 | 출력 |
|---|---|---|
| Quest | `Tools/Build/Build Quest` (커맨드라인 `-batchmode -executeMethod BuildScript.BuildQuest`) | `Builds/Quest/app.apk` |
| 서버 PC | `Tools/Build/Build Server (Windows)` | `Builds/Server/JobExperienceServer.exe` |
| 데스크톱 테스트 클라이언트 | `Tools/Build/Build Windows Client` | `Builds/WindowsClient/JobExperienceClient.exe` |

Quest 빌드 설정은 Android, IL2CPP, ARM64, Target API 34(Min 32), OpenXR + Meta XR, Linear, URP, ASTC다. LAN에서 HTTP를 쓰므로 "Allow downloads over HTTP"를 Always allowed로 둔다.

릴리스 서명 키는 저장소 밖 `../Keystore/jobexperience.keystore`(비밀번호 `../Keystore/password.txt`)에 둔다. 없으면 디버그 키로 서명한다. 키를 잃으면 같은 앱으로 업데이트를 못 하니 폴더를 따로 백업한다.

## 배포와 운영

- **Quest 설치**: USB 허브로 Quest를 모두 연결하고 `tools/deploy.ps1`(macOS·Linux는 `tools/deploy.sh`)을 실행한다. 연결된 기기에 병렬로 설치하고 기기별 결과를 마지막에 요약한다. 에디터에서는 `Tools/Build/Quest Devices` 창으로 기기별 설치 상태를 보고 설치한다. 모든 Quest는 개발자 모드와 USB 디버깅을 미리 허용해 둔다.
- **서버 PC**: Unity가 없는 서버 PC에서는 `Builds/Server/서버_관제.bat`을 실행한다. 게임 서버와 관제 화면이 뜨고 캐릭터 서버도 자동으로 켠다. 관제 화면에서 접속자 보기, 경기장 보내기·퇴장, 공지, 물감 초기화, 관전 화면(Tab)을 쓴다.
- **로그**: 모든 기기의 경고·오류가 캐릭터 서버 `data/logs/`로 모인다. `Server Control` 창의 "기기 로그 폴더 열기"로 연다.

## 폴더

```
Assets/_Project/
  Scenes/      Title·World(빌더 생성물), TestScene(둘의 원본)
  Scripts/     Network, Character, Player, Paint(물감총 경기장), Title, Server(관제 앱), World, Config, Debug
  Prefabs/     NetworkPlayer.prefab
  Art/, UI/    월드 에셋, UI Toolkit 화면·테마
Assets/Editor/ BuildScript.cs, 월드·타이틀 빌더, 서버 컨트롤 창
docs/          BOARD.md(작업 현황), specs/(작업 지시서), server-pc-setup.md, video/(설명 영상)
tools/         deploy.ps1, deploy.sh
```
