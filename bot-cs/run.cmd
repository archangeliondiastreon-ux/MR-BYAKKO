@echo off
title Byakko Bot
if not exist ByakkoBot.exe (
  echo Primero compilas: build.cmd
  pause & exit /b 1
)
set BYAKKO_URL=http://127.0.0.1:5001
ByakkoBot.exe
pause
