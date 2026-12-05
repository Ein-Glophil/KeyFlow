@echo off
setlocal
set FX=C:\Windows\Microsoft.NET\Framework64\v4.0.30319
set WPF=%FX%\WPF
set HERE=%~dp0

"%FX%\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 ^
  /out:"%HERE%KeyFlow.exe" /win32manifest:"%HERE%app.manifest" ^
  /r:"%FX%\System.dll" /r:"%FX%\System.Core.dll" /r:"%FX%\System.Xaml.dll" ^
  /r:"%FX%\System.Drawing.dll" /r:"%FX%\System.Windows.Forms.dll" ^
  /r:"%WPF%\WindowsBase.dll" /r:"%WPF%\PresentationCore.dll" /r:"%WPF%\PresentationFramework.dll" ^
  "%HERE%src\*.cs"

if errorlevel 1 (
  echo BUILD FAILED
  exit /b 1
)
echo BUILD OK -^> %HERE%KeyFlow.exe
