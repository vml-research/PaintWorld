# 새 PC에서 작업하기

다른 개발 PC에서 이어서 작업할 때 준비할 것. 서버 PC(행사장 A PC) 준비는 [`server-pc-setup.md`](server-pc-setup.md)에 있다.

## 0. PC 역할 나누기 (2026-12-15 결정)

- **작업 PC(정본):** 최종 빌드, Quest 배포, 서버 PC 갱신, 12/18 행사 준비. 서명 키·런처 배포 키는 이 PC에만 있다.
- **집 PC:** 게임 재미 검증과 UI·UX 개선만 한다. 아래 1·2(Unity·Git·uv), 3, 5만 하면 된다. 4(키·환경 변수)와 Blender는 필요 없다.

집 PC에서 시험하는 법:
- `Tools/Server/Server Control`에서 캐릭터 서버 시작 → "샘플 캐릭터 넣기" → 에디터 Host로 Play.
- 여러 명은 `Tools/Build/Build Windows Client` → `Builds/WindowsClient/클라이언트_이PC서버.bat`을 여러 개 실행.
- VR 감각은 Link로 보거나 개인 Quest에 디버그 빌드를 설치한다. **집에서 빌드한 APK를 행사용 Quest에 설치하지 않는다.** 서명이 달라 `deploy.ps1`이 앱을 지우고 다시 설치하며, 기기의 `config.json`도 사라진다.

작업 PC로 가져올 때:
1. 집 PC에서 커밋·푸시하고, 작업 PC에서 두 저장소를 `git pull`한 뒤 이어 간다. 두 PC에서 동시에 같은 브랜치를 고치지 않는다.
2. 아래 "알아 둘 것"의 부산물(폰트 SDF, `Title_Fade.mat`, `ProjectSettings.asset` preloadedAssets)은 커밋하지 않는다.
3. `World.unity`·`Title.unity`는 손으로 고치지 말고 빌더 코드(`WorldBuilder`·`TitleSceneBuilder`)를 고쳐 커밋한다. 씬은 작업 PC에서 빌더로 다시 만들어 씬 파일 충돌을 피한다.
4. 집에서 `AGENTS.md`를 고쳤으면 `docs/agent-rules.md`로 덮어써서 커밋하고, 작업 PC에서 `Copy-Item docs\agent-rules.md AGENTS.md`로 받는다.

## 1. 저장소 받기

두 저장소를 **같은 폴더에 나란히** 둔다. `PaintWorld/Packages/manifest.json`이 `file:../../3D_Paninting/Packages/com.wonju.character-shared`를 참조하기 때문이다(상위 폴더 경로는 자유).

```powershell
cd D:\Unity
git clone https://github.com/vml-research/PaintWorld.git
git clone https://github.com/vml-research/3D_Paninting.git
```

작업 브랜치 (2026-12-15 기준, 아직 `main`에 합치지 않음):

| 저장소 | 브랜치 |
|---|---|
| PaintWorld | `codex/paintworld-round-input-travel` |
| 3D_Paninting | `claude/student-pc-launcher` |

```powershell
git -C D:\Unity\PaintWorld switch codex/paintworld-round-input-travel
git -C D:\Unity\3D_Paninting switch claude/student-pc-launcher
```

브랜치가 바뀌었을 수 있으니 `git branch -r`과 [`BOARD.md`](BOARD.md) 인계 기록을 먼저 본다.

## 2. 설치할 프로그램

| 프로그램 | 용도 |
|---|---|
| Unity 6000.3.23f1 + Android Build Support(OpenJDK·SDK·NDK) | 두 Unity 프로젝트. Quest 빌드, `adb`도 여기 포함(`tools/deploy.ps1`이 자동으로 찾음) |
| Git | |
| `uv` (`winget install --id astral-sh.uv -e`) | 캐릭터 서버(Python 3.12 이상은 uv가 받음), MCP for Unity |
| .NET SDK | 학생 PC 런처 `3D_Paninting/Launcher`(net48) 빌드·xUnit 테스트 |
| Blender 5.2 (`winget install --id BlenderFoundation.Blender -e --version 5.2.3`) | 스캔 장식 변환을 이 PC에서 돌릴 때만 |
| ffmpeg, edge-tts | 설명 영상 만들 때만 ([`video/README.md`](video/README.md)) |

## 3. git에 없는 로컬 파일 만들기

| 파일 | 만드는 법 |
|---|---|
| `PaintWorld/AGENTS.md` | 에이전트 규칙. git 사본에서 복사: `Copy-Item docs\agent-rules.md AGENTS.md` |
| `PaintWorld/CLAUDE.md` | `@AGENTS.md` 한 줄. 아래 명령으로 만든다(BOM 없이) |
| `3D_Paninting/config.json` | 색칠 앱 설정. `config.example.json`을 복사해 `serverUrl`·`studentId`를 정한다 |

```powershell
cd D:\Unity\PaintWorld
Copy-Item docs\agent-rules.md AGENTS.md
[IO.File]::WriteAllText("$PWD\CLAUDE.md", "@AGENTS.md`n")
```

`AGENTS.md`를 고치면 `docs/agent-rules.md`도 덮어써서 커밋한다(`Copy-Item AGENTS.md docs\agent-rules.md`). 사본을 고치지 말고 `AGENTS.md`를 고친다.

## 4. 저장소 밖에 두는 파일 (필요할 때만 USB로 옮김)

클라우드·git·메신저로 보내지 않는다.

| 위치 | 내용 | 필요한 때 |
|---|---|---|
| `D:\Unity\Keystore\` (`jobexperience.keystore`, `password.txt`) | Quest 릴리스 서명 키 | Quest 빌드. 없으면 디버그 키로 서명되어 기존 설치본과 서명이 달라진다(`deploy.ps1`이 지우고 다시 설치) |
| `%USERPROFILE%\.paintworld\` | 런처 배포 개인키·승인 백업 | 런처 배포 승인. 보통 서버 PC에서만 |
| `3D_Paninting/Launcher/trust/release-public.json` | 런처 배포 공개키(`launcher_release.py keygen`이 만듦) | `Launcher\build.ps1`로 런처 빌드 |
| `3D_Paninting/Server/data/` | 캐릭터·코인·사진·로그 | 개발 PC에는 필요 없음. 샘플은 `Server Control` 창 "샘플 캐릭터 넣기" |
| 환경 변수 `TRELLIS_WORKER_URL`·`TRELLIS_WORKER_TOKEN`, `EVENT_WIFI_SSID`·`EVENT_WIFI_PASSWORD`·`EVENT_PUBLIC_HOST` | 사진 → 3D 작업기 연결, 사진 QR | 그 기능을 이 PC에서 시험할 때만. 값은 저장소에 적지 않는다 |
| 두 저장소의 `Builds/` | 빌드 결과물 | 다시 빌드한다 |

## 5. 에이전트 도구 (Claude Code·Codex)

MCP for Unity(`com.coplaydev.unity-mcp` v10.2.0)는 `manifest.json`에 들어 있어 Unity가 받는다. Unity에서 `Window > MCP for Unity`로 서버를 켜면 `http://127.0.0.1:8080/mcp`에서 기다린다(uv 필요).

- Claude Code: `claude mcp add --scope user --transport http UnityMCP http://localhost:8080/mcp`
- Codex: `~/.codex/config.toml`에 추가

```toml
[mcp_servers.unityMCP]
url = "http://127.0.0.1:8080/mcp"
```

프로젝트 스킬 `make-video`는 `.claude/skills/`에 있어 git으로 따라온다.

## 6. 확인

1. Unity로 `PaintWorld`를 열고 패키지 오류(`com.wonju.character-shared`를 못 찾음)가 없는지, 콘솔 Error 0건인지 본다.
2. `Tools/Server/Server Control` → "최초 설치" → 캐릭터 서버 시작 → `http://127.0.0.1:8081/api/health` 응답.
3. `Assets/_Project/Scenes/Title.unity` Play (헤드셋 없으면 데스크톱 모드).
4. 서버 테스트: `cd D:\Unity\3D_Paninting\Server; uv run pytest -q`
5. 런처 테스트(런처를 고칠 때): `dotnet test D:\Unity\3D_Paninting\Launcher\Tests\PaintWorldLauncher.Tests.csproj`

## 알아 둘 것 (개인 메모에서 옮김)

- 새 UI는 UI Toolkit(UXML·USS)으로 만든다. 기존 OnGUI 화면은 요청 없이 바꾸지 않는다. 한글 폰트는 Pretendard.
- Play 중 `Assets/_Project/UI/Fonts/Pretendard-*-SDF.asset`에 커닝 정보가 쌓여 수만 줄 변경이 생긴다. 커밋하지 말고 되돌린다. `Title_Fade.mat` 렌더 큐가 3000으로 바뀌면 4000으로 되돌린다. 빌드 중 `ProjectSettings.asset` preloadedAssets에 XR 설정이 잠깐 붙는 것도 커밋하지 않는다.
- Quest가 개발자 모드인데도 설치한 앱 실행을 "개발자 모드 필요"로 막으면 먼저 재부팅한다(확인: `adb logcat -d | findstr Mvan`).
- 12/18 2차 행사 남은 일 전체는 [`event-1218.md`](event-1218.md).
