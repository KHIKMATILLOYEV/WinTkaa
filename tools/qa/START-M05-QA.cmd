@echo off
setlocal
title WinTkaa M05 - Taskbar inspection
powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0Collect-M05Inspection.ps1"
set "WINTKAA_QA_EXIT=%ERRORLEVEL%"
pause
exit /b %WINTKAA_QA_EXIT%
