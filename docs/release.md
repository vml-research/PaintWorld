# 행사 배포 절차 (빌드 → A PC → Quest·학생 PC)

2026-12-16 작성. 빌드·배포는 **개발 PC(`DESKTOP-E6H34DG`, 서명 키가 있는 PC)에서만** 한다. 검증 항목 상세는 [지시서 040](specs/040-event-release-check.md), A PC 네트워크·런처 운영은 [server-pc-setup](server-pc-setup.md).

## 배포 대상

| 대상 | 산출물 | 만드는 법 | 가는 길 | 자동 갱신 |
|---|---|---|---|---|
| Quest 앱 | `Builds/Quest/app.apk` | `Tools/Build/Build Quest` (릴리스 키) | USB 허브 → `Tools/Build/Quest Devices` | 없음 |
| 게임 서버 | `Builds/Server/` | `Tools/Build/Build Server (Windows)` | 업데이트 zip → A PC | — |
| 캐릭터 서버 | `3D_Paninting/Server` 코드 + `Contract/item_ids.json` | git | 업데이트 zip → A PC | — |
| 색칠 앱 | `3D_Paninting/Builds/PaintApp/` | 3D_Paninting `Tools/Build/Paint App (Windows)` | 업데이트 zip → A PC `/download` | `색칠앱_시작.bat`이 `/api/paintapp` version을 보고 받음 |
| 학생 PC 게임 | `Builds/WindowsClient/` | `Tools/Build/Build Windows Client` | 업데이트 zip → A PC `/download/GameClient_{n}.zip` | **없음** (다시 받아야 함) |
| 런처 (12/18 사용) | `3D_Paninting/Builds/Launcher/` | `3D_Paninting/Launcher/build.ps1` | 업데이트 zip → A PC `launcher_release.py prepare`·`approve` | 런처가 승인본을 받음 |

## 검토 결과 (2026-12-16)

1. **지금 빌드는 모두 054 이전이다.** APK·게임 서버 11-20, Windows 클라이언트 12-14. 052·053a·054가 씬 NetworkObject·네트워크 변수를 늘렸으므로 서버·Quest·Windows 클라이언트를 **같은 커밋에서 함께** 다시 빌드한다. 섞이면 접속·동기화가 깨진다.
2. **`Builds/Dist/PaintWorldServer_update.zip`(11-20)은 쓰지 않는다.** Windows 클라이언트(022)·런처(042)·캐릭터 서버 새 파일(`launcher_*.py`, `photo_*.py`, `points.py` 등)이 없다. zip을 만드는 스크립트는 없어서 아래 2단계 명령으로 새로 만든다.
3. **학생 PC 게임은 자동 갱신이 없다.** 서버를 갱신하면 20대 모두 `GameClient_{n}.zip`을 다시 받거나 런처로 배포한다. 예전 클라이언트는 새 서버에 맞지 않는다.
4. **런처 배포 키가 없다.** `3D_Paninting/Launcher/trust/`가 비어 있다. 첫 `build.ps1`이 이 PC에서 키를 만든다(1단계 5).
8. **서버 주소:** 런처는 앱을 켤 때마다 색칠 앱 `config.json`의 `serverUrl`을 런처 설정 주소로 덮어쓰고(`Runner.WriteConfig`), 게임에는 `-serverIp {serverHost}`를 넘긴다. 그래서 앱 주소는 런처 주소를 따라간다. 057부터 런처 주소도 관리 화면 [선택 서버 주소 바꾸기]로 원격 변경한다(예전 주소의 서버가 살아 있어야 지시를 받는다). 예전 서버가 이미 꺼졌으면 PC마다 [관리자 설정]에서 바꾼다 → ASUS WAN `10.50.119.78` 고정 요청은 그대로 필요하다.
5. **빌드 IP 자동 적용**(`Tools/Build/Use This PC IP As Server`)은 이 PC에서 꺼져 있다(맞음). 켜져 있으면 이 PC 주소 `192.168.50.31`이 APK에 들어가 Quest가 A PC 대신 개발 PC로 간다. 집 PC는 기본값이 켜짐이라 배포 빌드를 하지 않는다.
6. **`tools/deploy.ps1`을 `-Config` 없이 쓰면** 기기에 남은 예전 `config.json`이 APK 값보다 우선한다(11-18 실제 사고). `Quest Devices` 창(config 빈칸 = APK 안 config를 push)을 쓰거나 `-Config Assets/StreamingAssets/config.json`을 준다.
7. 캐릭터 서버 의존성에 `segno`(사진 QR)·`cryptography`(런처)가 있다 → A PC에서 인터넷이 되는 동안 `uv sync`.

## 0. 빌드 전 동결

- [ ] `docs/BOARD.md` "진행 중"이 비어 있다 (다른 에이전트가 Unity·씬을 쓰는 중이면 기다린다).
- [ ] 두 저장소 커밋·`git pull`, `git status` 깨끗. World·Title 씬이 빌더 최신 코드로 다시 만들어져 있다.
- [ ] `Tools/Build/Use This PC IP As Server` 체크 해제.
- [ ] `Assets/StreamingAssets/config.json` = `{ "serverIp": "192.168.50.100", "gamePort": 7777, "httpPort": 8081 }`, `"debug"` 없음.
- [ ] `../Keystore/jobexperience.keystore`·`password.txt` 있음.
- [ ] Unity `refresh_unity` → `read_console`(Error) 0개, EditMode 테스트 통과. 3D_Paninting도 같게. `3D_Paninting/Server`에서 `uv run pytest`.
- [ ] 보관: 기존 `Builds/Quest/app.apk` → `app-1120.apk`, `Builds/Dist/PaintWorldServer_update.zip` → `PaintWorldServer_update_1120.zip`.

## 1. 빌드 (같은 커밋에서)

1. `Tools/Build/Build Server (Windows)` → `Builds/Server/`
2. `Tools/Build/Build Windows Client` → `Builds/WindowsClient/`
3. `Tools/Build/Build Quest` → 콘솔에 `[BuildScript] 릴리스 키로 서명`이 떠야 한다. "디버그 키로 서명" 경고면 중단한다 (디버그 키 APK를 깔면 기기 앱을 지우고 다시 설치하게 된다).
4. 3D_Paninting `Tools/Build/Paint App (Windows)` → `3D_Paninting/Builds/PaintApp/`
5. `3D_Paninting\Launcher\build.ps1` (공개키가 없으면 배포 키를 자동으로 만듦). 처음이면 노란 안내대로 `%USERPROFILE%\.paintworld`의 키 파일 두 개(`launcher-release-key.pem`·`.public.json`)를 A PC 같은 위치로 복사·USB 백업, `Launcher/trust/release-public.json` 커밋.
6. 커밋 해시와 산출물 시각을 `docs/event-1218.md` §4에 적는다.

## 2. 업데이트 zip 만들기

zip 맨 위는 `PaintWorldServer/`. 캐릭터 서버가 `../../PaintWorld/Builds/WindowsClient`·`../Builds/PaintApp`을 찾으므로 아래 구조를 지킨다. robocopy 종료 코드는 8 미만이면 정상이다.

```powershell
$root  = "D:\Unity\_dist"; $stage = "$root\PaintWorldServer"
Remove-Item -Recurse -Force $root -ErrorAction SilentlyContinue
$x = @('/E','/NFL','/NDL','/NJH','/NJS','/NP')
robocopy D:\Unity\PaintWorld\Builds\Server        "$stage\GameServer"                      @x /XD *_DoNotShip Logs /XF *.log
robocopy D:\Unity\PaintWorld\Builds\WindowsClient "$stage\PaintWorld\Builds\WindowsClient" @x /XD *_DoNotShip /XF *.log
robocopy D:\Unity\3D_Paninting\Server             "$stage\3D_Paninting\Server"             @x /XD data .venv __pycache__ .pytest_cache
robocopy D:\Unity\3D_Paninting\Builds\PaintApp    "$stage\3D_Paninting\Builds\PaintApp"    @x /XD Backups *_DoNotShip /XF *.log
robocopy D:\Unity\3D_Paninting\Contract           "$stage\3D_Paninting\Contract" item_ids.json /NFL /NDL /NJH /NJS
robocopy D:\Unity\3D_Paninting\Builds\Launcher  "$stage\3D_Paninting\Builds\Launcher"    @x
python -c "import shutil; shutil.make_archive(r'D:\Unity\PaintWorld\Builds\Dist\PaintWorldServer_update', 'zip', r'D:\Unity\_dist', 'PaintWorldServer')"
```

(`Compress-Archive` 대신 Python을 쓰는 이유: 한글 파일 이름 `서버_관제.bat`이 깨지지 않게.) 2026-12-16 기준 크기: 게임 서버 314 MB, 클라이언트 309 MB, 색칠 앱 120 MB, 서버 코드 1.2 MB.

**검사** (zip을 새 폴더에 풀어서):
- 있어야 함: `GameServer/JobExperienceServer.exe`·`서버_관제.bat`, `3D_Paninting/Server/main.py`·`points.py`·`photo_pages.py`·`launcher_release.py`·`pyproject.toml`·`uv.lock`, `3D_Paninting/Contract/item_ids.json`, `3D_Paninting/Builds/PaintApp/*.exe`, `PaintWorld/Builds/WindowsClient/JobExperienceClient.exe`.
- 없어야 함: `data/`, `.venv`, `*_DoNotShip`, `*.log`, `Backups/`, keystore, `.pem`, `.paintworld`.
- 임시 서버로 받기 확인: 푼 폴더의 `3D_Paninting/Server`에서 `uv run main.py --port 8091 --data-dir <빈 임시 폴더>` → `http://127.0.0.1:8091/download/PaintApp_7.zip`, `/download/GameClient_7.zip`이 받아지고 풀린다 (040 확인 절차 2).

## 3. A PC 갱신 (인터넷이 되는 동안)

1. `서버_관제.bat` 창을 닫는다 (실행 중이면 exe를 덮어쓸 수 없다).
2. A PC `PaintWorldServer\3D_Paninting\Server\data`를 다른 곳에 복사해 둔다 (캐릭터·포인트·사진·발급 정보).
3. 전달: 개발 PC에서 `tailscale file cp Builds\Dist\PaintWorldServer_update.zip desktop-tmgig9s:` → A PC는 Taildrop 받은 파일 폴더에서 꺼낸다.
4. `PaintWorldServer` 폴더의 **바로 위 폴더**에 풀고 "덮어쓰기".
5. `cd PaintWorldServer\3D_Paninting\Server` → `uv sync`.
6. `서버_관제.bat` → 관제 창에서 게임 서버·캐릭터 서버 모두 실행 중인지 본다.
7. 브라우저에서 `http://192.168.50.100:8081/api/health`, `/api/paintapp`(version이 바뀜), `/download`에서 `GameClient_1.zip` 받아짐.
8. `uv run python launcher_release.py publish --notes "12/18"` (준비 + 승인, [server-pc-setup](server-pc-setup.md#학생-pc-런처-운영-042043)). 관리 화면 [설정] → [관리 모드 켜기]를 먼저 해 두면 런처가 바로 관리 모드로 붙는다.

## 4. Quest 설치

1. Quest를 USB 허브로 개발 PC에 연결한다 (개발자 모드·USB 디버깅 허용 완료 상태).
2. `Tools/Build/Quest Devices` → config 칸은 **비움**(APK 안 `config.json`을 push) → [모두 설치].
3. 기기별로 "같은 빌드"(SHA-256 일치)인지 본다. 서명이 다른 앱이 깔려 있으면 창이 지우고 다시 설치한다.
4. 한 대를 켜서 타이틀 → 캐릭터 목록이 뜨는지 확인한다 (A PC 서버가 같은 망에 있을 때). 개발자 모드가 켜져 있는데 "개발자 모드 필요" 창이 뜨면 재부팅한다.

## 5. 학생 PC

- 색칠 앱: `색칠앱_시작.bat`을 켜면 새 빌드를 받는다 (`config.json`·`Backups` 유지).
- 게임: 20대 모두 `/download`에서 `GameClient_{n}.zip`을 다시 받아 덮어쓴다. ASUS 바깥 주소가 `10.50.119.78`에서 바뀌었으면 새 주소로 받는다.
- 런처: 관리 화면 [PC 현황] → [전체 업데이트]. 런처로 실행하면 색칠 앱·게임 모두 승인본으로 갱신된다(위 두 줄은 런처 없이 켜는 PC만).

## 6. 리허설

[`docs/event-1218.md`](event-1218.md) §5와 [지시서 040](specs/040-event-release-check.md) 확인 절차 3~6. 실제 장비로 확인한 것과 못 한 것을 나눠 적고, 미확인이면 배포 완료로 표시하지 않는다.
