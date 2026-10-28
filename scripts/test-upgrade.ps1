$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '..')
$previous = Join-Path $PWD 'artifacts/previous/DuoSound-Setup.exe'
$expected = 'E5AA610D968C72823D85B0224AB1E7E9C24AE5E31045BB3B8889655985D59C94'
if ((Get-FileHash $previous -Algorithm SHA256).Hash -ne $expected) { throw 'Unexpected previous installer checksum' }
$target = Join-Path $env:TEMP 'DuoSound-Upgrade-Test'
$flags = @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART',"/DIR=`"$target`"")
$old = Start-Process $previous -ArgumentList $flags -Wait -PassThru
if ($old.ExitCode -ne 0) { throw 'Previous version installation failed' }
if ((Get-Item "$target/DuoSound.exe").VersionInfo.FileVersion -ne '0.1.0.0') {throw 'Previous payload version mismatch'}
$folder = Join-Path $env:LOCALAPPDATA 'DuoSound'
New-Item -ItemType Directory -Path $folder -Force | Out-Null
$preferences = '{"First":{"Id":"test-first","Name":"Test"},"Second":{"Id":"test-second","Name":"Test"},"FirstVolume":0.3,"SecondVolume":0.4,"Onboarded":true}'
Set-Content -Path "$folder/settings.json" -Value $preferences -NoNewline
$new = Start-Process 'artifacts/installer/DuoSound-Setup.exe' -ArgumentList $flags -Wait -PassThru
if ($new.ExitCode -ne 0) {throw 'Upgrade installation failed'}
if ((Get-Item "$target/DuoSound.exe").VersionInfo.FileVersion -ne '0.1.1.0') {throw 'Upgraded payload version mismatch'}
if ([IO.File]::ReadAllText("$folder/settings.json") -ne $preferences) {throw 'Preferences changed during upgrade'}
$app = Start-Process "$target/DuoSound.exe" -ArgumentList '--smoke-test' -PassThru
if (!$app.WaitForExit(30000)) { $app.Kill();throw 'Upgraded WPF startup timed out' }
if ($app.ExitCode -ne 0) {throw 'Upgraded WPF startup failed'}
$uninstall = Start-Process "$target/unins000.exe" -ArgumentList '/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART' -Wait -PassThru
if ($uninstall.ExitCode -ne 0) {throw 'Upgraded uninstall failed'}
Start-Sleep -Seconds 3
if (Test-Path "$target/DuoSound.exe") {throw 'Upgraded executable remained after uninstall'}
@{from='0.1.0';to='0.1.1';upgrade='PASS';settingsPreserved='PASS';wpfStartup='PASS';uninstall='PASS';bluetooth='NOT TESTED'} | ConvertTo-Json | Set-Content artifacts/installer/verification-upgrade.json
