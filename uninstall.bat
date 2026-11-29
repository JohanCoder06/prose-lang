@echo off
setlocal
title Prose Uninstaller
set "POWERSHELL=%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe"
if not exist "%POWERSHELL%" (
    echo ERROR: Windows PowerShell 5.1 could not be found.
    pause
    exit /b 1
)
"%POWERSHELL%" -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0installer\install.ps1" -Uninstall
set "PROSE_EXIT=%ERRORLEVEL%"
if not "%PROSE_EXIT%"=="0" (
    echo.
    echo Prose removal did not complete successfully. Review the message above.
    pause
)
exit /b %PROSE_EXIT%
