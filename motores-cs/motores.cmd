@echo off
title Motores - musculo nativo
cd /d "%~dp0"
if not exist Motores.exe (
  echo Compilando el gestor una sola vez...
  call build.cmd
)
Motores.exe %*
pause
