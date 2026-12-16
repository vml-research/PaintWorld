# 새 서버 PC 네트워크 설정 (IP 고정·포트·방화벽)

서버 역할을 다른 PC로 옮길 때 그 PC에서 따라 하는 문서. 새 PC의 Claude Code·Codex가 이 문서를 읽고 **확인 명령을 실행해 결과를 보고**할 수 있게 썼다.
공유기 관리 화면에서 하는 단계(🙋)는 사람이 하고, 나머지는 에이전트가 실행·확인한다.

## 지금 상태 (2026-11-18 밤, A PC로 이전 완료)

서버는 **A PC**(ASUS 공유기)로 옮겼고, 개발 PC는 **AI 작업기(TRELLIS.2)** 만 맡는다. 두 PC는 다른 공간·다른 공유기라 **Tailscale**로 잇는다.

```
[학생 PC 20대] 학교망 10.50.119.x
      │ HTTP 10.50.119.78:8081 (ASUS 포트포워딩)
      ▼
[ASUS 공유기] WAN 10.50.119.78 ── LAN 192.168.50.0/24 (Wi-Fi ASUS_B4)
      ├─ A PC 192.168.50.100: 게임 서버(서버_관제.bat) + 캐릭터 서버 8081 + Blender 변환
      └─ Quest: serverIp 192.168.50.100 (게임 UDP 7777, HTTP 8081)
A PC ──Tailscale──▶ 개발 PC 100.66.110.115:8090 (WSL TRELLIS 작업기, 사진→3D 후보)
```

| 항목 | 값 |
|---|---|
| **서버 PC (A PC)** | ASUS 공유기, `192.168.50.100` (수동 할당), Tailscale `100.107.231.44` (`desktop-tmgig9s`) |
| ASUS 공유기 | 내부망 `192.168.50.0/24`, 게이트웨이 `192.168.50.1`, Wi-Fi `ASUS_B4`, **WAN(학교망) `10.50.119.78`** (학교 DHCP라 바뀔 수 있음 → 학교 전산실에 고정 요청) |
| ASUS 포트포워딩 | TCP `8081` → `192.168.50.100:8081` (학생 PC 업로드·`/download`용) |
| 학생 PC 20대 | 학교망 `10.50.119.x`, 페인팅 앱 `serverUrl = http://10.50.119.78:8081` (`/download`에서 PC 번호별로 받으면 자동) |
| Quest | ASUS Wi-Fi, `serverIp = 192.168.50.100` (APK 기본값, 2026-11-18 재빌드) |
| **AI 작업기 (개발 PC)** | 이전 서버 PC `192.168.0.9`(ipTIME, WAN `10.50.119.77`), Tailscale `100.66.110.115` (`desktop-e6h34dg`), WSL 미러 모드, TCP `8090` |
| A PC 환경 변수 | `TRELLIS_WORKER_URL=http://100.66.110.115:8090`, `TRELLIS_WORKER_TOKEN=<공유 비밀>` (토큰은 두 PC에만, 저장소에 적지 않음) |
| A PC 환경 변수 (사진 QR, 지시서 031·041) | `EVENT_WIFI_SSID`·`EVENT_WIFI_PASSWORD`(행사 ASUS Wi-Fi, 값은 저장소에 적지 않음), `EVENT_PUBLIC_HOST=192.168.50.100:8081`. 설정 뒤 캐릭터 서버를 새 창에서 다시 켠다. 서버 코드 갱신 뒤 `uv sync`(QR 모듈 `segno`)를 인터넷 되는 동안 한 번 |
| 포트 | TCP `8081` = 캐릭터 서버(HTTP), UDP `7777` = 게임 서버(NGO), TCP `8090` = AI 작업기 |
| 개발 PC 정리 | 캐릭터 서버 끔, ipTIME UPnP 매핑(8081/7777 → `.9`) 삭제 → `10.50.119.77:8081`은 더 이상 응답 안 함 |

아래 0~10단계는 새 서버 PC를 처음 세울 때의 절차다. A PC 이전 때 실제로 한 일과 겪은 문제는 맨 아래 "A PC 이전 기록"에 있다.

## 0. 준비
- 두 저장소를 같은 폴더에 나란히 받는다 (예: `D:\Unity\PaintWorld`, `D:\Unity\3D_Paninting`).
  - VR: `https://github.com/jsea0614/PaintWorld` 브랜치 `feature/title-screen-arena-room`
  - 색칠 앱·서버: `https://github.com/jsea0614/3D_Paninting` `main`
- 서버 PC에는 **Unity가 필요 없다.** Python 3.12 이상 + `uv`, 그리고 빌드된 게임 서버 폴더(`Builds/Server/`, 빌드 PC에서 복사)만 있으면 된다.
- 기존 캐릭터·스캔·사진을 이어 쓰려면 지금 서버 PC의 `3D_Paninting/Server/data/` 폴더를 통째로 복사한다 (Git에 없음).

## 1. 새 PC를 공유기에 연결하고 MAC 확인
가능하면 **유선**으로 연결한다. 유선과 Wi-Fi는 MAC이 다르므로 행사 때 쓸 연결의 MAC을 적는다.

```powershell
Get-NetAdapter | Where-Object Status -eq 'Up' | Format-Table Name, InterfaceDescription, MacAddress, LinkSpeed
ipconfig /all
```
확인: 게이트웨이가 `192.168.50.1`인 어댑터의 `MacAddress`(예: `AA-BB-CC-DD-EE-FF`)를 보고한다.

## 2. 🙋 공유기에서 IP 예약 (ASUS, 등록함)
1. 브라우저로 `http://router.asus.com`(또는 `http://192.168.50.1`) → 로그인.
2. 고급 설정 → LAN → **DHCP 서버** → "DHCP 목록 주변에 수동으로 IP 할당 활성화" = 예.
3. 수동 할당 표에 위 MAC + `192.168.50.100` → + → 적용. (또는 네트워크 맵 → 클라이언트 → 그 PC → MAC and IP 주소 바인딩)

## 3. 새 IP 받기
```powershell
ipconfig /release
ipconfig /renew
Get-NetIPAddress -AddressFamily IPv4 | Where-Object IPAddress -like '192.168.50.*' | Format-Table InterfaceAlias, IPAddress
Test-Connection 192.168.50.1 -Count 2
```
확인: `IPAddress = 192.168.50.100`, 게이트웨이 ping 성공.

## 4. 네트워크 프로필을 "개인"으로 (관리자 PowerShell)
```powershell
Get-NetConnectionProfile
Set-NetConnectionProfile -InterfaceAlias '<위에서 본 어댑터 이름>' -NetworkCategory Private
```
확인: `NetworkCategory : Private`.

## 5. 방화벽 열기 (관리자 PowerShell)
```powershell
New-NetFirewallRule -DisplayName 'PaintWorld HTTP' -Direction Inbound -Protocol TCP -LocalPort 8081 -Action Allow -Profile Any
New-NetFirewallRule -DisplayName 'PaintWorld Game' -Direction Inbound -Protocol UDP -LocalPort 7777 -Action Allow -Profile Any
Get-NetFirewallRule -DisplayName 'PaintWorld*' | Format-Table DisplayName, Enabled, Direction, Action
```
처음 `JobExperienceServer.exe`·`python.exe`를 실행할 때 Windows 방화벽 창이 뜨면 "개인 네트워크" 허용을 누른다.

## 6. 절전 끄기
절전 중 DHCP 임대가 끝나 IP가 바뀐 적이 있다 (2026-11-18).
```powershell
powercfg /change standby-timeout-ac 0
powercfg /change hibernate-timeout-ac 0
powercfg /query SCHEME_CURRENT SUB_SLEEP STANDBYIDLE
```
확인: AC 전원 설정 값 `0x00000000`.

## 7. 포트 연결을 새 PC로 옮기기
학교망 기기(학생 PC 등)가 공유기 바깥 주소로 서버에 들어오게 하는 단계. A PC는 ASUS 수동 포트포워딩(아래 🙋)으로 TCP 8081만 열었다(Quest는 ASUS Wi-Fi에 직접 붙어 7777은 열 필요 없음). UPnP로 할 때는 많은 공유기가 매핑을 "요청한 PC 자신의 IP"로만 허용하므로 **새 PC에서** 실행한다.

```powershell
$m = (New-Object -ComObject HNetCfg.NATUPnP).StaticPortMappingCollection
if ($m -eq $null) { 'UPnP 사용 불가 → 아래 🙋 수동 포트포워드로' } else {
  $m | Format-Table ExternalPort, Protocol, InternalClient, InternalPort, Enabled, Description
  try { $m.Remove(8081, 'TCP') } catch {}
  try { $m.Remove(7777, 'UDP') } catch {}
  $null = $m.Add(8081, 'TCP', 8081, '192.168.50.100', $true, 'PaintWorld HTTP')
  $null = $m.Add(7777, 'UDP', 7777, '192.168.50.100', $true, 'PaintWorld Game')
  $m | Format-Table ExternalPort, Protocol, InternalClient, InternalPort, Enabled, Description
}
```
확인: 8081/TCP·7777/UDP의 `InternalClient = 192.168.50.100`.

🙋 UPnP가 안 되면: ASUS 고급 설정 → WAN → **가상 서버 / 포트 포워딩**에서 TCP 8081, UDP 7777 → `192.168.50.100` 규칙을 만든다. 바깥 주소는 ASUS 네트워크 맵의 WAN IP로 확인한다.

## 8. Quest 주소
Quest가 ASUS Wi-Fi에 직접 붙으면 따로 할 일 없음: APK 기본값이 `192.168.50.100`이고, Quest Devices 창에서 config 칸을 비우고 설치하면 기기에 남은 예전 config.json도 이 값으로 덮어쓴다. 바깥 주소로 들어오게 하려면 그 주소를 넣은 config.json 파일을 골라 설치한다.

## 9. 서버 켜서 확인
```powershell
cd ..\3D_Paninting\Server
uv sync
Start-Process -WindowStyle Minimized uv -ArgumentList 'run','main.py','--port','8081'
# 게임 서버 (빌드 PC에서 복사한 Builds\Server 폴더에서)
Start-Process .\JobExperienceServer.exe -ArgumentList '-batchmode','-nographics','-server','-serverIp','127.0.0.1','-logFile','server.log'
```
```powershell
Invoke-RestMethod http://127.0.0.1:8081/api/health
Invoke-RestMethod http://192.168.50.100:8081/api/health
Invoke-RestMethod http://10.50.119.78:8081/api/health   # ASUS 바깥 주소, 공유기 안에서 실패하면 학교망 PC에서 확인
Get-NetUDPEndpoint -LocalPort 7777
```
확인: health 3개 모두 `status`가 나옴, UDP 7777 리슨.
마지막으로 학생 PC 브라우저에서 `http://10.50.119.78:8081/api/characters`, Quest에서 `http://192.168.50.100:8081/api/characters`가 열리는지, Quest 앱이 접속해 캐릭터가 보이는지 사람이 확인한다.

### 서버 관제 창 (050)

`서버_관제.bat`으로 시작하면 왼쪽에서 게임 서버와 캐릭터 서버 상태, 등록 캐릭터 수, 접속 인원을 확인할 수 있다. 오른쪽은 관전 화면이다. 프로젝터로 보여줄 때는 **Tab**으로 운영 정보를 숨기고, 다시 누르면 열어 둔 탭으로 돌아온다.

| 탭 | 운영 방법 |
|---|---|
| 접속자 | 구역을 눌러 명단을 좁힌다. 별명이 같으면 접속 ID와 캐릭터 번호를 확인한다. [보기]는 한 사람을 따라가고 [관리]에서 구역 이동·퇴장을 한다. **[모두 경기장으로]는 필터와 관계없이** 경기장 밖의 이동 가능 인원을 대상으로 한다. 확인창에서 대상 수를 확인한다. |
| 경기 운영 | 물감 경기의 모드·종료·점수와 미로 기록, 귀신 동작을 관리한다. 조가 바뀔 때만 [코인 초기화]로 모든 PC의 경기 적립분을 지운다. 기본 코인은 유지된다. |
| 서버 관리 | [학생 PC 관리]로 런처 관리 화면, [사진 카드]로 촬영 조·수령 관리 화면을 연다. 다운로드·스캔·캐릭터 목록과 폴더, 서버 주소도 이 탭에 있다. 캐릭터 서버가 [외부 실행 중]이면 관제에서 중지할 수 없다. |
| 로그 | 게임 서버와 캐릭터 서버를 전환한다. 이전 줄을 읽을 때 [자동 스크롤 켜짐]을 눌러 끈다. 다시 켜면 최신 줄로 이동한다. |

접속자 탭에서 **O**로 자동 관전 모드를 바꾸고 **N**으로 다음 사람을 본다. 전체 공지는 최대 60자이며 **Enter** 또는 [보내기]로 전송한다. [최근 공지]에서 마지막 3건을 확인한다. **Esc**는 입력을 끝내거나 확인창을 취소한다. 확인창을 닫은 다음 관전 화면으로 전환할 수 있다.

### 행사 사진 QR 운영 (031·041)

1. A PC에 `EVENT_WIFI_SSID`와 `EVENT_WIFI_PASSWORD`를 모두 설정하고, `EVENT_PUBLIC_HOST`는 휴대폰에서 접속 가능한 호스트와 포트로 지정한다. 미지정 시 LAN IP를 사용한다. 서버 갱신 후 `uv sync`로 segno를 설치하고 서버를 재시작한다.
2. A PC의 [사진 카드] 또는 `http://127.0.0.1:8081/photos/cards`에서 행사를 한 번 발급한다. **인쇄는 선택 사항**이다. 예비 카드가 필요하면 오전·오후 각 20장(A4 각 5쪽)을 인쇄한다.
3. 학생 PC의 색칠 앱을 켜고 관제에서 [새로고침]을 누른다. 설정한 자리 번호와 승인 대기 목록을 대조한다. 학생 PC에서 [내 사진 받기]를 누르면 승인 전에는 6자리 확인 번호가 보인다. 모르는 요청을 해제한 뒤 [대기 중인 PC 일괄 승인]을 누른다. 충돌 시 잘못 설정한 앱을 끄고 해당 자리만 해제한 뒤 올바른 PC에서 다시 요청한다. 승인은 행사 동안 유지되며 Windows 사용자 변경이나 앱 설정 초기화 시 재승인이 필요하다.
4. [오전 촬영 시작·전환]을 누른다. 학생은 자기 PC에서 [내 사진 받기] → 조·번호 확인 → 휴대폰 카메라로 ① 행사 Wi-Fi 연결 → ② 내 사진 받기 → 개별 사진 또는 ZIP 저장 → [닫기] 순으로 진행한다. Wi-Fi 설정이 빠지면 담당자가 연결을 도와준다. 사진 QR과 주소는 다른 사람과 공유하지 않는다.
5. **촬영 중지 전에** 학생들이 화면 QR을 열어 사진을 받도록 한다. 중지하면 색칠 앱 QR은 숨겨지고 이미 연 휴대폰 페이지는 수령 종료 전까지 유효하다. 기기별 미전송 0장을 확인하고 카메라 닫기·기기 세션 종료·색칠 앱 `Ctrl+Shift+R` 초기화 후 오후 촬영을 시작한다. 학생은 새 조에서 버튼을 다시 누른다.
6. 양쪽 조의 전송·수령이 끝나면 [수령 종료]를 확인한다. 기존 QR과 업로드가 만료되며 이미 받은 파일과 서버 원본은 남는다. 다음 행사는 다시 발급·승인한다.

`data/photo_sessions.json`에 발급 정보와 현재 조가 저장된다. 재시작·재인쇄 때 보존한다. 사진은 `data/photos/{행사}/{am 또는 pm}/` 아래에 저장하며 기존 미분류 사진은 A PC에서만 관리한다. 발급 정보·카드 PDF·Wi-Fi 값·사진은 Git과 배포 ZIP에서 제외한다. 서버와 기기 앱을 함께 갱신한다.

### 학생 PC 런처 운영 (042·043)

런처는 서버가 **배포 키로 서명해 승인한** 색칠 앱·게임만 받는다. 명령은 모두 A PC `3D_Paninting\Server`에서 한다.

1. **배포 키 (처음 한 번, 빌드 PC):** 2번 `build.ps1`이 공개키가 없으면 키를 자동으로 만든다. 그 뒤 빌드 PC `%USERPROFILE%\.paintworld`의 `launcher-release-key.pem`·`launcher-release-key.public.json` 두 파일을 A PC의 같은 위치로 한 번 복사하고(`tailscale file cp` 등, 승인에 필요), USB 등 오프라인 매체에도 따로 백업한다(저장소·`data/`·배포 zip에 넣지 않는다). 공개키 `3D_Paninting\Launcher\trust\release-public.json`은 커밋한다.
2. **런처 빌드 (빌드 PC, .NET SDK):** `3D_Paninting\Launcher\build.ps1` → `Builds\Launcher`. 서버 PC로 옮길 때 `Builds\Launcher` 폴더째(지문·`launcher-build.json` 포함) 업데이트 zip에 넣는다.
3. **관리자 코드:** 관리자 PowerShell이 아니어도 된다. `$env:LAUNCHER_ADMIN_CODE='네자리 이상'` 후 첫 승인. 이 코드는 학생이 런처 [관리자 설정]을 못 열게 하는 잠금일 뿐 서버 권한이 아니다.
4. **배포:** `uv run python launcher_release.py publish --notes "바뀐 점"`(준비 + 승인 한 번에, 057). 나눠 하려면 `prepare` → `list` → `approve <releaseId>`. 승인할 때마다 `%USERPROFILE%\.paintworld\launcher-backups\r{번호}`에 백업한다. 백업 실패 경고가 나오면 이전 전에 `backup`을 다시 한다.
5. **학생 PC 첫 설치:** `/download`에서 PC 번호 선택(1~20) 또는 직접 입력(1~99) → 파일명 확인 → [런처 받기] → `PaintWorldLauncher_{번호}.exe`를 받아 실행 → 설치 마법사 [서버 연결]에서 서버 주소·PC 번호 확인 → [연결 확인](승인 목록 서명과 파일 해시를 자동 확인, 057부터 손 대조 없음) → [다음] → [설치 옵션]에서 설치 위치(기본 `C:\PaintWorld`, 재부팅 복원 PC는 보존 드라이브)·바탕 화면 바로가기·자동 시작·예전 그림 백업(바탕 화면 `PaintApp\Backups`) 고르고 관리자 코드로 [설치 후 열기]. 받은 파일은 지워도 된다. [다른 다운로드]의 런처·색칠 앱·게임 ZIP에도 선택한 번호가 적용된다. 학생 PC가 `10.50.119.78`로 받으면 런처도 그 주소를 쓴다.
   - **학생 PC의 [관리자 설정]** → [연결 및 시작]에서 주소·번호를 바꾼다. 자동 시작은 누르는 즉시 적용된다. [앱 관리]에서 앱을 선택해 버전·검사·복구를 확인한다. [저장 위치 및 백업]에서 위치 변경·백업 가져오기·바로가기를 관리한다. [진단 정보]에서 런처 코드·설치 ID·로그를 확인한다.
6. **관리 모드 (선택):** A PC 브라우저 `http://127.0.0.1:8081/launcher/manage` → [설정] → [관리 모드 켜기] → [배포 관리] → [배포 준비] 또는 CLI 후보로 [배포 승인]. 학생 PC 런처는 바로 등록·승인된다(057). 같은 번호가 이미 접속 중이면 "번호 중복 대기" → 상세 정보에서 [이 설치로 바꾸기]·[연결 해제]. **서버 주소 원격 변경:** [PC 현황]에서 PC 선택 → [선택 서버 주소 바꾸기] → 새 주소(예: ASUS 바깥 주소가 바뀌었을 때). 런처는 새 서버가 같은 배포 키로 서명한 승인 목록(번호가 낮지 않음)을 줄 때만 옮기고, 실패하면 지금 주소를 유지하며 이유를 상세 정보에 보인다. 새 주소가 다른 PC면 먼저 7번(서버 PC 이전)으로 배포 이력을 옮기고 관리 모드를 켠다. 이후 [PC 현황]에서 업데이트(동시 4대, 설정에서 1~20), 체험 단계(준비/색칠/게임/자유), [행사 버전 고정]을 관리한다. 목록 맨 위 체크 상자는 현재 보이는 대상 중 중복 없는 번호만 선택한다. 필터로 숨긴 PC는 선택에서 빠진다. [전체 업데이트]와 [실패 전체 재시도]는 필터와 무관하다. 관리 모드 런처는 창을 닫아도 트레이에서 보고를 계속하고, [런처 종료]는 [관리자 설정] 안에 있다. 꺼진 PC는 원격으로 켤 수 없다.
7. **서버 PC 이전:** 이전 서버에서 승인을 멈추고 `uv run python launcher_release.py backup` → 백업 폴더와 배포 개인키를 새 서버 `%USERPROFILE%\.paintworld`로 옮긴다 → `restore <백업 폴더>`(같은 키 지문·서명·파일 해시를 확인, 더 큰 번호가 이미 있으면 거부) → `verify`. 새 승인은 이전 최대 번호보다 크게 나간다. 관리 모드였다면 새 서버에서 관리 키를 다시 만들고([관리 모드 켜기]) 새로 승인한다.
8. **런처 자기 업데이트가 멈췄을 때:** 런처는 새 EXE가 30초 안에 뜨지 않으면 스스로 되돌린다. 교체 도중 PC가 꺼져 `PaintWorldLauncher.exe`가 없으면 같은 폴더의 `PaintWorldLauncher.exe.old`를 `PaintWorldLauncher.exe`로 이름을 바꿔 실행한다(설정·설치 ID·그림 백업은 그대로).
9. **로그:** 런처 경고·오류는 `data/logs/launcher-{PC번호}.log`로 모인다. PC 쪽 원본은 런처 폴더 `logs\launcher.log`.

배포 zip(새 설치용·`PaintWorldServer_update.zip`)에서 `Server/data/`(특히 `data/launcher/` = 승인 이력·관리 키·기기 등록), `%USERPROFILE%\.paintworld`, `Launcher/bin`·`obj`는 뺀다.

## 10. 끝나면
- 이전 서버 PC(`192.168.0.9`)의 서버는 끈다 (같은 데이터를 두 곳에서 받지 않게).
- 결과(새 MAC, IP, 매핑 표, health 결과)를 `docs/BOARD.md` 인계 기록에 남기고, 위 "지금 상태" 표를 새 값으로 고친다.

## 문제가 생기면
| 증상 | 확인 |
|---|---|
| IP가 `192.168.50.100`이 아님 | 예약한 MAC이 실제 연결 어댑터(유선/Wi-Fi)와 같은지, `ipconfig /renew` 다시 |
| 내부(`192.168.50.100`)는 되는데 바깥 주소 안 됨 | 7단계 매핑 대상, 공유기 재시작 뒤 UPnP 매핑이 남았는지 |
| 바깥 주소 자체가 바뀜 | ASUS 네트워크 맵의 WAN IP → 학생 PC 페인팅 앱 `config.json`의 `serverUrl` 바꾸기(또는 `/download`에서 다시 받기) |
| 캐릭터 서버가 켜지자마자 꺼짐(관제 앱에서 1분에 3번 → 멈춤) | `3D_Paninting\Server`에서 `uv run main.py --port 8081`로 직접 실행해 오류 확인. `Contract\item_ids.json` 없음 → 그 파일 복사(서버가 시작할 때 읽음) |
| 관제 앱 "Python 가상환경(.venv)도 uv도 없어요", [최초 설치]도 실패 | `winget install --id astral-sh.uv -e` → **새** PowerShell 창에서 `uv sync` → 같은 창에서 `서버_관제.bat` (`setx`·새 설치는 새 창에만 적용) |
| 스캔 변환 실패 | Blender 필요(A PC). `winget install --id BlenderFoundation.Blender -e --version 5.2.3` (최신 5.3을 받으면 기본 경로가 달라 `BLENDER` 환경 변수 필요) |
| Quest에 캐릭터가 안 뜸 | 기기 `config.json`에 예전 주소가 남음: `adb shell cat /sdcard/Android/data/com.jobexperience.world/files/config.json` → `serverIp`를 `192.168.50.100`으로 push 후 앱 재시작 |
| 사진 업로드 503 / 작업기 연결 안 됨 | A PC `http://127.0.0.1:8081/api/scans/worker`: `configured:false` = 환경 변수 미적용, `ok:false` = 작업기 꺼짐·Tailscale·방화벽 |
| HTTP는 되는데 게임 접속 안 됨 | `Get-NetUDPEndpoint -LocalPort 7777`, 방화벽 UDP 규칙, 게임 서버 `server.log` |

## A PC 이전 기록 (2026-11-18)

### 서버 묶음 (`Builds/Dist/PaintWorldServer.zip`)
- 구조: `PaintWorldServer/GameServer/`(게임 서버 빌드 + `서버_관제.bat`·`서버_실행.bat`) 옆에 `PaintWorldServer/3D_Paninting/Server/`(캐릭터 서버 + data). 관제 앱이 exe 기준 `../3D_Paninting/Server`를 찾아 캐릭터 서버를 자동 시작한다.
- **빠진 파일:** `3D_Paninting/Contract/item_ids.json`이 없어 캐릭터 서버가 시작하자마자 꺼졌다 → A PC에 손으로 넣음. zip(`Builds/Dist/`, `3D_Paninting/Server/data/share/`)에는 그날 추가함. zip을 새로 만들 때도 `Contract/item_ids.json`을 넣을 것.
- `서버_실행.bat`(헤드리스)은 관제 패널이 없어 캐릭터 서버를 켜지 않는다. 운영은 `서버_관제.bat`.
- **업데이트 (2026-12-16부터, 058):** 개발 PC `tools/push_server_update.ps1` → A PC 관제 앱 [서버 관리] → [업데이트 적용] (절차 `docs/release.md` 3단계). 예전 방식(2026-11-20부터): 이미 설치된 서버 PC는 `Builds/Dist/PaintWorldServer_update.zip`(게임 서버 빌드 + 캐릭터 서버 코드 + `Contract/item_ids.json` + 색칠 앱 빌드 `3D_Paninting/Builds/PaintApp`(`Backups/` 제외), **`data/` 없음**)으로 덮어쓴다. 색칠 앱 빌드가 빠지면 캐릭터 서버가 `/download/PaintApp_{n}.zip`을 만들 수 없어 학생 PC가 색칠 앱을 못 받는다(`main.py` `DEFAULT_PAINTAPP_DIR`). 학생 PC 게임(지시서 022)도 같은 방식이라 업데이트 zip에 `PaintWorld/Builds/WindowsClient`(Windows 클라이언트 빌드)를 넣는다(`DEFAULT_GAMECLIENT_DIR`, 없으면 `/download/GameClient_{n}.zip`이 404). 학생 PC는 바깥 주소 `10.50.119.78`로 받으므로 게임도 그 주소로 접속한다 → ASUS 포트포워딩 UDP 7777이 필요하고, 학교망이 UDP를 막는지 학생 PC 1대로 먼저 확인한다. 기존 전체 ZIP(`PaintWorldServer.zip`)에는 개발 PC의 `data/`가 들어 있어 배포하지 않는다. 새 설치용도 발급 정보·카드·사진·비밀값을 제외한 묶음으로 준비한다.
  1. `서버_관제.bat` 창을 닫는다 (실행 중이면 exe를 덮어쓸 수 없다).
  2. zip 맨 위가 `PaintWorldServer/`이므로 `PaintWorldServer` 폴더의 **바로 위 폴더**에 풀고 "덮어쓰기".
  3. `서버_관제.bat`을 다시 켠다. 전달은 Tailscale `tailscale file cp <zip> desktop-tmgig9s:`(A PC는 Taildrop 받은 파일 폴더에서 꺼냄).
- 서버 PC 준비물: `uv`(Python은 uv가 받음), Blender 5.2(스캔 변환). Unity·GPU는 필요 없음.

### 학생 PC → A PC
- 학생 PC는 학교망 `10.50.119.x`라 ASUS 바깥 주소 `10.50.119.78:8081`(ASUS 포트포워딩 TCP 8081 → `.100`)로 들어온다.
- 처음에는 `10.50.119.77`(개발 PC의 ipTIME 바깥 주소, UPnP → 개발 PC)로 보내 캐릭터가 개발 PC에 쌓였다 → 1·3·17번을 A PC에 `POST /api/character`로 다시 올리고(한글 이름은 JSON을 파일로 보내야 안 깨짐), 개발 PC 서버를 끄고 UPnP 매핑을 지웠다.

### AI 작업기 (개발 PC → A PC, Tailscale)
- 두 PC 모두 Tailscale 설치·같은 계정 로그인. 직접 연결이 안 돼 DERP 중계(도쿄, 약 80 ms)로 통신하지만 사진·GLB 전송에는 충분.
- 개발 PC: `%UserProfile%\.wslconfig`에 `[wsl2] networkingMode=mirrored` → WSL이 Tailscale IP를 그대로 씀(portproxy 불필요). 방화벽은 Windows 규칙 `PaintWorld TRELLIS` + Hyper-V 규칙 `PaintWorldTrellis`(TCP 8090, 원격 주소 `100.107.231.44`만), 절전 끔.
- 작업기 실행(개발 PC, 행사 때는 WSL 창에서 직접):
  ```bash
  wsl -d Ubuntu-24.04
  cd ~/TRELLIS.2 && source .venv/bin/activate
  python /mnt/d/Unity/3D_Paninting/Server/worker/trellis_worker.py --host 0.0.0.0 --port 8090 --token '<공유 비밀>'
  ```
- 확인: A PC에서 `curl.exe -H 'X-Worker-Token: <공유 비밀>' http://100.66.110.115:8090/health` → 200, 작업기 로그에 `100.107.231.44 ... 200 OK`. 개발 PC 자신에서 자기 IP로 부르면 방화벽(원격 주소 제한) 때문에 시간 초과가 정상.
- A PC: `setx TRELLIS_WORKER_URL "http://100.66.110.115:8090"`, `setx TRELLIS_WORKER_TOKEN "<공유 비밀>"` 후 새 창에서 `서버_관제.bat`.

### Quest
- 기기 `config.json`이 `192.168.0.10`으로 남아 있어 접속 못 함 → `192.168.50.100`으로 고치고 재시작, 게임 서버 접속(clientId 1) 확인.
- 11-18 19:37 APK는 `192.168.0.100`이 들어 있어 다시 빌드(빌드 IP 자동 적용 끈 상태, `StreamingAssets/config.json` = `192.168.50.100`).
