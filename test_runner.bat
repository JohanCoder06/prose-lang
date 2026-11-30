@echo off
setlocal
title Prose Test Runner
set "POWERSHELL=%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe"
"%POWERSHELL%" -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0test_runner.ps1"
exit /b %ERRORLEVEL%
