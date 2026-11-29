@echo off
title Prose Build Script
echo ====================================
echo      Prose Build Script
echo ====================================
echo.
echo Select build option:
echo 1. Build Stand-Alone (Single executable)
echo 2. Build Normal Development (bin\Release)
echo 3. Exit
echo.
set /p choice="Enter your choice (1-3): "

if "%choice%"=="1" goto standalone
if "%choice%"=="2" goto normal
if "%choice%"=="3" goto end
echo Invalid choice. Exiting.
goto end

:standalone
cls
echo.
echo ====================================
echo   Building Stand-Alone Version...
echo ====================================
echo.

if not exist "stand-alone" mkdir "stand-alone"

dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o "stand-alone"

if %errorlevel% equ 0 (
    echo.
    echo ====================================
    echo Stand-Alone Build Successful!
    echo ====================================
    echo Output location: stand-alone\prose.exe
    echo.
) else (
    echo.
    echo ====================================
    echo Stand-Alone Build Failed!
    echo ====================================
    echo.
)
goto end

:normal
echo.
echo ====================================
echo Building Normal Development Version...
echo ====================================
echo.

dotnet build -c Release

if %errorlevel% equ 0 (
    echo.
    echo ====================================
    echo Normal Build Successful!
    echo ====================================
    echo Output location: bin\Release\net8.0-windows\prose.exe
    echo.
) else (
    echo.
    echo ====================================
    echo Normal Build Failed!
    echo ====================================
    echo.
)
goto end

:end
echo Application Exited, press any key to exit.
pause >nul
exit /b
