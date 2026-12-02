@echo off
title Warden - bot autonomo
cd /d "%~dp0"
if not exist Warden.exe (
  echo Compilando el warden una sola vez...
  call build.cmd
)
if not "%~1"=="" goto run
set /p MISION="Mision del jefe> "
if "%MISION%"=="" goto fin
Warden.exe -m "%MISION%"
goto fin
:run
Warden.exe %*
:fin
pause
