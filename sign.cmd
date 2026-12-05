@echo off
chcp 65001 >nul
setlocal
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0sign.ps1" %*
if errorlevel 1 (
  echo.
  echo [x] 签名失败，看上面输出。
  pause
  exit /b 1
)
echo.
pause
