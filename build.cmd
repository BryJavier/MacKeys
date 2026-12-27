@echo off
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0build.ps1"
if errorlevel 1 (
    echo.
    echo Build failed. If MacKeys is running, right-click its icon, choose Exit, and try again.
) else (
    echo.
    echo Done! Now double-click MacKeys.exe
)
pause
