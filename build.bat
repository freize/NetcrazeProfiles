@echo off
set CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe
"%CSC%" /nologo /target:winexe /optimize+ /platform:anycpu /utf8output ^
  /win32icon:"%~dp0app.ico" ^
  /out:"%~dp0NetcrazeProfiles.exe" ^
  /r:System.Windows.Forms.dll ^
  /r:System.Drawing.dll ^
  /r:System.Net.Http.dll ^
  /r:System.Security.dll ^
  /r:System.Web.Extensions.dll ^
  "%~dp0NetcrazeProfiles.cs"
if errorlevel 1 (
  echo Build FAILED
  exit /b 1
)
echo Build OK: %~dp0NetcrazeProfiles.exe
