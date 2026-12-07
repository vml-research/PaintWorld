param([string]$Scene, [double]$Dur, [switch]$Dry)
# 색칠 앱 장면 녹화 (절차: docs/video/README.md "색칠 앱 녹화"): Game 창(1580x884, 바탕화면 170,124)을 gdigrab으로 찍으며 Drv로 마우스·키 입력
$s = $PSScriptRoot
Add-Type -Path "$s\Drv.cs"
$p = Get-Process Unity | Where-Object { $_.MainWindowTitle -like "*3D_Paninting*" } | Select-Object -First 1
(New-Object -ComObject WScript.Shell).AppActivate($p.Id) | Out-Null
Start-Sleep -Milliseconds 400
$raw = [IO.Path]::GetFullPath("$s\..\..\..\Builds\Video\raw\$Scene.mp4")
$ff = $null
if (-not $Dry) {
    $ff = Start-Process ffmpeg -PassThru -WindowStyle Hidden -ArgumentList "-loglevel error -y -f gdigrab -framerate 30 -draw_mouse 1 -offset_x 170 -offset_y 124 -video_size 1580x884 -i desktop -t $($Dur + 1.5) -c:v libx264 -crf 16 -preset veryfast -pix_fmt yuv420p $raw"
    Start-Sleep -Milliseconds 1000   # 앞 1초 여유 (조립 때 잘라냄)
}
[Drv]::Begin()
. "$s\scenes.ps1"
$script:DryStop = $Dry.IsPresent
if (Test-Path "$s\pos.ps1") { . "$s\pos.ps1" }   # 시험 실행으로 잰 좌표
& "Scene_$($Scene -replace '-', '_')"
[Drv]::At($Dur)
if ($ff) { $ff.WaitForExit() }
"끝 $Scene"
