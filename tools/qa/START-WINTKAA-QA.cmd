@echo off
setlocal
title WinTkaa - Automatic QA
powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0Test-WinTkaa.ps1"
set "WINTKAA_QA_EXIT=%ERRORLEVEL%"
if not defined CI pause
exit /b %WINTKAA_QA_EXIT%
