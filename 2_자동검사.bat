@echo off
setlocal
cd /d "%~dp0"
chcp 65001 >nul
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" (echo .NET Framework x64 required & pause & exit /b 1)
set "ROOT=%~1"
if not defined ROOT set /p "ROOT=설치된 MOPPREMIUM 폴더를 입력하세요  "
set "ROOT=%ROOT:"=%"
if not exist "%ROOT%\Repack\worldserver_patched.exe" (echo 서버 폴더를 확인하세요. & pause & exit /b 2)
if not exist "완성\판다리아 통합 런처.exe" (echo 1_빌드.bat를 먼저 실행하세요. & pause & exit /b 3)
set "QT=검사_%RANDOM%_%RANDOM%"
if exist "%QT%" (echo 다시 시도하세요. & exit /b 4)
mkdir "%QT%"
"%CSC%" -nologo -platform:x64 -target:exe -codepage:65001 -langversion:5 -main:LauncherTests -r:System.Drawing.dll -r:System.Windows.Forms.dll -r:System.IO.Compression.dll -r:System.IO.Compression.FileSystem.dll -r:System.Runtime.Serialization.dll -r:System.Web.Extensions.dll -r:System.Security.dll "-out:%QT%\LauncherTests.exe" launcher\*.cs setup\*.cs patch\*.cs tools\LauncherTests.cs
if errorlevel 1 (pause & exit /b 5)
"%QT%\LauncherTests.exe" "%QT%\실험" "%ROOT%" "%CD%\완성"
set "R=%ERRORLEVEL%"
pause
exit /b %R%
