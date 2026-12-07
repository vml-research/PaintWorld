# 녹화 전후 정리용: 인자로 받은 Unity 화면 좌표 "x,y"를 차례로 누른다. 예) click.ps1 "1090,53" "62,703"
Add-Type -Path "$PSScriptRoot\Drv.cs"
$p = Get-Process Unity | Where-Object { $_.MainWindowTitle -like "*3D_Paninting*" } | Select-Object -First 1
(New-Object -ComObject WScript.Shell).AppActivate($p.Id) | Out-Null; Start-Sleep -Milliseconds 300
[Drv]::Begin(); [Drv]::Jump(1150, 420)
foreach ($b in $args) { $xy = $b -split ','; [Drv]::Click([double]$xy[0], [double]$xy[1], 250); Start-Sleep -Milliseconds 400 }
[Drv]::Move(1150, 420, 200); "ok"
