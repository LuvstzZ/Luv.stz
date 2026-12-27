@echo off
setlocal
cd /d "%~dp0"

set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo ERROR: .NET Framework 4.x 64-bit C# compiler was not found.
  echo Install the .NET Framework 4.8 Developer Pack or build from a Visual Studio Developer Command Prompt.
  exit /b 1
)

"%CSC%" /nologo /target:winexe /platform:x64 /optimize+ /r:System.Drawing.dll /r:System.Windows.Forms.dll /out:AlmondGlass.exe AlmondGlass.cs
if errorlevel 1 (
  echo Build failed.
  exit /b 1
)

echo.
echo Build succeeded: %CD%\AlmondGlass.exe
if not exist "Almond.png" (
  echo NOTE: Almond.png is required beside AlmondGlass.exe before running the program.
)
