@echo off
rem Builds the game as a Windows app that runs without the Unity editor.
rem The app is Build\Windows\Traffic.exe. Close the project in Unity before running this:
rem Unity will not open one project twice. (With the project open, use the menu instead:
rem Traffic, Build Windows App.)
setlocal
set "PROJECT=%~dp0"
set "VERSION="
for /f "tokens=2" %%v in ('findstr /b "m_EditorVersion:" "%PROJECT%ProjectSettings\ProjectVersion.txt"') do set "VERSION=%%v"
set "UNITY=C:\Program Files\Unity\Hub\Editor\%VERSION%\Editor\Unity.exe"
if not exist "%UNITY%" (
  echo Unity %VERSION% was not found at:
  echo   %UNITY%
  echo Open the project in Unity and choose Traffic, Build Windows App from the menu instead.
  pause
  exit /b 1
)
if not exist "%PROJECT%Build" mkdir "%PROJECT%Build"
echo Building with Unity %VERSION%. This takes a few minutes; the first time, longer.
"%UNITY%" -batchmode -projectPath "%PROJECT%." -buildTarget Win64 -executeMethod Traffic.EditorTools.BuildGame.WindowsFromCommandLine -logFile "%PROJECT%Build\build-log.txt"
if errorlevel 1 (
  echo.
  echo The build failed. The reason is near the end of Build\build-log.txt.
  echo If the project is open in Unity, close it and run this again.
  pause
  exit /b 1
)
echo.
echo Done: Build\Windows\Traffic.exe
start "" "%PROJECT%Build\Windows"
endlocal
