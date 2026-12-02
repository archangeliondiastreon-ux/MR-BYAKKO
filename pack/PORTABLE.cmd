@echo off
title LLMPack - MODO PORTABLE
cd /d "%~dp0"
:menu
cls
echo ==================================================
echo   LLM PACK - MODO PORTABLE (no instala NADA)
echo   Todo vive en esta carpeta: modelos\, engrama
echo   (mem\), registro de chats (chat-log\) y logs.
echo   La base de datos viaja con la carpeta.
echo ==================================================
echo   1) Chat con memoria (engrama + auto-refresh)
echo   2) Chat TURBO (fa + KV q4_0, ultimo giga)
echo   3) Servidor OpenAI-compat (Cline/Kobold)
echo   4) Boss (el Don atiende todas las llamadas)
echo   5) IDE Premium Deluxe
echo   6) Chat web Premium Deluxe (Chrome, 8088)
echo   7) Modelos descargados
echo   8) Doctor (chequeo de salud del stack)
echo   9) KoboldCpp (motor listo para usar, auto-descarga)
echo   10) WITCHER: instalacion guiada paso a paso
echo   11) BYAKKO BOT en C# (Kobold, alta seguridad)
echo   12) GUI compacta (ventanita con botones)
echo   13) Modelo HF: subir BYAKKO-GAME a Hugging Face
echo   14) WARDEN VIDEOJUEGO: bot autonomo (el 95 del trabajo)
echo   15) WARDEN en C# nativo (compilado, cero dependencias)
echo   16) BYAKKO ENGINE: el LLM corre como un triple A (C#)
echo   17) BYAKKO CAJA: la virtual box de la IA (C#)
echo   18) WARDEN BLINDADO: autonomo DENTRO de la CAJA
echo   19) VS CODE: enchufar la IA local al editor (Continue/Cline)
echo   20) QUILOMBO: prueba de fuego de la CAJA (ataques al sandbox)
echo   21) TRADER ARST: bot de trading paper (auto, Stellar DEX)
echo   22) EDUCADOR NUMERICO: fuerza al LLM a escribir numeros bien
echo   23) ENGINE v2: benchmark BYAKKO MARK (grado S/A/B/C)
echo   24) CONSEJO Y CONCILIO: 9 voces + EL MASTER (LLM)
echo   25) DATA MASTER: escalafon novenario (base 9)
echo   26) CHECKER LIST: 9 chequeos con colores
echo   27) ESTUDIO IMAGEN: alta fidelidad (FLUX/SDXL)
echo   28) ESTUDIO VIDEO: corta/une/gif/comprime (ffmpeg)
echo   29) MEMORIA EIDETICA: todo lo generado, buscable
echo   30) PODERES: skills, masteries, talents, proficiencies
echo   31) ORACULO DEL STAFF: las 9 voces responden, cifra novenaria
echo   32) HYPER OS: el sistema operativo de tu IA local
echo   33) RED 4D: armado de pensamiento (4 ejes novenarios)
echo   34) HYPER START: cache calenta + HYPER MIND (10-15 GB)
echo   35) MESA DE CAMPEON: los 9 campeonatos (maestro campeon)
echo   36) SUPERGENIUS: estrategista corredor (traza la carrera)
echo   37) SABIDURIA ARTIFICIAL: piensa en 9 capas
echo   38) SAGACIDAD ARTIFICIAL: lee entre lineas (9 afinadas)
echo   39) GENIUS API: genera un kit de API local para un modelo
echo   40) CPU TOTAL: sin grafica, todos los cores e hilos
echo   41) MOTOR HYPER DEPORTIVO: alto rango, a fondo
echo   42) FORMATO .NIN: data master del cero al nueve
echo   43) AI: el desguace de IAs (Apache y otros)
echo   44) RED 5D: multi-string de todos tus chats + logger VRAM
echo   45) CONSOLA DE LA VRAM: vigila el dinamo (biblioteca)
echo   46) LAUNCHER (exe): poderes + servicios + warlock
echo   47) LA ENIE: UTF-8 fijo (powershell)
echo   48) Salir
echo.
set /p OP="Elegi> "
if "%OP%"=="1" bin\llm.cmd chat --mem --ngl 999 --cpu-moe -c 2048
if "%OP%"=="2" bin\llm.cmd chat --mem --turbo --ngl 999 --cpu-moe -c 2048
if "%OP%"=="3" bin\llm.cmd serve --port 8080 --ngl 999 --cpu-moe -c 2048
if "%OP%"=="4" bin\llm.cmd boss --port 8080
if "%OP%"=="5" bin\llm.cmd ide
if "%OP%"=="6" python bin\chatui.py --port 8088
if "%OP%"=="7" bin\llm.cmd models
if "%OP%"=="8" bin\llm.cmd doctor
if "%OP%"=="9" pack\kobold.cmd
if "%OP%"=="10" python pack\wizard.py
if "%OP%"=="11" pushd bot-cs & call bot.cmd & popd
if "%OP%"=="12" start "" pythonw pack\gui.py
if "%OP%"=="13" python hf-model\subir.py
if "%OP%"=="14" set /p MISION="Mision del jefe> " & bin\llm.cmd warden --mission "%MISION%" --ngl 999 --cpu-moe -c 4096 --auto
if "%OP%"=="15" pushd warden-cs & call warden.cmd & popd
if "%OP%"=="16" pushd motor-cs & call engine.cmd & popd
if "%OP%"=="17" pushd caja-cs & call caja.cmd --demo & popd
if "%OP%"=="18" set /p MISION="Mision del jefe> " & pushd warden-cs & call warden.cmd -m "%MISION%" --caja --auto & popd
if "%OP%"=="19" bin\llm.cmd vscode
if "%OP%"=="20" pushd caja-cs & call caja.cmd --quilombo & popd
if "%OP%"=="21" bin\llm.cmd trader
if "%OP%"=="22" bin\llm.cmd educar
if "%OP%"=="23" pushd motor-cs & call engine.cmd --bench & popd
if "%OP%"=="24" bin\llm.cmd consejo
if "%OP%"=="25" bin\llm.cmd master
if "%OP%"=="26" bin\llm.cmd check
if "%OP%"=="27" bin\llm.cmd imagen
if "%OP%"=="28" bin\llm.cmd video
if "%OP%"=="29" bin\llm.cmd estudio
if "%OP%"=="30" bin\llm.cmd poderes
if "%OP%"=="31" bin\llm.cmd oraculo
if "%OP%"=="32" bin\llm.cmd hyperos
if "%OP%"=="33" bin\llm.cmd red4d
if "%OP%"=="34" bin\llm.cmd hyperstart
if "%OP%"=="35" bin\llm.cmd campeon
if "%OP%"=="36" set /p OBJ="Objetivo> " & bin\llm.cmd genius "%OBJ%"
if "%OP%"=="37" set /p PREG="Pregunta> " & bin\llm.cmd sabiduria "%PREG%"
if "%OP%"=="38" set /p SIT="Situacion> " & bin\llm.cmd sagacia "%SIT%"
if "%OP%"=="39" set /p NAPI="Nombre del kit> " & bin\llm.cmd geniusapi "%NAPI%"
if "%OP%"=="40" bin\llm.cmd cpu
if "%OP%"=="41" bin\llm.cmd deportivo
if "%OP%"=="42" bin\llm.cmd nin
if "%OP%"=="43" bin\llm.cmd ai
if "%OP%"=="44" bin\llm.cmd red5d
if "%OP%"=="45" bin\llm.cmd vram
if "%OP%"=="46" pushd launcher-cs & call launcher.cmd & popd
if "%OP%"=="47" powershell -ExecutionPolicy Bypass -File pack\utf8.ps1
if "%OP%"=="48" exit /b 0
echo.
pause
goto menu
