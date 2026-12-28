@echo off
setlocal
cd /d "%~dp0"
chcp 65001 >nul
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (echo .NET Framework 4 not found & pause & exit /b 1)
"%CSC%" -nologo -codepage:65001 -out:build_tool.exe tools\Build.cs
if errorlevel 1 (pause & exit /b 1)
build_tool.exe "%CSC%"
set "R=%ERRORLEVEL%"
rem Local build utility can be reused.
pause
exit /b %R%
