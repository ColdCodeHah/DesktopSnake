@echo off
setlocal
cd /d "%~dp0"
set "fx=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
"%fx%\csc.exe" /nologo /optimize+ /platform:x64 /target:winexe /win32icon:DesktopSnake.ico /win32manifest:app.manifest /out:DesktopSnake.exe Snake.cs
