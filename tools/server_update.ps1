# 서버 PC 업데이트 적용 (지시서 058). 관제 앱 [업데이트 적용]이 임시 폴더로 복사해 실행한다.
# 관제 앱 종료 대기 → 풀기·검사 → 백업 → 덮어쓰기(data·.venv·Logs 유지) → 실패하면 되돌림 → uv sync → 관제 앱 다시 실행.
# 손으로: powershell -ExecutionPolicy Bypass -File server_update.ps1 -Zip <zip> -Root <PaintWorldServer 폴더>
param(
    [Parameter(Mandatory = $true)][string]$Zip,
    [Parameter(Mandatory = $true)][string]$Root,
    [int]$WaitPid = 0,
    [switch]$NoRestart
)
$ErrorActionPreference = 'Stop'
$Root = (Resolve-Path -LiteralPath $Root).Path
$updates = Join-Path $Root 'Updates'
New-Item -ItemType Directory -Force -Path $updates | Out-Null
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
Start-Transcript -LiteralPath (Join-Path $updates "update-$stamp.log") | Out-Null

# zip 안에서 바꿀 수 있는 폴더. 이 밖의 것(Server/data 등)은 건드리지 않는다.
$parts = @('GameServer', 'PaintWorld\Builds\WindowsClient', '3D_Paninting\Server', '3D_Paninting\Contract',
           '3D_Paninting\Builds\PaintApp', '3D_Paninting\Builds\Launcher')
$keep = @('data', '.venv', 'Logs', '__pycache__', '.pytest_cache', 'Backups')

function Copy-Tree($from, $to) {
    robocopy $from $to /E /NFL /NDL /NJH /NJS /NP /R:2 /W:1 /XD @keep | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "복사 실패 ($LASTEXITCODE): $from → $to" }
}

$staging = Join-Path ([IO.Path]::GetTempPath()) "pwu-$stamp"  # 짧은 경로 (Unity 빌드 파일 이름이 길어 260자 제한에 걸리지 않게)
$backup = Join-Path $updates "backup-$stamp"
$applied = @()
$ok = $false
try {
    if ($WaitPid -gt 0) {
        Write-Host '관제 앱이 꺼지기를 기다리는 중...'
        Wait-Process -Id $WaitPid -Timeout 60 -ErrorAction SilentlyContinue
        if (Get-Process -Id $WaitPid -ErrorAction SilentlyContinue) { throw '관제 앱이 60초 안에 꺼지지 않았습니다.' }
        Start-Sleep -Seconds 2  # 캐릭터 서버(Python)가 끝나는 시간
    }

    Write-Host "풀기: $Zip"
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::ExtractToDirectory($Zip, $staging)
    $src = Join-Path $staging 'PaintWorldServer'
    if (-not (Test-Path -LiteralPath $src)) { throw 'zip 맨 위에 PaintWorldServer 폴더가 없습니다.' }
    if (Test-Path -LiteralPath (Join-Path $src '3D_Paninting\Server\data')) { throw 'zip에 Server\data가 있어 적용하지 않습니다 (학생 데이터를 덮어쓰지 않게).' }
    $present = @($parts | Where-Object { Test-Path -LiteralPath (Join-Path $src $_) })
    if ($present.Count -eq 0) { throw 'zip에 적용할 폴더가 없습니다.' }
    Write-Host ("바꿀 폴더: " + ($present -join ', '))

    Write-Host "백업: $backup"
    foreach ($p in $present) {
        $cur = Join-Path $Root $p
        if (Test-Path -LiteralPath $cur) { Copy-Tree $cur (Join-Path $backup $p) }
    }

    foreach ($p in $present) {
        Write-Host "덮어쓰기: $p"
        $applied += $p
        Copy-Tree (Join-Path $src $p) (Join-Path $Root $p)
    }
    $info = Join-Path $src 'update-info.json'
    if (Test-Path -LiteralPath $info) { Copy-Item -LiteralPath $info -Destination (Join-Path $Root 'update-info.json') -Force }
    $ok = $true

    $server = Join-Path $Root '3D_Paninting\Server'
    if ((Get-Command uv -ErrorAction SilentlyContinue) -and (Test-Path -LiteralPath $server)) {
        Write-Host 'uv sync...'
        Push-Location $server
        try { & uv sync; if ($LASTEXITCODE -ne 0) { Write-Warning "uv sync 실패 ($LASTEXITCODE). 인터넷이 되는 동안 서버 폴더에서 다시 실행하세요." } }
        finally { Pop-Location }
    } else {
        Write-Warning 'uv를 찾지 못해 uv sync를 건너뜁니다.'
    }

    $done = Join-Path $updates 'applied'
    New-Item -ItemType Directory -Force -Path $done | Out-Null
    Move-Item -LiteralPath $Zip -Destination (Join-Path $done (Split-Path $Zip -Leaf)) -Force -ErrorAction SilentlyContinue
    Write-Host '업데이트 완료.' -ForegroundColor Green
}
catch {
    Write-Host "업데이트 실패: $($_.Exception.Message)" -ForegroundColor Red
    if ($applied.Count -gt 0 -and -not $ok) {
        Write-Host '백업으로 되돌리는 중...' -ForegroundColor Yellow
        foreach ($p in $applied) {
            $b = Join-Path $backup $p
            if (Test-Path -LiteralPath $b) { try { Copy-Tree $b (Join-Path $Root $p) } catch { Write-Host $_.Exception.Message -ForegroundColor Red } }
        }
    }
}
finally {
    Remove-Item -LiteralPath $staging -Recurse -Force -ErrorAction SilentlyContinue
    # 백업은 최근 2개만
    Get-ChildItem -LiteralPath $updates -Directory -Filter 'backup-*' | Sort-Object Name -Descending | Select-Object -Skip 2 |
        ForEach-Object { Remove-Item -LiteralPath $_.FullName -Recurse -Force -ErrorAction SilentlyContinue }
    if (-not $NoRestart) {
        $bat = Join-Path $Root 'GameServer\서버_관제.bat'
        if (Test-Path -LiteralPath $bat) {
            Write-Host '관제 앱을 다시 켭니다.'
            Start-Process -FilePath $bat -WorkingDirectory (Split-Path $bat)
        }
    }
    Stop-Transcript | Out-Null
}
if (-not $ok) { Read-Host 'Enter를 누르면 창을 닫습니다' | Out-Null; exit 1 }
Start-Sleep -Seconds 3
