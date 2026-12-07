# 설명 영상 만들기

중학생용 소개 영상(체험 전에 한 번 상영, TTS 내레이션). 대본·검수표의 정본은 Claude Docs 문서 "직업체험 VR 설명 영상 — 제작·검수"이고, 이 폴더는 그 재료다.

| 파일 | 내용 |
|---|---|
| `tts_script.txt` | 장면별 대사 `[S1-3]`. **대사를 고치면 여기와 문서를 같이 고친다.** |
| `fig_*.html` / `fig_*.png` | 그림 A 시스템 구조(S1-1), B 컨트롤러(S3-3), C 지도(S3-5), D 직업 카드(S1-8). HTML을 고친 뒤 PNG를 다시 렌더 |
| `../../tools/video/make_video.py` | TTS → 장면별 영상 → `Builds/Video/설명영상.mp4` + `.srt` |
| `../../Assets/Editor/VideoCapture.cs` | Unity Play 화면 녹화 → `Builds/Video/clips/{장면}.mp4` |
| `fig_e_build.html` / `fig_f_photo.html` / `fig_g_upload.html` / `fig_h_dizzy.html` | 시간으로 그리는 장면 S1-7(반복·개발자 모드·USB·빌드 터미널) / S2-6(휴대폰으로 찍기) / S2-7(/scan 올리기 → 후보) / S3-9(어지러우면 헤드셋 올리고 손 들기 → 선생님). `window.render(초)`, `#t=초`로 한 장 미리보기 |
| `../../tools/video/render_html.py` | 위 HTML → 30fps 영상 (`uv run --with playwright … <html> <초> <out.mp4>`, 설치된 Edge 사용) |
| `../../tools/video/scan_page_shots.py` | /scan에 사진을 실제로 올리고 상태별 휴대폰 크기 스크린샷 → `Builds/Video/raw/S2-7/` |

결과물은 모두 `Builds/Video/`(git 제외).

## 준비 (한 번)

- `winget install Gyan.FFmpeg` / `winget install Genymobile.scrcpy` — 설치 뒤 터미널을 새로 연다 (PATH).
- `uv` (이미 있음). TTS는 edge-tts(무료, 인터넷 필요, 목소리 `ko-KR-SunHiNeural`).

## 조립

```
uv run tools/video/make_video.py                 # 전체
uv run tools/video/make_video.py --only S1-3 S3-8  # 이 장면만 다시 렌더 (나머지는 재사용), 합치기는 항상
uv run tools/video/make_video.py --voice ko-KR-InJoonNeural --rate -10%
```

- 장면 화면 우선순위: `Builds/Video/clips/S{장면}.mp4|.mov|.png|.jpg` > 그림 > "S1-2 촬영 필요" 자리 화면. 클립이 대사보다 길면 클립 길이, 짧으면 반복.
- 장면 길이 = 0.25초 + 대사 + 0.6초. 자막은 문장마다 글자 수 비율로 나눠 화면 아래에 넣는다. 읽는 말과 자막 표기가 다르면 `make_video.py`의 `SUB_TEXT`(예: 브이알 → VR, 애드 컴포넌트 → Add Component). 그림은 자막 자리를 비우고 위쪽에 놓는다.
- TTS는 `Builds/Video/tts/`에 캐시(대사·목소리·속도가 같으면 다시 안 받음). 연속 요청이면 edge-tts가 `429`를 주므로 기다렸다 다시 받는다.
- PNG 다시 렌더 (PowerShell):
  `& "C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe" --headless=new --hide-scrollbars --force-device-scale-factor=1 --window-size=1920,1080 --user-data-dir=$env:TEMP\edge-shot --screenshot=D:\...\docs\video\fig_c_map.png file:///D:/.../docs/video/fig_c_map.html`

## Unity 녹화 (MCP)

현황판에 "Unity 사용 중"을 적고 한다. `VideoCapture`가 메인 카메라(`CenterEyeAnchor`)를 게임 시간 30fps로 프레임마다 1920×1080 JPG(`Builds/Video/frames/{장면}/`)로 저장하고, 끝나면 ffmpeg로 `clips/{장면}.mp4`를 만든 뒤 프레임 폴더를 지운다. 캡처는 초당 약 20프레임이라 실제 시간은 영상보다 1.5배쯤 걸린다. 데스크톱 OnGUI 글자는 안 나오고 소리는 없다. (Unity Recorder는 녹화 중 에디터를 초당 1~7프레임으로 늦춰서 쓰지 않는다.)

1. Unity 창을 앞으로 가져온 뒤 `World`(또는 `Title`) 씬에서 `manage_editor play` — 포커스가 없으면 Play가 frame 1에서 멈춘다. 에디터는 Host + 데스크톱 모드, debug 항상 켜짐.
2. `execute_code`는 에디터 어셈블리를 직접 참조하지 못해 리플렉션으로 부른다. 한 번에 경로·예약·녹화를 건다:
   ```
   System.Type t = null; foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) { t = a.GetType("VideoCapture"); if (t != null) break; }
   t.GetMethod("Fly").Invoke(null, new object[]{ new Vector3[]{ new Vector3(14.5f, 5.5f, 4.5f), new Vector3(19, 4.3f, 1) },
       new Vector2[]{ new Vector2(16, 108), new Vector2(12, 86) }, 5.5f });           // 눈 위치들, (숙임, 방향)도, 초
   t.GetMethod("At").Invoke(null, new object[]{ 1.5f, (Action)(() => { /* 버튼 누르기·쏘기 */ }) });
   return (string)t.GetMethod("Start").Invoke(null, new object[]{ "S1-4", 5.9f });     // 장면, 초(게임 시간) 뒤 저절로 끝
   ```
   - `Fly`: 점 사이를 부드럽게 옮긴다(점 1개면 고정). 그동안 `PlayerLocomotion`을 끄므로 `Local`이 null → 총·손 카메라는 VR 손 경로를 쓴다 → `SetHand(위치, 각도)`로 오른손을 눈 기준에 둔다(총 `(0.17,-0.24,0.4)`/`(-3,-5,0)`, 손 카메라 `(0.06,-0.09,0.24)`/`(-6,-4,0)`). Play를 끄면 `Land`로 원래대로.
   - 초는 대사 길이(조립 출력의 "길이")보다 조금 길게. 위치 미리보기는 `manage_camera screenshot camera=CenterEyeAnchor`.
   - 끝은 Console `[VideoCapture] 저장 …` 로그 또는 `IsEncoding`으로 확인. 수동으로 끝낼 땐 `Stop`.
3. 이름 있는 자리는 `DebugTeleports.All`(광장·마을·정원 공원·아레나 입구·아레나 로비·전시관·포토존·호수 다리). 2026-11-16에 쓴 자리: 거울 앞 `(0.1, 1.33, 11.3)` 방향 0, 경기장 입구 `(-19, 1.5, 0)` 방향 270, 로비 판 `(-580, 1.5, -0.5)` 방향 10, 아레나 안 `(-589, 1.4, 0)` 방향 240~300.
4. 동작은 `At`으로 예약해 비공개 메서드를 리플렉션으로 부른다: 손 카메라 `PhotoCamera.TakeOut`·`Shoot`(코루틴, 서버에 사진이 실제로 올라감), 물감총 `PlayerPaintGun.FireLocal(arena, spec, 0f)`(무한 잉크 `DebugCheats.RequestInfiniteInk(true)`, 칠 지우기 `TurfManager.ServerReset()`), 타이틀 `TitleMenu.Select(id)`·`Enter(id)`.
5. 캐릭터가 입혀진 장면은 캐릭터 서버를 켜고(`Tools/Server/Server Control`) 샘플 캐릭터를 넣은 뒤 `NetworkPlayer.Local.SelectCharacter(7)`. 샘플은 얼굴이 안 칠해져 있다.

## 에디터 화면 녹화 (S1-2·S1-3·S1-5·S1-6)

Unity 창(1번 모니터, 1920×1032)을 ffmpeg `gdigrab`으로 찍고, 같은 때 `execute_code`로 `EditorApplication.update` 타임라인(선택·`PingObject`·`FrameSelected`·창 `maximized`·`Undo.AddComponent`)을 건다. MCP 지연으로 동작이 1~1.5초 늦게 시작하니 여유를 둔다.
```
Start-Process ffmpeg -WindowStyle Hidden -ArgumentList '-loglevel error -y -f gdigrab -framerate 30 -draw_mouse 0 -offset_x 0 -offset_y 0 -video_size 1920x1032 -i desktop -t 13 -vf pad=1920:1080:0:24:black -c:v libx264 -crf 18 -pix_fmt yuv420p Builds\Video\raw\S1-2.mp4'
```
- 원본은 `Builds/Video/raw/`, 자르기·확대(crop)한 결과를 `clips/`에. S1-2는 4.8초부터 Hierarchy+Inspector(`crop=900:506:1020:114`)로 확대.
- 프로젝트 창 썸네일은 처음 보일 때 몇 초 걸려 만들어지므로 녹화 전에 한 번 띄워 둔다 (`ProjectBrowser.SetSearch("t:Prefab rpgpp_lt")`, `ShowFolderContents`는 `EntityId`).
- 키 입력 흉내: `InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.W))` (Game 창 포커스 필요, 놓을 땐 빈 `KeyboardState`).
- 프로젝트 이름은 영상에서 PaintWorld로 보인다: Unity 제목줄은 `execute_code`로 `EditorApplication.updateMainWindowTitle`에 `d.title.Replace("JobExperienceWorld", "PaintWorld")`를 걸고 `UpdateMainWindowTitle()` (도메인 리로드 때 풀림). 예전 원본으로 만든 S1-2(4.79초 전까지)·S1-3은 `raw/title_PaintWorld.png`(제목줄 480×23)를 `overlay=0:24`로 덮었다 (덮기 전 클립은 `raw/S1-*_old_clip.mp4`).
- S1-5(2026-11-17): Play 중 마을(눈 `(24,1.7,0.3)` 방향 90)에 `rpgpp_lt_barrel_01`을 `(27.5,2,0.3)`에 띄워 선택 → 3.5초에 `Undo.AddComponent<MeshCollider>`(convex, `EditorApplication.update`가 UTC 시각으로 예약) → `Drv`(`OX=0, OY=1080`, 실제 마우스·키)로 9.6초에 Add Component (1697,775) 클릭 → "Rigidbody" 입력 → 11.5초에 첫 항목 클릭 → 통이 떨어짐. 녹화는 gdigrab `-draw_mouse 1`, 앞 0.8초 자르고 7.4~9.75초에 버튼 빨간 테두리(`drawbox`). 찍기 전에 `EditorPrefs.SetString("ComponentSearchString","")` (지난 검색어가 창에 남아 보임), 열린 Add Component 창이 없는지 확인.
- S1-6은 게임 화면을 `VideoCapture`로 찍고, Inspector `Move Speed` 3/6 화면 조각을 3초에 바꿔 겹쳤다 (ffmpeg `overlay=enable`).
- 편집 모드에서 Undo 없이 바꾼 값은 씬을 dirty로 만들지 않지만, 녹화 뒤 원래 값으로 되돌리고 임시 오브젝트(`VIDEO_TEMP_*`)를 지운다.

## 움직이는 그림 (S3-3·S3-5)

그림 HTML에 해시를 붙여 렌더하면 강조판이 나온다 (위 "PNG 다시 렌더"와 같은 명령, `--user-data-dir`는 장마다 다르게 해야 여러 장이 다 나옴). 결과 PNG는 `Builds/Video/raw/`, 합친 영상은 `clips/`. 바꿀 때는 대사 쉼 위치를 `ffmpeg -i Builds/Video/tts/S3-3_*.mp3 -af silencedetect=n=-35dB:d=0.25 -f null -`로 재고 (장면 안 시각 = 이 값 + 0.25초) 아래 시각을 맞춘다.

- S3-3: `fig_b_controller.html#stick|#jump|#b` → `S3-3_{키}.png`. 0~2.7초 스틱, ~5.9초 점프, 끝까지 B, 0.3초 페이드:
  ```
  F="scale=1920:960,pad=1920:1080:0:0:color=0xfbf7ef,fps=30,format=yuv420p,setsar=1"
  ffmpeg -loop 1 -t 3.0 -i S3-3_stick.png -loop 1 -t 3.5 -i S3-3_jump.png -loop 1 -t 4.6 -i S3-3_b.png -filter_complex "[0]$F[a];[1]$F[b];[2]$F[c];[a][b]xfade=transition=fade:duration=0.3:offset=2.55[ab];[ab][c]xfade=transition=fade:duration=0.3:offset=5.75[v]" -map "[v]" -c:v libx264 -crf 18 -pix_fmt yuv420p ../clips/S3-3.mp4
  ```
- S3-5: `fig_c_map.html#village|#fountain|#lake|#gallery`(빨간 고리, 제목 없음) → `S3-5_map_{키}.png`. 장소 녹화(`VideoCapture`, 2026-11-17)는 `raw/S3-5_{키}.mp4`: 마을 `(19.5,2.6,-0.5)→(23.5,2.3,0.5)` 방향 84→93, 분수 `(-1.5,2.3,33)→(0,2,35.5)` 8→0, 호수 다리 `(40,2.1,31.5)→(40,2,36)` -6→4, 전시관 `(1.2,1.85,-36.5)→(-0.8,1.6,-40.6)` 212→222 (캐릭터 서버를 켜고 전시관에 몇 초 먼저 가 있어야 캐릭터가 입혀짐). 지도 3.75초 → 페이드 → 마을 2.0·분수 1.2·호수 1.6·전시관 4.6초, 오른쪽 위에 미니맵:
  ```
  M="crop=1300:976:310:88,scale=416:312,pad=428:324:6:6:color=white"; V="scale=1920:1080,fps=30,setsar=1,format=yuv420p"
  ffmpeg -loop 1 -framerate 30 -t 3.75 -i ../../../docs/video/fig_c_map.png -ss 0.3 -t 2.0 -i S3-5_village.mp4 -ss 0.3 -t 1.2 -i S3-5_fountain.mp4 -ss 0.3 -t 1.6 -i S3-5_lake.mp4 -ss 0.2 -t 4.6 -i S3-5_gallery.mp4 -i S3-5_map_village.png -i S3-5_map_fountain.png -i S3-5_map_lake.png -i S3-5_map_gallery.png -filter_complex "[0]scale=1920:960,pad=1920:1080:0:0:color=0xfbf7ef,fps=30,setsar=1,format=yuv420p,settb=1/30[a];[5]$M[m1];[6]$M[m2];[7]$M[m3];[8]$M[m4];[1]$V[c1];[2]$V[c2];[3]$V[c3];[4]$V[c4];[c1][m1]overlay=W-w-30:30[b];[c2][m2]overlay=W-w-30:30[c];[c3][m3]overlay=W-w-30:30[d];[c4][m4]overlay=W-w-30:30[e];[b][c][d][e]concat=n=4:v=1:a=0,settb=1/30[bcde];[a][bcde]xfade=transition=fade:duration=0.3:offset=3.45,format=yuv420p[v]" -map "[v]" -c:v libx264 -crf 18 -pix_fmt yuv420p ../clips/S3-5.mp4
  ```

## 시간 HTML 장면 (S1-7·S2-6·S2-7·S3-9)

`uv run --with playwright tools/video/render_html.py docs/video/fig_e_build.html 18.6 Builds/Video/clips/S1-7.mp4` (S2-6 `fig_f_photo` 9.8초, S2-7 `fig_g_upload` 7.2초, S3-9 `fig_h_dizzy` 8.4초). 화면 바뀌는 시각은 HTML 안 상수 — 대사를 바꾸면 silencedetect로 쉼을 다시 재서 맞춘다. 내용은 y 850 위에 둔다 (아래는 자막).

- S1-7: 반복 원 → 휴대폰 앱 개발자 모드 토글(단순 그림) → 사용자가 찍은 `Builds/Video/shots/S1-7_Quest.jpg` USB 포트 빨간 고리 + "USB를 연결하고 빌드합니다" → 터미널(연출: 실제 명령 `BuildScript.BuildQuest`·`deploy.ps1`과 실제 출력 문구, 기기 번호는 가짜). 실제 빌드는 Unity 에디터를 닫아야 해서 찍지 않았다.
- S2-6: `Builds/Video/shots/S2-6_dino_photo.jpg` = sprite-gen 공룡 사진(`~/scanlab/dino/dino.png`)을 BiRefNet으로 오려 사용자 사진 `Downloads/ㅁㄴㅇ/test_1.jpg`(원래 인형은 지움)에 그림자와 함께 합성. 2026-11-17 WSL TRELLIS venv에서 한 번 만듦(스크립트는 남기지 않음).
- S2-7: 작업기(`trellis_worker.py`) + 서버(`TRELLIS_WORKER_URL`/`TOKEN`)를 켜고 `scan_page_shots.py`로 합성 사진을 실제로 올림(약 4분, 후보 3개 중 2개 성공). 후보 그림은 `GET /api/scans/jobs/{id}/candidates/{k}.png` → `raw/S2-7/cand_*.png`, 찍은 뒤 `…/discard`로 버림.

## 색칠 앱 녹화 (S2-1~S2-5·S2-8)

`3D_Paninting`을 Unity 6000.3.23f1 에디터로 열고(MCP 인스턴스 `3D_Paninting@…`, `set_active_instance`) `PaintApp` 씬을 Play한다. 진짜 마우스·키 입력(`SendInput`)으로 조작하며 Game 창을 gdigrab으로 찍는다. 스크립트는 `tools/video/paint_app/`.

1. 준비: Game 창을 `16:9 Aspect` + `Play Maximized`로 (녹화 뒤 Free Aspect·Play Focused로 되돌림). 1번 모니터(1920×1080, 배율 100%)에서 Game 화면은 바탕화면 (170,124) 1579×888 → Unity 화면 좌표 (ux, uy)는 바탕화면 (170+ux, 1012−uy). 창 배치가 바뀌면 `Drv.cs`의 `OX/OY`와 `rec.ps1`의 gdigrab 범위를 다시 잰다.
2. 캐릭터 서버를 켜고 `3D_Paninting/config.json`의 `studentId`를 7로 (끝나면 1로). S2-8은 등록된 스캔이 있어야 한다 (`POST /api/scans` name·file — Git Bash curl은 한글 이름이 깨지므로 `-F "name=<name.txt"`로 UTF-8 파일에서 읽는다). 2026-11-17: 유명 캐릭터 같은 토끼 대신 sprite-gen(지피티)으로 만든 공룡 봉제 인형 사진 → WSL `~/scanlab/gen.py --type 1024_cascade --faces 1800 --tex 512` → "공룡"(`scan_73777767`)으로 올림.
3. 장면마다: MCP로 시점 초기화(`OrbitCamera.ResetView`·`SnapToTarget`) → `rec.ps1 -Scene S2-3 -Dur 12.4` (앞 1초 여유를 두고 `Builds/Video/raw/S2-3.mp4`). `-Dry`는 녹화 없이 앞부분만 (`$script:DryStop`). 장면은 앞 장면 상태 위에 쌓이므로 1·2·3·4·8·5 순서로 찍는다 (S2-8 전에 `click.ps1 "62,702"`로 색칠 모드, S2-5 전에도 색칠 모드로 — 꾸미기 모드면 채우기 클릭이 안 먹고 미리보기에 기즈모가 찍힌다). 한 장면만 다시 찍을 때도 Play를 새로 시작했으면 앞 장면들을 다시 돌려 상태를 쌓는다 (raw는 백업했다가 되돌림). 다시 찍을 땐 `PaintController.Undo`, `AccessoryRig.Remove`(MCP)와 `click.ps1`로 되돌린다.
4. `clips/`로: `-ss 1.0 -t <초>`, `crop=1578:884:0:0,scale=-2:960,pad=1920:1080:(ow-iw)/2:0:color=0xD0D8E5` (아래 120px을 자막 자리로 비움 — 꽉 채우면 자막이 팔레트를 가림). S2-1은 번호 대사를 뺀 뒤(2026-11-17) 표시 없이 6.8초만, S2-3은 `drawtext … text='Ctrl + Z' … x=1020:y=354:enable='between(t,8.6,11.8)'` (둘 다 crop 앞, 원본 좌표).

- 키는 스캔 코드로 보내야 Unity Input System이 받는다 (`Drv.Key`). 한글 별명은 `Drv.Type`(유니코드 입력)으로 들어간다.
- 배경에서 시작한 왼쪽 끌기는 캐릭터 회전이 되므로 붓질은 몸 위에서 시작한다. 휠 확대 뒤 좌표는 `-Dry`로 돌려 보고 `pos.ps1`에 적는다.
- 스캔 장식은 오른손에 옆으로 누워 달린다. 모델마다 고리 끌기 결과가 달라서, `Scene_S2_8`은 고리를 따라 마우스만 움직이고 실제 회전은 녹화 직전에 MCP로 건 `EditorApplication.update` 타임라인이 한다: 스캔 장식이 생기고 1초 뒤부터 2.2초 동안 `localRotation`을 "위 = 월드 위, 앞(+Z) = 카메라 쪽"으로, 크기를 0.3 → 0.42로 부드럽게 바꾸고 끝에 `AccessoryRig.TrySetTransform`으로 확정 (규약 값에 남아 S2-5 보내기에 들어감).
- 완료 창 미리보기에 선택된 장식의 기즈모 고리가 함께 찍히므로, 완료 전에 색칠 모드로 돌아간다.

## Quest 녹화

- 기본: Quest 메뉴의 "녹화"(한쪽 눈 화면 저장) → USB로 `adb pull /sdcard/Oculus/VideoShots/ Builds/Video/raw/` → 필요한 부분을 잘라 `clips/S{장면}.mp4`로.
- `scrcpy --no-audio --record=Builds\Video\raw\quest.mp4`는 실시간 미러 녹화. Quest 화면은 두 눈이 나란히 나오므로 ffmpeg `crop`으로 한쪽만 잘라 쓴다 (자를 값은 기기마다 확인, 이 저장소에서 아직 시험 안 함).

## 실사

헤드셋 쓰기·의자(S3-1)는 사람이 찍는다. S3-1(2026-11-17): 원본 `Builds/Video/shots/S3-1_Wear.mp4`(14.5초, 뒷모습)를 소리 빼고 `setpts=PTS*17.25/14.464`로 대사 길이에 맞춰 늦춰 `clips/S3-1.mp4` (의자 도는 부분이 "몸을 돌리세요"에 맞음). (S1-7·S2-6·S3-9는 그림으로 대신함) 얼굴이 나오면 촬영 동의.
