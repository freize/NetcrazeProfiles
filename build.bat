@echo off
setlocal
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo Error: .NET Framework 4.x csc.exe not found.
  exit /b 1
)

"%CSC%" /nologo /target:winexe /optimize+ /platform:anycpu /utf8output ^
  /win32icon:"%~dp0app.ico" ^
  /out:"%~dp0NetcrazeProfiles.exe" ^
  /r:System.Windows.Forms.dll ^
  /r:System.Drawing.dll ^
  /r:System.Net.Http.dll ^
  /r:System.Security.dll ^
  /r:System.Web.Extensions.dll ^
  "%~dp0*.cs"
if errorlevel 1 (
  echo Build FAILED
  exit /b 1
)
echo Build OK: %~dp0NetcrazeProfiles.exe
