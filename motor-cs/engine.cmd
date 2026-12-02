@echo off
title BYAKKO ENGINE
cd /d "%~dp0"
if not exist Engine.exe (
  echo Compilando el engine una sola vez...
  call build.cmd
)
Engine.exe %*
pause
