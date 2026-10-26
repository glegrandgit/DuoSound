$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '..')
$target = Join-Path $env:TEMP 'DuoSound-Install-Test'
$log = Join-Path $PWD 'artifacts/install.log'
$setup = Start-Process -FilePath 'artifacts/installer/DuoSound-Setup.exe' -ArgumentList @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART',"/DIR=`"$target`"", "/LOG=`"$log`"") -PassThru -Wait
if ($setup.ExitCode -ne 0) { throw "Installation failed: $($setup.ExitCode)" }
if (!(Test-Path "$target/DuoSound.exe")) { throw 'Installed executable missing' }
foreach($file in @('coreclr.dll','hostfxr.dll','hostpolicy.dll','PresentationFramework.dll')) {
    if (!(Test-Path "$target/$file")) { throw "Self-contained dependency missing: $file" }
}
$config = Get-Content "$target/DuoSound.runtimeconfig.json" -Raw | ConvertFrom-Json
if ($config.runtimeOptions.framework -or $config.runtimeOptions.frameworks) { throw 'External framework dependency detected' }
if (!$config.runtimeOptions.includedFrameworks) { throw 'Self-contained runtime declaration missing' }
$shortcut=Join-Path ([Environment]::GetFolderPath('Programs')) 'DuoSound/DuoSound.lnk'
if (!(Test-Path $shortcut)) { throw 'Start Menu shortcut missing' }

$app = Start-Process -FilePath "$target/DuoSound.exe" -ArgumentList "--smoke-test `"$PWD/artifacts/screenshots`"" -PassThru
if (!$app.WaitForExit(30000)) { $app.Kill(); throw 'WPF smoke test timed out' }
if ($app.ExitCode -ne 0) { throw "WPF smoke test failed: $($app.ExitCode)" }
# Verify native PE architecture of both packaged executables, independent of runtime emulation.
foreach($item in @(@('win-x64',0x8664),@('win-arm64',0xAA64))) {
    $bytes=[IO.File]::ReadAllBytes("$PWD/artifacts/publish/$($item[0])/DuoSound.exe")
    $pe=[BitConverter]::ToInt32($bytes,0x3C)
    if([BitConverter]::ToUInt16($bytes,$pe+4) -ne $item[1]) {throw "Incorrect PE machine: $($item[0])"}
}
$uninstall = Start-Process -FilePath "$target/unins000.exe" -ArgumentList '/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART' -PassThru -Wait
if ($uninstall.ExitCode -ne 0) { throw 'Uninstall failed' }
Start-Sleep -Seconds 3
if (Test-Path "$target/DuoSound.exe") { throw 'Executable remained after uninstall' }
@{install='PASS'; wpfStartup='PASS'; uninstall='PASS'; peArchitectures='PASS'; bundledRuntime='PASS'; startMenuShortcut='PASS'; bluetooth='NOT TESTED'; arm64Runtime='NOT TESTED'} | ConvertTo-Json | Set-Content artifacts/installer/verification.json
