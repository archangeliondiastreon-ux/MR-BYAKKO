@echo off
REM Arranca el LAUNCHER; si el exe no existe, lo compila primero.
pushd "%~dp0"
if not exist Launcher.exe call build.cmd
if not exist Launcher.exe (echo No pude compilar Launcher.exe & popd & exit /b 1)
start "" Launcher.exe
popd
