@echo off
setlocal
cd /d "%~dp0"
chcp 65001 >nul
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "QT=검사_배경_%RANDOM%_%RANDOM%"
if exist "%QT%" exit /b 2
mkdir "%QT%"
if errorlevel 1 exit /b 2
"%CSC%" -nologo -platform:x64 -target:exe -codepage:65001 -langversion:5 -main:SceneTests -r:System.IO.Compression.dll -r:System.IO.Compression.FileSystem.dll -r:System.Runtime.Serialization.dll -r:System.Web.Extensions.dll -r:System.Security.dll -r:System.Drawing.dll -r:System.Windows.Forms.dll "-resource:launcher\dungeon.png,dungeon.png" "-resource:launcher\raid.png,raid.png" "-resource:launcher\brand-ko.png,brand-ko.png" "-out:%QT%\SceneTests.exe" launcher\*.cs setup\*.cs patch\*.cs tools\SceneTests.cs
if errorlevel 1 (pause & exit /b 1)
"%QT%\SceneTests.exe"
set "R=%ERRORLEVEL%"
pause
exit /b %R%
