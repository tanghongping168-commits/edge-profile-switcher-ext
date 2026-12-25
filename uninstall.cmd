@echo off
setlocal
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0install.ps1" -Uninstall
set "workbuddy_uninstall_result=%errorlevel%"
pause
exit /b %workbuddy_uninstall_result%
