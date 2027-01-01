@echo off
setlocal
cd /d "%~dp0"
chcp 65001 >nul
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "QT=검사_GitHub_%RANDOM%_%RANDOM%"
if exist "%QT%" (echo 새 검사 경로를 만들지 못했습니다. & pause & exit /b 2)
mkdir "%QT%"
"%CSC%" -nologo -platform:x64 -target:exe -codepage:65001 -langversion:5 -main:ReleaseTests -r:System.IO.Compression.dll -r:System.IO.Compression.FileSystem.dll -r:System.Runtime.Serialization.dll -r:System.Web.Extensions.dll -r:System.Security.dll -r:System.Drawing.dll -r:System.Windows.Forms.dll "-resource:launcher\names.txt,names.txt" "-resource:publisher\public.xml,E81.pub" "-resource:setup\World81.tsv,World81.tsv" "-resource:setup\koKR.list,koKR.list" "-resource:setup\Client18414.list,Client18414.list" "-out:%QT%\ReleaseTests.exe" launcher\*.cs setup\*.cs patch\*.cs tools\ReleaseTests.cs tools\StateTests.cs
if errorlevel 1 (pause & exit /b 1)
"%QT%\ReleaseTests.exe" "%CD%\%QT%\공개 릴리즈"
set "R=%ERRORLEVEL%"
pause
exit /b %R%
