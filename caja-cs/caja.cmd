@echo off
title BYAKKO CAJA
cd /d "%~dp0"
if not exist Caja.exe (
  echo Compilando la caja una sola vez...
  call build.cmd
)
Caja.exe %*
pause
