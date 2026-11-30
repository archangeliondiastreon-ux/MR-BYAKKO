@echo off
title Obrero - bot autonomo
cd /d "%~dp0"
if not exist Obrero.exe (
  echo Compilando el obrero una sola vez...
  call build.cmd
)
if not "%~1"=="" goto run
set /p MISION="Mision del jefe> "
if "%MISION%"=="" goto fin
Obrero.exe -m "%MISION%"
goto fin
:run
Obrero.exe %*
:fin
pause
