@echo off
title BYAKKO EL JUEGO
cd /d "%~dp0"
if not exist Juego.exe (
  echo Compilando el juego una sola vez...
  call build.cmd
)
Juego.exe
pause
