@echo off
title Byakko Bot
if not exist ByakkoBot.exe (
  echo Compilando el bot una sola vez...
  call build.cmd
)
set BYAKKO_URL=http://127.0.0.1:5001
ByakkoBot.exe
pause
