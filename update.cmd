@echo off
chcp 65001 >nul
setlocal
cd /d "%~dp0"

set PENDING=
if exist "KeyFlow.pending.exe" set PENDING=KeyFlow.pending.exe
if "%PENDING%"=="" if exist "KeyFlow.next.exe" set PENDING=KeyFlow.next.exe
if "%PENDING%"=="" if exist "KeyFlow.new.exe" set PENDING=KeyFlow.new.exe

if "%PENDING%"=="" (
  echo [x] 没有找到待更新的 exe（KeyFlow.pending.exe / .next / .new）。
  pause
  exit /b 1
)

echo 待更新文件: %PENDING%
echo 正在等待旧版退出...
:wait
tasklist /fi "imagename eq KeyFlow.exe" 2>nul | find /i "KeyFlow.exe" >nul
tasklist /fi "imagename eq KeyFlow.new.exe" 2>nul | find /i "KeyFlow.new.exe" >nul
if not errorlevel 1 (
  echo     旧版还在运行：按 Ctrl+Alt+Q 退出，或点悬浮窗右上角小圆点选「退出」。
  timeout /t 2 >nul
  goto wait
)
tasklist /fi "imagename eq KeyFlow.pending.exe" 2>nul | find /i "KeyFlow.pending.exe" >nul
if not errorlevel 1 (
  echo     旧版还在运行（pending 副本）：按 Ctrl+Alt+Q 退出。
  timeout /t 2 >nul
  goto wait
)

echo 正在替换文件...
del /f /q "KeyFlow.exe" >nul 2>nul
move /y "%PENDING%" "KeyFlow.exe" >nul
if not exist "KeyFlow.exe" (
  echo [x] 替换失败，请手动把 %PENDING% 改名为 KeyFlow.exe。
  pause
  exit /b 1
)

echo 已更新，正在启动（会弹管理员授权，因为要接收提权窗口的按键）...
start "" "KeyFlow.exe"
timeout /t 2 >nul
exit /b 0
