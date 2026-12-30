# Runs the compiled live test executable elevated and writes its output to a log file.
param([string]$Exe = (Join-Path $env:TEMP 'gz-test2\live.exe'))
# Do not let a -ExecutionPolicy Bypass launch of this script leak into the child PowerShell processes.
Remove-Item Env:PSExecutionPolicyPreference -ErrorAction SilentlyContinue
$log = [System.IO.Path]::ChangeExtension($Exe, '.log')
& $Exe *> $log
$code = $LASTEXITCODE
Add-Content -Path $log -Value ("LIVE_EXIT=" + $code)
Get-Content $log
exit $code
