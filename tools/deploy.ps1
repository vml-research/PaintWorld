<#
.SYNOPSIS
  adb로 연결된 모든 Quest에 APK를 병렬 설치하고, 선택적으로 config.json을 push한다.

.EXAMPLE
  .\tools\deploy.ps1
  .\tools\deploy.ps1 -Config .\config.json
  .\tools\deploy.ps1 -Serial 1WMHH000000000 -ConfigOnly -Config .\config.json
#>
param(
    [string]$Apk = "Builds/Quest/app.apk",
    [string]$Config = "",
    [string]$Serial = "",
    [string]$Package = "com.jobexperience.world",
    [string]$Adb = "",
    [switch]$ConfigOnly
)

$ErrorActionPreference = "Stop"

# adb 찾기: -Adb 인자 → PATH → 이 프로젝트 버전 Unity에 포함된 adb → 설치된 아무 Unity의 adb
function Find-Adb {
    if ($Adb) { return $Adb }
    $cmd = Get-Command adb -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }

    $hub = Join-Path $env:ProgramFiles "Unity\Hub\Editor"
    $suffix = "Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe"
    $versionFile = Join-Path $PSScriptRoot "..\ProjectSettings\ProjectVersion.txt"
    if (Test-Path $versionFile) {
        $version = ((Get-Content $versionFile | Select-Object -First 1) -replace "^m_EditorVersion:\s*", "").Trim()
        $candidate = Join-Path $hub "$version\$suffix"
        if (Test-Path $candidate) { return $candidate }
    }
    $any = Get-ChildItem $hub -Directory -ErrorAction SilentlyContinue |
        Sort-Object Name -Descending |
        ForEach-Object { Join-Path $_.FullName $suffix } |
        Where-Object { Test-Path $_ } |
        Select-Object -First 1
    return $any
}

$adbPath = Find-Adb
if (-not $adbPath -or -not (Test-Path $adbPath)) {
    Write-Host "adb를 찾을 수 없습니다. platform-tools를 PATH에 추가하거나 -Adb 로 경로를 지정하세요." -ForegroundColor Red
    exit 1
}
Write-Host "adb: $adbPath"

if (-not $ConfigOnly -and -not (Test-Path $Apk)) {
    Write-Host "APK가 없습니다: $Apk (먼저 Tools/Build/Build Quest)" -ForegroundColor Red
    exit 1
}

if ($Config -and -not (Test-Path $Config)) {
    Write-Host "config 파일이 없습니다: $Config" -ForegroundColor Red
    exit 1
}

if ($ConfigOnly -and -not $Config) {
    Write-Host "-ConfigOnly 에는 -Config 가 필요합니다." -ForegroundColor Red
    exit 1
}

$apkPath = if ($ConfigOnly) { "" } else { (Resolve-Path $Apk).Path }
$configPath = if ($Config) { (Resolve-Path $Config).Path } else { "" }
$remoteConfig = "/sdcard/Android/data/$Package/files/config.json"

# adb devices 출력: "<serial>\t<state>"
$results = [ordered]@{}
$targets = @()
foreach ($line in (& $adbPath devices) | Select-Object -Skip 1) {
    if ($line -notmatch "^(\S+)\s+(\S+)") { continue }
    $id = $Matches[1]; $state = $Matches[2]
    if ($Serial -and $id -ne $Serial) { continue }

    if ($state -eq "device") {
        $targets += $id
    } else {
        $results[$id] = "실패: 상태 '$state' (USB 디버깅 허용 확인)"
    }
}

if ($targets.Count -eq 0 -and $results.Count -eq 0) {
    Write-Host "연결된 기기가 없습니다." -ForegroundColor Yellow
    exit 1
}

Write-Host "대상 기기 $($targets.Count)대: $($targets -join ', ')"

$jobs = foreach ($id in $targets) {
    Start-Job -Name $id -ArgumentList $adbPath, $id, $apkPath, $configPath, $remoteConfig, $Package -ScriptBlock {
        param($adb, $id, $apkPath, $configPath, $remoteConfig, $package)

        # adb 출력(stderr 포함)을 문자열로. PS 5.1은 stderr 줄을 ErrorRecord로 감싸 메시지가 사라진다.
        function Invoke-Adb {
            (& $adb -s $id @args 2>&1 | ForEach-Object {
                if ($_ -is [System.Management.Automation.ErrorRecord]) { $_.Exception.Message } else { "$_" }
            }) -join "`n"
        }

        if ($apkPath) {
            $out = Invoke-Adb install -r $apkPath
            # 서명이 다르거나(디버그 ↔ 릴리스 키) 더 높은 버전이 깔려 있으면 지우고 다시 설치한다.
            # 지우면 기기의 config.json도 사라지므로, -Config가 없으면 기존 것을 받아 두었다가 되돌린다.
            if ($out -match "INSTALL_FAILED_UPDATE_INCOMPATIBLE|INSTALL_FAILED_VERSION_DOWNGRADE") {
                if (-not $configPath) {
                    $backup = Join-Path $env:TEMP "deploy_config_$id.json"
                    Remove-Item $backup -ErrorAction SilentlyContinue
                    Invoke-Adb pull $remoteConfig $backup | Out-Null
                    if (Test-Path $backup) { $configPath = $backup }
                }
                Invoke-Adb uninstall $package | Out-Null
                $out = Invoke-Adb install -r $apkPath
            }
            if ($out -notmatch "(?m)^Success") {
                return "실패: install - $(($out -split "`n" | Where-Object { $_.Trim() } | Select-Object -Last 1))"
            }
        }

        if ($configPath) {
            # 앱을 한 번도 실행하지 않았으면 files 폴더가 없으므로 먼저 만든다.
            Invoke-Adb shell mkdir -p ($remoteConfig -replace "/[^/]+$", "") | Out-Null
            $out = Invoke-Adb push $configPath $remoteConfig
            if ($out -notmatch "pushed") {
                return "실패: config push - $(($out -split "`n" | Where-Object { $_.Trim() } | Select-Object -Last 1))"
            }
        }

        return "성공"
    }
}

if ($jobs) {
    $jobs | Wait-Job | Out-Null
    foreach ($job in $jobs) {
        $result = Receive-Job $job -ErrorAction SilentlyContinue
        $results[$job.Name] = if ($result) { ($result | Select-Object -Last 1) } else { "실패: 결과 없음" }
        Remove-Job $job
    }
}

Write-Host ""
Write-Host "===== 배포 결과 ====="
$failed = 0
foreach ($id in $results.Keys) {
    $r = $results[$id]
    if ($r -eq "성공") {
        Write-Host ("{0,-24} {1}" -f $id, $r) -ForegroundColor Green
    } else {
        $failed++
        Write-Host ("{0,-24} {1}" -f $id, $r) -ForegroundColor Red
    }
}
Write-Host "성공 $($results.Count - $failed) / 전체 $($results.Count)"

exit $failed
