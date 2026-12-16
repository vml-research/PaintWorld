# 서버 PC 업데이트 zip 만들기 + Taildrop 전송 (지시서 058). A PC 관제 앱 [서버 관리]에 "새 업데이트"로 뜬다.
# 쓰기 전: 게임 서버·Windows 클라이언트(Unity Tools/Build), 색칠 앱, 런처(build.ps1)를 필요한 만큼 빌드해 둔다.
#   .\tools\push_server_update.ps1               # 만들고 A PC로 보냄
#   .\tools\push_server_update.ps1 -NoSend       # 만들기만
#   .\tools\push_server_update.ps1 -NoGameServer # 게임 서버(관제 앱) 빼고
param(
    [string]$Target = 'desktop-tmgig9s',
    [switch]$NoSend,
    [switch]$NoGameServer
)
$ErrorActionPreference = 'Stop'
$pw = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$pt = (Resolve-Path (Join-Path $pw '..\3D_Paninting')).Path
$stamp = Get-Date -Format 'yyyyMMdd-HHmm'
$work = Join-Path $env:TEMP "pw-dist-$stamp"
$stage = Join-Path $work 'PaintWorldServer'
Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue

# (원본, zip 안 경로, 제외 폴더, 제외 파일) — 구조는 A PC PaintWorldServer와 같다
$items = @(
    @{ From = "$pw\Builds\WindowsClient"; To = 'PaintWorld\Builds\WindowsClient'; XD = @('*_DoNotShip'); XF = @('*.log') },
    @{ From = "$pt\Server"; To = '3D_Paninting\Server'; XD = @('data', '.venv', '__pycache__', '.pytest_cache'); XF = @() },
    @{ From = "$pt\Builds\PaintApp"; To = '3D_Paninting\Builds\PaintApp'; XD = @('Backups', '*_DoNotShip'); XF = @('*.log') },
    @{ From = "$pt\Builds\Launcher"; To = '3D_Paninting\Builds\Launcher'; XD = @(); XF = @() }
)
if (-not $NoGameServer) {
    $items += @{ From = "$pw\Builds\Server"; To = 'GameServer'; XD = @('*_DoNotShip', 'Logs'); XF = @('*.log') }
}
$included = @()
foreach ($i in $items) {
    if (-not (Test-Path -LiteralPath $i.From)) { Write-Warning "없어서 뺍니다: $($i.From)"; continue }
    $rc = @($i.From, (Join-Path $stage $i.To), '/E', '/NFL', '/NDL', '/NJH', '/NJS', '/NP')
    if ($i.XD.Count) { $rc += '/XD'; $rc += $i.XD }
    if ($i.XF.Count) { $rc += '/XF'; $rc += $i.XF }
    robocopy @rc | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "복사 실패 ($LASTEXITCODE): $($i.From)" }
    $included += $i.To
}
robocopy "$pt\Contract" (Join-Path $stage '3D_Paninting\Contract') item_ids.json /NFL /NDL /NJH /NJS | Out-Null
if ($LASTEXITCODE -ge 8) { throw 'Contract/item_ids.json 복사 실패' }
$included += '3D_Paninting\Contract'

function Commit($dir) {
    $head = (& git -C $dir rev-parse --short HEAD).Trim()
    $dirty = [bool](& git -C $dir status --porcelain)
    if ($dirty) { "$head+" } else { $head }
}
$info = [ordered]@{
    createdAt = (Get-Date).ToString('yyyy-MM-ddTHH:mm:ss')
    paintWorld = Commit $pw
    paninting = Commit $pt
    parts = $included
}
$utf8 = New-Object System.Text.UTF8Encoding $false
[IO.File]::WriteAllText((Join-Path $stage 'update-info.json'), ($info | ConvertTo-Json), $utf8)

$dist = Join-Path $pw 'Builds\Dist'
New-Item -ItemType Directory -Force -Path $dist | Out-Null
$name = "PaintWorldServer_update_$stamp"
# Compress-Archive 대신 Python: 한글 파일 이름(서버_관제.bat)이 깨지지 않게
& python -c "import shutil,sys; shutil.make_archive(sys.argv[1], 'zip', sys.argv[2], 'PaintWorldServer')" (Join-Path $dist $name) $work
if ($LASTEXITCODE -ne 0) { throw 'zip 만들기 실패' }
Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
$zip = Join-Path $dist "$name.zip"

# 빠지면 안 되는 것·들어가면 안 되는 것 검사
$check = @'
import sys, zipfile
names = zipfile.ZipFile(sys.argv[1]).namelist()
bad = [n for n in names if '/Server/data/' in n or '/.venv/' in n or n.endswith('.pem') or '_DoNotShip/' in n]
need = ['PaintWorldServer/update-info.json', 'PaintWorldServer/3D_Paninting/Server/main.py']
missing = [n for n in need if n not in names]
if bad or missing:
    print('bad', bad[:5], 'missing', missing); sys.exit(1)
print(len(names), 'files')
'@
& python -c $check $zip
if ($LASTEXITCODE -ne 0) { throw "zip 검사 실패: $zip" }
Write-Host ("만듦: {0} ({1:N1} MB) · {2}" -f $zip, ((Get-Item $zip).Length / 1MB), ($included -join ', '))
Write-Host ("커밋: PaintWorld {0} · 3D_Paninting {1} (+ = 커밋 안 한 변경 포함)" -f $info.paintWorld, $info.paninting)

if (-not $NoSend) {
    & tailscale file cp $zip "${Target}:"
    if ($LASTEXITCODE -ne 0) { throw "Taildrop 전송 실패 ($LASTEXITCODE)" }
    Write-Host "보냄 → $Target. A PC 관제 앱 [서버 관리]에서 [업데이트 적용]을 누르세요." -ForegroundColor Green
}
