@echo off
setlocal
title WinTkaa M05 - Taskbar inspection
powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0Collect-M05Inspection.ps1" -CorePath "%~dp0WinTkaa.Core.exe"
set "WINTKAA_QA_EXIT=%ERRORLEVEL%"
if not defined CI pause
exit /b %WINTKAA_QA_EXIT%
