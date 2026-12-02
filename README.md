# llm-stack

Qwen + llama.cpp + CLI propia. Todo corre en CPU.

## Estructura
- `llama.cpp/` — motor compilado (`build/bin/llama-cli`, `build/bin/llama-server`)
- `models/` — GGUFs descargados
- `bin/llm` — CLI

## Uso

```bash
./bin/llm presets                 # catálogo de modelos recomendados
./bin/llm pull qwen3-0.6b         # descarga (preset o repo de HF)
./bin/llm models                  # lista lo descargado
./bin/llm chat                    # chat interactivo (usa el primer modelo)
./bin/llm chat -p "pregunta"      # respuesta única
./bin/llm run -p "pregunta" -n 256
./bin/llm serve --port 8080       # API OpenAI-compatible en 127.0.0.1
```

## Panel de modelos (terminal maestra)

El comando `ask` manda el mismo prompt a varios modelos a la vez y compara
las respuestas:

```bash
./bin/llm ask Qwen3-0.6B Coder -p "tu pregunta" -n 500
./bin/llm ask                    # sin nombres = todos los descargados
```

Cada modelo corre en su propio llama-server en 127.0.0.1 y responde en
paralelo; se imprime nombre, tiempo y respuesta de cada uno. Ojo: si un
modelo es "thinking" (p. ej. Qwen3-0.6B) puede gastar todo el `-n` en
razonamiento; subí `-n`.

En Windows, desde CMD (requiere Python instalado):

```bat
bin\llm.cmd chat
bin\llm.cmd ask Coder -p "pregunta"
```

En `chat`: `/reset` limpia el contexto, `/exit` sale. El razonamiento del
modelo (thinking) se muestra atenuado; la respuesta final en color normal.

## Qwen 35B MoE (Qwen3.6-35B-A3B)

```bash
./bin/llm pull qwen3.6-35b-a3b              # UD-Q4_K_M (~22.7 GB)
./bin/llm pull qwen3.6-35b-a3b UD-IQ2_M     # más chico (~11.9 GB)
```

Requisito: RAM ≥ tamaño del archivo (no entra en este sandbox, que tiene
6 GB; sí corre en una PC con 32 GB). Al ser MoE con 3B activos, la
velocidad es de modelo chico una vez cargado.

## GPU (8 GB de VRAM)

Compilar llama.cpp con CUDA:

```bash
cd llama.cpp
cmake -B build -DGGML_CUDA=ON -DLLAMA_BUILD_SERVER=ON
cmake --build build --target llama-cli llama-server -j$(nproc)
```

Con 8 GB de VRAM:

- **Entra entero y va rápido**: Qwen3.5-4B, Qwen2.5-Coder-7B Q4,
  Qwen3-8B Q4, Qwen3-0.6B → `--ngl 999` (todas las capas a GPU).
- **El 35B MoE no entra entero** (la quant más chica pesa 11.4 GB),
  pero con offload parcial sí corre:

  ```bash
  ./bin/llm pull qwen3.6-35b-a3b UD-IQ2_M    # 11.9 GB (o UD-IQ1_M: 11.4)
  ./bin/llm chat Qwen3.6 --ngl 40            # ajustar según VRAM libre
  ```

  Subí `--ngl` hasta llenar los ~7 GB de VRAM y dejá los expertos
  restantes en RAM (ideal: 16 GB de RAM de sistema). Mostrá el uso con
  `nvidia-smi` y ajustá. El flag `-c/--ctx` baja el contexto si falta
  memoria (p. ej. `-c 4096`).

En todos los comandos (`chat`, `run`, `serve`) vale `--ngl N` y `-c N`.
Con `--ngl 0` (default) corre solo en CPU.

## Compilar el motor (si se borra build/)

```bash
cd llama.cpp
cmake -B build -DGGML_NATIVE=ON -DLLAMA_BUILD_TESTS=OFF \
      -DLLAMA_BUILD_EXAMPLES=OFF -DLLAMA_BUILD_SERVER=ON
cmake --build build --target llama-cli llama-server -j$(nproc)
```

## Mistral MoE: qué se puede y qué no

| Modelo | Total / activos | GGUF mínimo | ¿Corre en 8845HS + 4070 8GB + 16GB RAM? |
|---|---|---|---|
| Mistral Large 4 "Le Chonk" (oct 2026) | 1T / 52B | 223 GB (UD-IQ1_XXS) | Imposible. Solo clusters multi-GPU. |
| Mistral Small 4 119B (mar 2026) | 119B / ~12B | 32 GB (UD-IQ1_M) | No: pide ~40 GB de RAM. |
| Mixtral 8x7B Instruct (preset `mixtral`) | 47B / 13B | 25-28 GB (IQ4_XS / Q4_K_M) | Sí, con mmap + offload parcial. Lento pero va. |

Preset instalado: `mradermacher/Mixtral-8x7B-Instruct-v0.1-GGUF` (mradermacher y
bartowski son los quantizers líderes actuales de HF; Unsloth no publicó Mixtral
en GGUF, solo bnb-4bit para fine-tuning). El Q4_K_M de TheBloke NO sirve: el
llama.cpp moderno ya no lee su layout de expertos.

```bash
llm pull mixtral            # baja IQ4_XS/Q4_K_M con resume automático
llm chat mixtral --ngl 12 -c 2048
```

## Laptop 8845HS + RTX 4070 8GB + 16GB RAM: guía

- Build CUDA (no el vanilla): `cmake -B build -DGGML_CUDA=ON -DLLAMA_BUILD_SERVER=ON`.
- Mixtral: `--ngl 10` a `14` (expertos a GPU); el resto sale de RAM vía mmap.
  Con 16 GB de RAM dejale ~10 GB libres al modelo: cerrá Chrome.
- Expectativa realista: 3-6 tok/s generación, 20-60 tokens en 10-30 s. El
  8845HS no se quema: es CPU de 8 núcleos y el MoE solo mueve 13B por token.
- Para chat/agentes livianos usá `mistral-7b` con `--ngl 999` (todo en VRAM,
  40-60 tok/s) y dejá el Mixtral para cuando querés músculo.

## Mistral en la nube (la guía)

```bash
export MISTRAL_API_KEY=...   # gratis en console.mistral.ai/api-keys
llm cloud -p "explicame este error: ..." -m mistral-large-latest
```

Streaming incluido. Úsalo de auditor: el local propone, la nube revisa.

## Agentes de código + skills

- La terminal maestra (`llm ask`) acepta varios modelos locales a la vez.
- Superpowers (obra/superpowers, MIT) se instala en Claude Code con:
  `/plugin marketplace add obra/superpowers-marketplace` y luego
  `/plugin install superpowers@superpowers-marketplace`. El marketplace trae
  plugin de journaling/notas multi-sección (notas de proyecto, insights
  técnicos, contexto de usuario).
- Correr OpenCode + Claude Code + Cline a la vez con el MoE local: con 16 GB
  de RAM van a pelear por memoria. Regla: 1 agente pesado + VS Code, o 2
  agentes livianos apuntando al mismo llama-server (un solo modelo en RAM).

## Doble GPU: RTX 4070 (CUDA) + Radeon 780M (Vulkan)

llama.cpp puede mezclar backends en un solo proceso. Compilá con ambos:

```bash
cmake -B build -DGGML_CUDA=ON -DGGML_VULKAN=ON -DLLAMA_BUILD_SERVER=ON
cmake --build build --target llama-server -j
```

Corrida con las dos GPUs:

```bash
llama-server -m models/.../Mixtral-8x7B-Instruct-v0.1.Q4_K_M.gguf \
  -ngl 999 -sm layer --device CUDA0,Vulkan0 -ts 8,2 -c 4096
```

- `-ts 8,2`: reparto de capas 80/20 a favor de la 4070.
- Ojo: la 780M no tiene VRAM propia; usa la MISMA RAM de 16 GB que el CPU.
  Sumarla sirve para aliviar cómputo, no para ganar memoria. Si la RAM se
  apura, es mejor `-ts 1,0` (solo 4070) y que los expertos restantes los
  mueva el 8845HS por CPU.
- Verificá dispositivos con `llama-server --list-devices`.

## Forzar el MoE: dónde va cada experto

El motor permite decidir a dedo dónde viven los pesos del MoE:

```bash
# Todos los expertos en CPU/RAM, atención y capas compartidas en la 4070:
llama-server -m .../Mixtral-8x7B-Instruct-v0.1.Q4_K_M.gguf \
  -ngl 999 --cpu-moe -c 4096

# Sólo los expertos de las primeras N capas en CPU, el resto a VRAM:
llama-server -m ... -ngl 999 --n-cpu-moe 20 -c 4096

# Quirúrgico por patrón de tensor:
llama-server -m ... -ngl 999 -ot ".ffn_.*_exps.=CPU" -c 4096
```

Receta para 8 GB de VRAM (4070) + 16 GB RAM con Mixtral Q4_K_M:
`-ngl 999 --cpu-moe` deja en VRAM lo liviano (~3 GB) y los expertos los
mueve el 8845HS. Si sobra VRAM, subir `--n-cpu-moe` en reversa (empezar
en 32 y bajar) hasta llenar los 8 GB: cada capa que sube a GPU acelera.

Probado en sandbox: `--cpu-moe` carga y genera correctamente.

## Engrama (memoria persistente) + auto-refresh

```bash
llm chat mixtral --mem            # recuerda todo entre sesiones
llm chat mistral-7b --mem -p "..." 
```

- Cada intercambio queda en `mem/<modelo>.jsonl` y se recarga solo al volver.
- Cuando el contexto llega al ~70%, la CLI resume la charla vieja en un
  bloque de sistema y sigue con la ventana fresca: "⟳ refresco".
- `/reset` limpia el contexto pero conserva la engrama; `/forget` olvida todo.
- En Ollama, para que el modelo no se descargue de RAM entre consultas:
  `OLLAMA_KEEP_ALIVE=-1 ollama serve` (ese es el "refresh" del servidor).

## KoboldCpp (capa alternativa, Windows)

KoboldCpp es un fork de llama.cpp con UI propia y API OpenAI en el puerto 5001.

**Instalación en un comando** (opción 9 del PORTABLE.cmd, o directo):

```cmd
pack\kobold.cmd
```

La primera vez descarga sola `koboldcpp.exe` v1.125.1 (629MB, con resume),
te lista los GGUF de `models\` para elegir y lanza con flags de 4070
(`--gpulayers 16 --contextsize 4096 --flashattention`). Ajustá capas según
VRAM libre: `pack\kobold.py modelo.gguf --gpulayers 24`.

También podés bajarlo a mano y correrlo con este stack:

```cmd
koboldcpp.exe --gpulayers 12 --contextsize 2048 --websearch off models\Mixtral-8x7B-Instruct-v0.1-GGUF\Mixtral-8x7B-Instruct-v0.1.Q4_K_M.gguf
```

- Con 4070: `--gpulayers 12` (subí/bajá según VRAM libre).
- UI web en http://localhost:5001 y API OpenAI en http://localhost:5001/v1
  (Cline: provider "OpenAI Compatible", base URL esa, model "mixtral").
- La engrama de KoboldCpp va aparte: la UI guarda chats propios.
- El Chat Premium Deluxe se enchufa a Kobold:
  `python bin\chatui.py --backend http://127.0.0.1:5001/v1`

## Todo por CMD (Windows)

El wrapper `bin\llm.cmd` expone la CLI completa desde cmd:

```cmd
llm.cmd presets
llm.cmd pull mixtral
llm.cmd chat mixtral --mem --ngl 999 --cpu-moe -c 2048
llm.cmd cloud -p "auditame esto" -m mistral-large-latest
llm.cmd ask mixtral mistral-7b -p "compara estas dos soluciones"
```

## Arquitectura final por capas

| Capa | Servicio | Puerto | Quién lo usa |
|---|---|---|---|
| 1 | `llm serve` (llama-server) | libre | `llm chat`, `llm ask`, Cline (OpenAI Compatible) |
| 2 | Ollama (`ollama serve`) | 11434 | `ollama run mistral-119b`, Cline (provider Ollama) |
| 3 | KoboldCpp | 5001 | UI web, Cline, SillyTavern |
| 4 | Mistral Cloud | api.mistral.ai | `llm cloud` (la guía) |

Modelo registrado en Ollama (capa 2): `mistral-119b` (UD-IQ1_M del MoE 119B),
creado con Modelfile importando el mismo GGUF del stack.

## BYAKKO BOT — la IA propia en C# (motor Kobold, alta seguridad)

`bot-cs/ByakkoBot.cs` es un bot de chat en C# puro, sin Python y sin
ninguna dependencia: compila con el `csc.exe` que trae Windows de fábrica.

```cmd
bot-cs\bot.cmd        \# compila (una vez) y arranca
```

Requiere KoboldCpp corriendo (opción 9 del PORTABLE, puerto 5001).

Seguridad de nivel bot-creator:

- **Solo loopback**: si la URL no es 127.0.0.1/localhost, el bot no arranca.
  Tus chats jamás salen de la máquina.
- **Memoria cifrada con DPAPI**: la conversación persiste en
  `bot-cs/secure/memoria.dat` cifrada para tu usuario de Windows.
- **PIN de acceso**: primera vez lo definís, queda cifrado; tres fallas y
  cierra.
- Sin telemetría, sin nube, sin fallback a internet.
- Comandos: `/reset` (limpia contexto), `/forget` (borra memoria cifrada),
  `/exit`. Contador de tok/s por respuesta.
- La persona del bot se edita en `bot-cs/persona.txt` — ahí vive el alma
  del bot (estilo creador de redes, configurable a gusto).

## Chat Premium Deluxe (HUD en Chrome)

`bin/chatui.py` monta un chat premium en Chrome con HUD estilo videojuego:

```bash
ollama serve &                      # capa 2 (o ./bin/llm serve para capa 1)
python3 bin/chatui.py --port 8088   # abrís http://127.0.0.1:8088
```

- **Contador de tok/s en vivo** + tokens de sesión + contador de mensajes.
- **Selector de modelo** (dropdown) que prioriza el octanaje alto: mistral,
  mixtral, 35b, large, small aparecen primero.
- **Registro de sesiones**: cada chat se guarda en `chat-log/*.json` y la
  barra lateral lo lista y recarga cuando quieras.
- Streaming SSE en vivo, y muestra el razonamiento de Qwen3 (`delta.reasoning`).

Backend default: Ollama en `http://127.0.0.1:11434/v1`. Para apuntarlo al
llama-server de capa 1: `python3 bin/chatui.py --backend http://127.0.0.1:8080/v1`.

## Receta final del trío (8845HS + 780M + 4070)

La combinación que exprime todo el hierro de la laptop:

```bash
./bin/llm chat mixtral --mem --ngl 999 --cpu-moe --device CUDA0,Vulkan0 -ts 8,2 -c 2048
```

- `--ngl 999 --cpu-moe`: atención y capas compartidas a la 4070 (~3GB VRAM),
  los expertos (`.ffn_.*_exps.`) al CPU. Es la receta del MoE sin OOM.
- `--device CUDA0,Vulkan0 -ts 8,2`: doble GPU, la 4070 con peso 8 y la 780M
  con peso 2. OJO: la 780M **comparte la RAM del sistema**, no suma memoria,
  pero sí suma cómputo para despachar tensor shards.
- `-ts 8,2` + `-t 16`: los 8 núcleos / 16 hilos del 8845HS laburando los
  expertos mientras las GPUs manejan la atención.
- `--mem`: engrama persistente + auto-refresh al 70% del contexto.

Si la 780M se pone lenta, la sacás de la rotación: `--device CUDA0 -ngl 999 --cpu-moe`.
Y con el 119B (capa 1 únicamente, Ollama lo OOMea):

## Tensor parallel (`--sm tensor`)

El truco nuevo de llama.cpp para doble GPU: en vez de partir el modelo por
**capas** (la 4070 procesa, manda el resultado, la 780M espera), parte los
**tensores** y las dos GPUs laburan a la vez sobre el mismo paso (AllReduce).
En benches multi-GPU da saltos de 3x-4x en generación:

```bash
./bin/llm chat mixtral --device CUDA0,Vulkan0 -ts 8,2 --sm tensor --ngl 999 -c 2048
```

Advertencias honestas (ley del offsides):

- `-sm tensor` históricamente **no acepta KV cache cuantizado**: no lo
  combines con `--turbo` (que usa `-ctk q4_0`). Elegí: velocidad de tensor
  parallel O contexto grande con KV cuantizado.
- Con **MoE** el split tensor a veces tiene problemas; si el modelo se queja,
  volvé a `-sm layer` (el default de siempre).
- Requiere **al menos 1 GPU**: sin devices el servidor corta con
  `LLAMA_SPLIT_MODE_TENSOR needs >= 1 devices` (probado).
- Ideal cuando el modelo entra entero en VRAM combinada. Para MoE con
  expertos en CPU, `layer` + `--cpu-moe` sigue siendo la receta estable.

## Modo portable (pseudo-portable, cero instalación)

Todo el stack es autocontenido: se corre desde la carpeta, sin PATH, sin
registro de Windows, sin instalar nada. La **base de datos es portable**:
modelos (`models/`), engrama (`mem/`), registro de chats (`chat-log/`) y
logs viven adentro de la carpeta y viajan con ella — la copiás a otro disco
o pendrive y sigue igual.

```cmd
PORTABLE.cmd        \# menú: chat, turbo, servidor, boss, IDE, chat web
bin\llm.cmd chat --mem --ngl 999 --cpu-moe -c 2048
```

Sin compilar: doble clic en **`pack\wizard.py`** (El Witcher of
Installations): wizard gráfico de 4 pasos que chequea tu sistema, baja el
motor precompilado oficial (Vulkan 38MB para 4070+780M, CUDA 727MB para
máximo jugo, o CPU 24MB), extrae `llama-server.exe` a `bin\`, te ofrece
KoboldCpp y cierra con el doctor. O a mano: bajá el zip de
https://github.com/ggml-org/llama.cpp/releases y dejá `llama-server.exe`
junto a `bin\` — la CLI lo encuentra sola (build local, luego `bin\`,
luego PATH).

## Turbo (exprimir el último giga)

```bash
./bin/llm chat mixtral --turbo --mem --ngl 999 --cpu-moe -c 2048
```

`--turbo` activa en el servidor: `-fa on` (flash-attention), `-ctk q4_0 -ctv
q4_0` (KV cache cuantizado: ~50% menos RAM/VRAM de contexto, perdida mínima)
y `--no-warmup` (arranca al toque). Sumado a `-t/-tb` con todos los hilos
(default) y los expertos en CPU con `--cpu-moe`, no queda un giga ocioso.
Disponible en `chat`, `serve` y `run`.

```bash
./bin/llm serve mistral-small-4 --ngl 999 --cpu-moe -c 2048 -fa on -ctk q4_0 -ctv q4_0
```

## BYAKKO-GAME: tu modelo en Hugging Face

Tu repo HF con un MoE gamificado que no gasta RAM. La carne es un MoE real
(30B-A3B, 3B de parametros activos por token) con quant UD imatrix; la piel
es la persona videojuego. Un modelo denso de 7B gasta mas RAM activa que
este MoE de 35B: los expertores dormidos viven en disco y solo entran a RAM
las paginas que el turno pide (mmap).

Todo en `hf-model/`:

- `README.md` - model card gamificada lista para HF
- `byakko-game.persona.md` - system prompt RPG (pegalo en chat, Kobold o el BOT)
- `receta-anti-ram.md` - la fisica anti-RAM explicada sin humo
- `subir.py` - subida con resume (token via `hf auth login`, jamas en chat)
- `LEEME.txt` - pasos en 10 minutos

```bash
pip install -U "huggingface_hub[cli]"
hf auth login
python hf-model/subir.py TU-USUARIO/byakko-game
python hf-model/subir.py TU-USUARIO/byakko-game --gguf models/BYAKKO-GAME-Q4_K_M.gguf
```

HF gratis aguanta 100 GB en repos privados y hasta 500 GB por archivo: tu
GGUF de ~22.7 GB entra holgado. Tambien disponible en el menu PORTABLE
(opcion 13) y en la GUI compacta (boton "Modelo HF").

## EL WARDEN: el bot que hace el 95% del trabajo

El set de LLMs convertido en un warden autonomo. Le das la mision y el
planifica, ejecuta, verifica y te entrega el informe. Vos solo firmas.

```bash
./bin/llm warden -m "ordena la carpeta demo-project y hace un backup en backup/" --auto --ngl 999 --cpu-moe -c 4096
```

Corre como un videojuego: HUD con HP (presupuesto de turnos), XP por paso
concreto, subida de nivel cada 50 XP, turnos enumerados, engrama (+15 XP por
dato guardado) y botin final (informe del warden). GAME OVER si se agotan
los turnos.

Herramientas del warden: `cmd` (comandos), `read`/`write`/`list` (archivos,
sandbox: solo dentro del stack o de la carpeta actual), `remember` (engrama
permanente en `mem/warden.jsonl`, sobrevive sesiones) y `done` (informe).

Seguridad: `format`, `diskpart`, `shutdown`, `bcdedit` y demas
destructivos estan BLOQUEADOS siempre, incluso con `--auto`. Comandos
delicados (`del /s`, `rm -rf`, `git push`, `pip install`) piden permiso
salvo en modo auto. Auto-refresh de contexto: si se llena, resume y sigue.

En el menu PORTABLE (opcion 14) y en la GUI compacta (boton WARDEN).

## El musculo: gestor de motores nativos (C#)

`motores-cs/` trae un gestor en C# puro (Motores.cs, cero dependencias,
compila con el csc.exe de fabrica) que inventaria y baja el musculo C++
del stack, con reanudacion si se corta la red:

```
motores-cs\motores.cmd          estado de llama.cpp, KoboldCpp, llamafile y Ollama
motores-cs\motores.cmd pull kobold     baja KoboldCpp (660 MB, resume)
motores-cs\motores.cmd pull llamafile  baja llamafile (200 MB, un solo exe)
motores-cs\motores.cmd run kobold      lanza KoboldCpp en el puerto 5001
```

Tambien existe en la CLI: `llm motores` (inventario) y `llm motores pull
kobold|llamafile` (descarga).

## La fabrica: CI en GitHub Actions

`.github/workflows/compilar.yml` compila ByakkoBot.cs y Motores.cs en un
Windows real de GitHub en cada push. Si algo rompe la compilacion, el PR
lo marca antes de que llegue a tu laptop. Los exe quedan como artefactos
descargables en la corrida (apartado Artifacts del workflow).

## EL WARDEN en C# nativo (warden-cs/)

El mismo warden autonomo, pero compilado con el csc.exe de fabrica de
Windows: un solo exe, cero dependencias, sin Python de por medio.

```
warden-cs\warden.cmd -m "la mision" --auto
warden-cs\warden.cmd              (pide la mision por pantalla)
warden-cs\build.cmd               (compila Warden.exe una sola vez)
```

Mismo motor de misiones: herramientas cmd/read/write/list/remember/done,
sandbox de archivos (solo dentro del stack), comandos destructivos
BLOQUEADOS siempre (format, diskpart, shutdown, bcdedit...), delicados
piden permiso salvo en --auto, engrama CIFRADA con DPAPI
(warden-cs\secure\engrama.dat), auto-refresh de contexto, log por mision
en chat-log\ y HUD de videojuego (turnos, XP, niveles, botin final).

El CI de GitHub (compilar.yml) compila ByakkoBot.exe, Motores.exe y
Warden.exe en un Windows real en cada push y los deja como artefactos
descargables: la fabrica ahora produce los tres.

## Multi-proyecto: el Warden corre donde el jefe mande

El Warden C# ya no queda encerrado en el stack: registra carpetas de
proyectos (cifradas con DPAPI) y trabaja en la que le indiques.

```
warden-cs\Warden.exe --registrar "C:\code\mi-app"     registra un proyecto
warden-cs\Warden.exe --proyectos                      lista los registrados
warden-cs\Warden.exe -m "mision" --proyecto 1 --auto  trabaja en el 1
warden-cs\Warden.exe -m "mision" --proyecto "C:\x"    trabaja en esa ruta
```

El sandbox se adapta: dentro de la mision, el Warden solo puede leer,
escribir y ejecutar comandos en el stack y en el proyecto activo. La
engrama es compartida entre proyectos: lo que aprende en uno lo recuerda
en todos.


## BYAKKO ENGINE: el LLM corre COMO un triple A (motor-cs/)

No es un juego de texto y no es un launcher arcade: es el runtime del
LLM presentado como un motor de videojuego AAA. Arranca con un boot de
motor, mide FPS en vivo (FPS = tokens por segundo, contados como
frames), muestra telemetria real (CPU %, GPU %, VRAM) como medidores
de juego y tiene presets de calidad como cualquier AAA.

```
motor-cs\engine.cmd                      boot + chat con el motor corriendo
motor-cs\engine.cmd --url localhost:5001 apunta a otro motor (KoboldCpp)
motor-cs\engine.cmd --model Qwen...      nombre de modelo para el HUD
motor-cs\engine.cmd --preset ultra       ULTRA / ALTO / ECO
motor-cs\build.cmd                       compila Engine.exe una sola vez
```

Que trae:

- BOOT de motor: chequeos en pantalla (motor online, GPU detectada,
  nucleos, preset) antes de entrar al chat, como un AAA que carga.
- FPS en vivo: cada token contado como frame, tok/s promedio al
  terminar cada turno.
- Telemetria: CPU % (PerformanceCounter), GPU % y VRAM (nvidia-smi,
  cacheado 5 segundos) consultados como medidores de juego.
- Presets de calidad: ULTRA (temperatura alta, contexto full), ALTO
  (balanceado) y ECO (ahorro, respuestas cortas).
- Streaming token a token desde KoboldCpp (5001) o llama-server (8080),
  SOLO loopback, sin dependencias, log por sesion en chat-log\.
- Compila con el csc.exe de fabrica de Windows: cero installs, cero
  Python, un solo exe.

El CI de GitHub (compilar.yml) ahora compila CUATRO exe en un Windows
real en cada push: ByakkoBot.exe, Motores.exe, Warden.exe y Engine.exe,
todos como artefactos descargables. La fabrica produce los cuatro.

En el pack: opcion 16 del PORTABLE.cmd y el boton "BYAKKO ENGINE: el
LLM corre como un triple A" de la GUI.

## BYAKKO CAJA: la virtual box de la IA (caja-cs/)

Los agentes de Claude y OpenAI corren adentro de cajas cerradas que
vos no controlas. Esta es la nuestra: open source, local, sin nube.
La CAJA encierra lo que la IA ejecuta usando Job Objects de Windows
(el mismo mecanismo que usan los build servers para no dejar huercos):

```
caja-cs\caja.cmd -c "dir"                  corre un comando adentro
caja-cs\caja.cmd --demo                    demostracion de la caja
caja-cs\caja.cmd -c "build.cmd" --seg 120  con timeout de 2 minutos
caja-cs\caja.cmd -c "..." --ram 512 --cpu 50 --proc 8   cajita restringida
caja-cs\build.cmd                          compila Caja.exe una sola vez
```

Que encierra:

- Job Object de Windows: todo lo que corre adentro queda encerrado.
  Si cerras la caja, mueren TODOS los procesos (KILL_ON_JOB_CLOSE).
- Limite de RAM duro por proceso y por caja (default 1024 MB).
- Limite de CPU real en porcentaje (hard limit, Windows 8+).
- Limite de procesos activos adentro (default 32).
- Timeout: si se cuelga, GAME OVER y kill total del Job Object.
- Filtro de comandos: destructivos BLOQUEADOS siempre (format,
  diskpart, shutdown, bcdedit...), delicados piden permiso salvo
  --auto (mismas listas que el Warden).
- En el arranque reporta que motor open source de GitHub detecta
  cerca (KoboldCpp o llama.cpp): el motor de inferencia siempre fue
  open source de GitHub, la caja es el candado alrededor.

Compila con el csc.exe de fabrica de Windows: cero installs, cero
dependencias, un solo exe. El CI ahora compila CINCO exe.

En el pack: opcion 17 del PORTABLE.cmd, el boton "BYAKKO CAJA" de la
GUI y el subcomando `llm caja --demo` de la CLI.

## WARDEN BLINDADO: el bot completo dentro de la CAJA (1.18.0)

Todo armado de una pieza: el Warden autonomo (el bot que hace el 95%
del trabajo) ahora puede ejecutar CADA comando adentro de la BYAKKO
CAJA. El cerebro (el LLM) planifica, y cada accion que toca tu disco
corre encerrada en el Job Object: RAM limitada, CPU limitada, timeout
con GAME OVER y kill total.

```
llm warden -m "la mision" --caja --auto          warden Python blindado
warden-cs\warden.cmd -m "la mision" --caja --auto   warden C# blindado
```

- Si falta Caja.exe, corre igual y avisa en el HUD (CAJA: PEDIDA pero
  no encontre caja-cs\Caja.exe).
- Doble filtro: el Warden bloquea los destructivos y encima la Caja
  los vuelve a bloquear. Dos candados sobre el mismo comando.
- Timeout doble: la caja mata a los 170s, el Warden a los 180s.
- La mision completa queda en chat-log\ con el rastro de cada caja.

El pack entero, ensamblado: la CLI (bin/llm) arranca el motor (el
cerebro), el Warden es las manos, la CAJA es el blindaje, el ENGINE
es el runtime estilo AAA y el BOT guarda la memoria cifrada. Bot +
IA, todo local, todo open source, todo en un zip.

## VS CODE: tu IA local adentro del editor (1.19.0)

Copilot, pero tuyo: corre en tu 4070, sin nube, sin suscripcion, sin
que tu codigo salga de la maquina. El servidor de LLMPack ya habla
OpenAI-compat, asi que VS Code lo agarra con las extensiones que ya
conoce (Continue, Cline):

```
llm serve --port 8080        el cerebro en loopback
llm vscode                   genera las configs listas para pegar
```

`llm vscode` crea pack\vscode\continue-config.json (chat +
autocomplete para Continue) y pack\vscode\cline-settings.json (agente
para Cline), apuntando ambos a http://127.0.0.1:8080/v1 con el modelo
que tengas bajado. Pegalas y listo: el agente de codigo de VS Code y
el Warden hablan con el mismo cerebro local.

## One-click en PowerShell: pack\vscode.ps1

Hace TODO solo, sin pegar nada a mano:

```
powershell -ExecutionPolicy Bypass -File pack\vscode.ps1
```

Detecta VS Code, te ofrece instalar la extension Continue, escribe la
config de Continue (%USERPROFILE%\.continue\config.json), merguea la
de Cline en settings.json (con backup .bak-byakko) y te ofrece levantar
el server. PowerShell 5.1 de fabrica, cero dependencias, todo loopback.

## MODO QUILOMBO: prueba de fuego de la CAJA (1.20.0)

Le tiramos el caos a la caja misma para ver si el blindaje aguanta:

```
caja-cs\caja.cmd --quilombo
```

Siete ataques seguidos, con veredicto al final:

- format, shutdown, netsh y bcdedit: BLOQUEADOS antes de nacer
- Bomba de procesos (quiere abrir 60): ActiveProcessLimit no deja
- Cerdo de RAM (quiere gigas): JobMemoryLimit le corta la comida
- Loop infinito (quiere colgar la maquina): timeout 20s + kill total

Si algo escapa de la caja, el blindaje fallo y te avisa en rojo.
Si aguanta, queda el veredicto: el bot puede correr tranquilo.
En el pack: opcion 20 del PORTABLE.cmd y boton de la GUI.

## BYAKKO TRADER: ARST (peso on-chain) vs stablecoin (1.21.0)

ARST es la stablecoin del peso argentino (Settle Network, 1:1 con
ARS) y no tiene exchange centralizado: se opera en el DEX de Stellar.
El TRADER vigila el orderbook ARST/USDC en loop y compara contra el
valor justo (dolar cripto de dolarapi.com): compra cuando el peso
on-chain esta barato y vende cuando esta caro. Auto total, en PAPER
(plata simulada) hasta que la estrategia este probada:

```
llm trader                      paper con precios reales, loop infinito
llm trader --demo --turnos 30   motor con precios sinteticos, sin red
llm trader --umbral 0.02 --max-usdc 20 --stop-pct 3
llm trader --cerebro            el LLM local opina cada 3 turnos
```

Limites duros de fabrica: max 50 USDC por trade, stop-loss del 5%
con GAME OVER (el bot se apaga solo), ledger completo de cada trade
en mem\trader.jsonl. El modo REAL (ordenes on-chain firmadas con tu
clave Stellar, guardada con DPAPI) llega despues de validar la
estrategia en paper: no hay atajos con la plata.

Esto NO es consejo financiero: es un simulador con datos reales para
probar estrategias. El peso on-chain puede desviarse por poca
liquidez, y ahi esta la oportunidad y tambien la trampa.

## EDUCADOR NUMERICO: el LLM escribe numeros como la gente (1.22.0)

Los LLM maltratan los numeros: los escriben en palabras, mezclan coma
y punto decimales, pegan la unidad a la cifra. El educador lo fuerza
con dos capas:

- **Capa 1 - REGLAS**: system prompt obligatorio inyectado en chat,
  run y trader (con /reset y /forget se re-inyectan solas): cifras
  siempre, punto decimal, dinero con 2 decimales, unidad separada.
- **Capa 2 - CORRECTOR**: post-proceso en vivo sobre la salida. En el
  chat corre por linea completa (no parte el streaming). Arregla:
  "cincuenta USDC" -> "50 USDC", "0,00105" -> "0.00105",
  "100usdc" -> "100 USDC". Conservador: solo toca numeros junto a
  unidades o decimales claros, no meta ni prosa.

```
llm educar            explica las reglas y prueba en vivo contra tu modelo
llm educar --demo     demo offline del corrector, sin red
```

Cero costo: son ~40 tokens de reglas por sesion y regex puras de la
stdlib. El chat, el warden y el trader hablan en cifras de una vez.

## BYAKKO ENGINE v2: benchmark, stress y logros (1.23.0)

El motor se puso las pilas: ahora no solo corre como un triple A,
tambien se mide como uno.

- **Benchmark BYAKKO MARK** (`--bench [n]` o `/bench [n]`): corre N
  prompts cortos al motor, mide tok/s por corrida como frames, y
  calcula promedio, 1% low (el peor percentil, como en los reviews
  de GPUs) y pico de sesion. Puntaje final `BYAKKO MARK =
  promedio * 100` con grado **S** (>1000), **A** (>500), **B**
  (>200) o **C**. Reporte guardado en `chat-log/bench-*.log`.
- **Stress test** (`--stress [seg]` o `/stress [seg]`): carga
  sostenida a fuego durante N segundos con telemetria de CPU y GPU
  en vivo, y reporte de FPS sostenido al final.
- **Logros persistentes** (`/logros`): estilo consola, guardados en
  `mem/achievements.txt`. FIRST_BOOT, PRIMER_TURNO, MIL_FRAMES,
  BENCH_CORRIDO, STRESS_CORRIDO y TODOS_LOS_PRESETS.
- **`/settings`**: menu de settings del motor (preset, temperatura,
  presupuesto de frames).

```
motor-cs\engine.cmd --bench          benchmark de 10 corridas + grado
motor-cs\engine.cmd --bench 25       benchmark largo
motor-cs\engine.cmd --stress 120     stress de 2 minutos
motor-cs\engine.cmd                  modo normal (comandos /bench /stress /logros)
```

Sigue siendo C# 5 puro compilable con el csc.exe de fabrica, cero
dependencias, solo loopback. El LLM corre COMO un triple A de verdad.

## CONSEJO, CONCILIO y MODO MASTER + DATA MASTER novenaria (1.24.0)

Tu LLM ahora delibera como un consejo de verdad, y tu progreso se
escribe con un sistema numerico de nueve cifras.

- **EL CONSEJO** (`llm consejo "pregunta"`): 9 voces del LLM debaten
  en mesa redonda y EL MASTER cierra con el veredicto final. Las
  voces: EL NINJA, EL GENERAL, LA CIENTIFICA, EL ABOGADO, EL WARDEN,
  EL VISIONARIO, EL GRAN MASTER, EL GREAT MASTER y EL OBB.
- **EL CONCILIO** (`llm consejo "propuesta" --modo concilio`): las 9
  voces votan APROBAR / RECHAZAR / ABSTENERSE, escrutinio publico y,
  si hay empate, el voto de calidad del MASTER desempata.
- **MODO MASTER** (`llm consejo "consulta" --modo master`): EL MASTER
  dicta el DECRETO PRELIMINAR, las voces objetan, y cierra con el
  DECRETO FINAL inapelable.
- **DATA MASTER** (`llm master`): tu XP persistente en
  `mem/master.json`, escrito en **sistema NOVENARIO**: en vez de
  binario (2 estados: apagado/encendido), como el ternario chino,
  pero con nueves (base 9, cifras 0 a 8). Escalafon de 9 pasos con
  su umbral en decimal y en novenario, cada paso con su color.
- **CHECKER LIST** (`llm check`): 9 chequeos del stack con la
  biblioteca de colores (paleta novenaria de 9 colores ANSI, un
  color por cifra). Verde [OK], amarillo [!], rojo [X], y resultado
  final X/9 con su cifra novenaria.
- **TITAN** (`llm pull titan`): el modelo grande que si corre en
  16 GB de RAM (gpt-oss 20B MoE, 3.6B activos, ~12 GB).

```
llm consejo "Conviene minar o comprar ARST directo?"       consejo de 3 voces
llm consejo "..." --voces 9                                mesa completa
llm consejo "..." --modo concilio                          votacion de los 9
llm consejo "..." --modo master                            decreto del MASTER
llm master                                                 tu data en novenario
llm check                                                  checklist con colores
```

El XP suma solo: +2 por turno de chat, +30 consejo, +40 concilio,
+50 modo master. Cuando cruzas un umbral, ascendes de paso.

## BYAKKO ESTUDIO: imagen, video y FICHA DE PODERES (1.25.0)

Como Firefly, pero local y tuyo: el estudio genera imagenes de muy
alta fidelidad en tu GPU, edita video, y TODO queda en la memoria
eidetica. Encima, tu ficha de personaje con powers estilo wiki.

- **ESTUDIO IMAGEN** (`llm imagen "descripcion"`): motor local
  stable-diffusion.cpp (sd.exe junto a bin/ o variable BYAKKO_SD).
  Presets: **flux** (FLUX.1-schnell, fidelidad maxima, 4 pasos),
  **sdxl** (SDXL base, un archivo de ~7 GB) y **sd15** (rapido).
  `--setup` baja los archivos con resume; `--init foto.jpg` edita
  una imagen existente (img2img con `--fuerza`); `--cerebro` hace
  que el LLM convierta tu idea en un prompt profesional en ingles
  (necesita MISTRAL_API_KEY); `--n 4` genera una tira de variantes.
- **ESTUDIO VIDEO** (`llm video ayuda`): ffmpeg para cortar, unir,
  gif, extraer audio, comprimir, sacar frames y reversa.
- **MEMORIA EIDETICA** (`llm estudio`): cada imagen y cada edicion
  quedan registradas en `mem/estudio.jsonl` con prompt, seed,
  preset y pasos. Buscas con `--buscar`, y `--rehacer N` vuelve a
  generar la entrada N EXACTA (mismo prompt + seed = misma imagen).
- **FICHA DE PODERES** (`llm poderes`): 81 powers estilo Superpower
  Wiki en 9 escuelas (Elementales, Mentales, Fisicas, Espacio-Tiempo,
  Biotransformacion, Energia, Cosmicas, Divinas y Absolutas), una
  escuela por paso del escalafon. Mas 9 TALENTOS (por sesiones de
  consejo), 9 PROFICIENCIAS (por turnos de chat) y 9 MAESTRIAS (por
  obras en la memoria eidetica). Cada desbloqueo te salta en el chat.

```
llm imagen --setup --preset flux          baja FLUX.1-schnell + encoders
llm imagen "un tigre tomando mate en Palermo" --cerebro
llm imagen --init retrato.jpg --fuerza 0.5 "mismo retrato, luz de atardecer"
llm video cortar video.mp4 00:00:10 00:01:30 corte.mp4
llm estudio --buscar tigre                memoria eidetica
llm estudio --rehacer 3                   regenera la entrada 3 exacta
llm poderes                               tu ficha completa
```

## COLOSO y el tope de 30 GB (1.26.0)

- **COLOSO** (`llm pull coloso`): Qwen3-30B-A3B-Instruct, un MoE de
  **30 mil millones de parametros** (solo 3B activos por token, por
  eso vuela). ~18.6 GB en Q4_K_M: mucho mas cerebro, y se mantiene
  bien abajo del tope de 30 GB en tu 16 GB de RAM con --cpu-moe.
- **Tope duro de 30 GB**: `llm pull` consulta el tamaño real de cada
  archivo ANTES de bajarlo y frena si algo supera los 30 GB (o si el
  conjunto los suma). `subir.py --gguf` tambien frena arriba de
  30 GB. Nada gigante se cuela de accidente.

## EL ORACULO, HYPER OS y los ANGELES (1.27.0)

- **EL ORACULO DEL STAFF** (`llm oraculo "pregunta"`): las nueve
  voces responden como un oraculo antiguo. El staff sortea una
  **cifra novenaria** (0 a 8, con su color), y el oraculo entrega
  veredicto (SI / NO / EL SILENCIO / PRONTO / NUNCA / MEDITA) y
  profecia. Cada consulta queda en `mem/oraculo.jsonl`.
- **HYPER OS** (`llm hyperos`): el sistema operativo de tu IA local.
  Arranca con tu grado y XP en pantalla, y desde el shell
  `hyper:~$` lanzas TODO el pack: chat, consejo, oraculo, imagen,
  video, estudio, poderes, master, check, trader, serve... Internos:
  estado, limpiar, apagar.
- **LOS 9 ANGELES** (ficha de poderes, estilo Date A Live): cada
  escuela de powers es un ANGEL con su arma y vestidura astral:
  SANDALPHON (la alabarda del alba), ZAFKIEL (el reloj de sombra),
  CAMAEL (el hacha ardiente), MICHAEL (la llave del espacio),
  HANIEL (la escoba del metamorfismo), METATRON (las agujas de luz),
  ZADKIEL (el glaciar eterno), RATIEL (el libro omnisciente) y
  AIN SOPH AUR (el principio absoluto). Se abren por paso; hasta
  entonces figuran SELLADOS. La ficha muestra tu **SELLO** en
  porcentaje desellado.
- **El ENGINE viaja con el modelo** (`subir.py --engine`): sube
  BYAKKO-GAME a Hugging Face con la carpeta motor-cs completa en
  `engine/` (Engine.cs + build.cmd + engine.cmd), asi el que baja
  el modelo se lleva el motor que lo corre como un triple A.

## RED 4D y el CEREBRO (1.28.0)

- **RED 4D** (`llm red4d`): en vez de una caja de datos de cubitos,
  la memoria funciona como una **red de armado de pensamiento
  acelerado y ampliado** en cuatro ejes: LOGICA, SONIDO, ORDEN y
  TIEMPO. Cada nodo vive en coordenadas **novenarias** (4 cifras de
  0 a 8, una por eje) y las aristas entre ideas se **refuerzan con
  el uso** (fuerza 1 a 9). El **pulso** (`llm red4d --pulsar
  "consulta"`) recorre la red en 2 saltos ponderados y ensambla las
  9 ideas mas resonantes: ese **pensamiento ensamblado** se inyecta
  en el CONSEJO, el CONCILIO, el MODO MASTER y el ORACULO, para que
  las voces piensen con la resonancia de todo lo que ya pensaste.
  Plantas conocimiento con `llm red4d --plantar "texto"`. Todo se
  guarda en `mem/red4d.json`.
- **CEREBRO** (`llm pull cerebro`): el modelo con mas parametros
  del pack, pensado como un cerebro de conciencia superior: MoE de
  **109B de parametros** (17B activos, Llama 4 Scout) en cuantizacion
  ternaria TQ1_0, **~29.3 GB**, justo bajo el tope duro de 30 GB.
  Requiere un llama.cpp reciente (arquitectura llama4). Para 200B
  reales hacian falta ~55 GB en ternario: no entran en el tope que
  fijaste, y CEREBRO es el maximo parametro que entra.

## EL FANDOM COMPLETO, SAGRADOS y la FAMILIA HYPER (1.29.0)

- **CATALOGO FANDOM**: la ficha de poderes ahora lee el **SUPERPOWER
  LISTING completo** (powerlisting.fandom.com): 25.476 powers reales
  del wiki, distribuidos en las 9 escuelas y viajando en
  `pack/poderes-fandom.txt`. Buscador con `llm poderes --buscar
  "fire"` (ignora acentos, muestra la escuela de cada hit).
- **NUMEROS MAESTROS SAGRADOS**: la conciencia superior tambien
  habla en numeros. Los reptidigitos 11, 22, 33, 44, 55, 66, 77 y 88
  son sagrados: `llm master` los muestra con su version novenaria y
  cuanto falta para cada uno, y si tu XP toca uno exacto, la DATA
  MASTER lo anuncia en magenta ("la conciencia superior vibra").
- **MEISTER OF MASTERS**: el que cierra el consejo y dicta los
  decretos ya no es un master mas: es EL MEISTER OF MASTERS, y el
  paso 9 del escalafon se corona OBB - MEISTER OF MASTERS.
- **HYPER MIND** (`llm pull hipermind`): el maximo parametro posible
  en la ventana de 10 a 15 GB: Qwen3-30B-A3B (30B, 3B activos) en
  Q3_K_M, **~14.7 GB**. En la 4070 de 8 GB vuela con cpu-moe
  (expertos en RAM, lo activo en GPU).
- **HYPER START** (`llm hyperstart`): el arranque masterificado:
  calienta la cache del sistema con el modelo entero (cache
  hiper caliente con velocidad de lectura en GB/s) y entra al chat
  con ngl 999, contexto 2048 y engrama. La familia HYPER queda
  completa: HYPER OS (sistema), HYPER MIND (cerebro de 10-15 GB),
  HYPER START (arranque), HYPER TURBO (`--turbo`).
- **Proceso masterificado (cadena completa)**: `llm red4d --plantar`
  alimenta la RED 4D -> `llm hyperstart` despierta el HYPER MIND ->
  `llm consejo --modo master` reune las 9 voces con la resonancia ->
  EL MEISTER OF MASTERS dicta el decreto -> XP sube y los numeros
  sagrados vibran -> `llm master` muestra el escalafon novenario.

### El TANQUE DE EXP (1.29.1)

- Adios al medidor de tokens como marcador: el HUD del chat ahora
  muestra el **TANQUE DE EXP**, una barra de 9 segmentos novenarios
  (un color por paso del escalafon) con `#` llenos y `.` vacios.
- El EXP se produce solo con contenido real: cada turno con
  respuesta produce XP y el tanque sube en vivo; si el modelo no
  produce nada, **0 EXP y el contenido no sube**.

### MESA DE CAMPEON y EL SUPERGENIUS (1.29.2)

- **MESA DE CAMPEON** (`llm campeon`): los 9 campeonatos del pack
  (INICIACION, PALABRA, EL CONSEJO, EL CONCILIO, EIDETICA,
  BYAKKO MARK A, BYAKKO MARK S, A PRUEBA DE FUEGO y MEISTER OF
  MASTERS) con [GANO] / [EN CARRERA], el record BYAKKO MARK tomado
  de los informes del ENGINE v2, y el titulo **MAESTRO CAMPEON**
  cuando se llevan los nueve.
- **EL SUPERGENIUS** (`llm genius "objetivo"`): estrategista
  corredor, supergenio de la tactica. Traza la carrera como un
  ingeniero de estrategia: diagnostico, tres lineas (RAPIDA,
  SEGURA, CAMPEON) con su riesgo, y el plan de 9 pasos para ganar
  por la linea CAMPEON. Escucha la resonancia de la RED 4D y
  replanta lo aprendido.

### LA SABIDURIA ARTIFICIAL (1.29.3)

- **LA SABIDURIA ARTIFICIAL** (`llm sabiduria "pregunta"`): una IA
  que no responde rapido: **piensa como una sabiduria acumulada**.
  Recorre 9 capas de pensamiento para cada pregunta: el dato, el
  contexto, la causa, el efecto, la duda honesta, la mirada de la
  tradicion, el contraste con lo opuesto, la sintesis propia y el
  consejo final. Escucha la RED 4D y replanta lo aprendido en ella.

### LA SAGACIDAD ARTIFICIAL y el GENIUS API GENERATOR (1.29.4 y 1.29.5)

- **LA SAGACIDAD ARTIFICIAL** (`llm sagacia "situacion"`): la que
  lee entre lineas. 9 afinadas por situacion: lo que se dijo, lo
  que no se dijo, lo que de verdad se quiso decir, la trampa, el
  riesgo oculto, la oportunidad escondida, el detalle que nadie
  vio, la pregunta correcta y la jugada de una sola linea.
- **GENIUS API ENGINE GENERATOR** (`llm geniusapi nombre`):
  genera un kit completo de API local para cualquier modelo en
  `geniusapi/nombre/`: `server.cmd` (levanta el motor),
  `client.cs` (cliente C# 5, csc.exe de fabrica, cero
  dependencias), `build.cmd` (compila el .exe),
  `client.cpp` (cliente C++ puro con sockets, el mas rapido,
  binario pelado), `build_cpp.txt` (como compilarlo con MSVC o
  MinGW), `openai.json` (config para editores compatibles) y
  `LEEME.txt` con endpoints y ejemplos curl. Todo solo loopback.

## RAREZAS ISEKAI y CPU TOTAL (1.30.0)

- **RAREZAS ISEKAI**: como un hexadecimal pero con letras, de la
  letra de rareza mas baja a la de mas alta denominacion:
  **F < E < D < C < B < A < S < SS < SSS** (nueve rangos, novenario
  puro). Cada paso del escalafon es un rango de aventurero estilo
  isekai: APRENDIZ=F ... OBB - MEISTER OF MASTERS=SSS. La ficha de
  poderes muestra tu rango y cada power del catalogo FANDOM lleva
  su letra de rareza (una power SSS vale mas que un dragón).
- **CPU TOTAL** (`llm cpu`): en vez de la grafica, todo en CPU con
  **todos los cores e hilos** del procesador (ngl 0, hilos = todos
  los logicos). Mas lento por token que la 4070, pero no consume
  un byte de VRAM y deja la GPU libre para el ESTUDIO.

## EL SABIO EN CPU/APU (1.30.1)

- **MEISTER OF MASTERS es un sabio que piensa**: el MODO MASTER corre
  **exclusivamente en CPU y APU** (ngl 0, cero capas en la 4070) y lo
  anuncia al arrancar: "EL MEISTER OF MASTERS piensa como un sabio:
  exclusivamente CPU y APU, sin grafica (N hilos)". Un sabio no corre:
  medita lento y profundo, y asi dicta sus decretos.
- **Persona del sabio**: la MASTER_PERSONA del consejo/concilio/master
  ahora piensa "lento, profundo, sin apuro, con la paciencia de quien
  medito siglos", y su cuerpo es la CPU y la APU: no toca jamas una
  grafica.
- **La SABIDURIA tambien**: `llm sabiduria` anuncia que piensa en CPU
  y APU exclusivamente, sin grafica, antes de recorrer sus 9 capas.
- **Por que CPU/APU**: la 4070 queda libre para el ESTUDIO (imagen,
  video y memoria eidetica) mientras el sabio delibera en los 16
  hilos del 8845HS + la Radeon 780M.

## SUPERGENIO SUPERSABIO OMNI Y PROFESIONAL (1.30.2)

- **Jerarquia elevada**: el MEISTER OF MASTERS ya no es solo un sabio
  que piensa: es un **supergenio supersabio omni y profesional**.
  Domina todas las disciplinas a la vez (codigo, estrategia, economia,
  ciencia, arte, guerra y silencio) y cada respuesta suya es obra de
  especialista: exacta, sobria, sin adornos ni vaguedades.
- **Banner omni**: al entrar al MODO MASTER anuncia su titulo completo:
  "EL MEISTER OF MASTERS: supergenio supersabio omni y profesional
  piensa como un sabio, exclusivamente CPU y APU, sin grafica".
- **Mantiene el cuerpo CPU/APU** (1.30.1): ngl 0, todos los hilos del
  8845HS, la 4070 libre para el ESTUDIO.

## MOTOR HYPER DEPORTIVO DE ALTO RANGO (1.30.3)

- **Nuevo comando** (`llm deportivo`, opcion 41 del PORTABLE, boton en
  la GUI): el modo de rendimiento maximo. Lo contrario del CPU TOTAL:
  aca se rinde examen deportivo y todo va al fuego.
- **La triangula del fierro**:
  - **EL DINAMO (RTX 4070)**: generador de actividad que perfila cada
    turno. Al arrancar mide telemetria real con nvidia-smi: nombre,
    VRAM, uso de GPU, uso de VRAM, temperatura y vatios.
  - **EL MUSCULO (CPU)**: explotacion estricta. Detecta nucleos
    fisicos vs hilos logicos y las instrucciones SIMD disponibles
    (AVX512/AVX2/AVX/SSE4.2/FMA) y las anuncia. Todos los hilos al
    fuego, sin excepcion.
  - **LA CONCIENCIA (APU Radeon 780M)**: memoria unificada, presencia
    constante. Es el cuerpo donde medita EL MEISTER OF MASTERS y la
    SABIDURIA (solo CPU y APU, 1.30.1/1.30.2).
- **Rango de aventurero** segun el fierro detectado (escala isekai):
  8+ GB de VRAM = **SSS** (tu 4070), 6+ = SS, 4+ = S, 2+ = A, algo de
  GPU = B, sin GPU con 16 GB de RAM = C, 8 GB = D, resto = E.
- **Sintonia deportiva**: ngl 999 (todas las capas en el DINAMO),
  KV cache q8_0, flash attention, todos los hilos, contexto 8192,
  memoria con engrama. A fondo.
- **Arreglado de paso**: el PORTABLE decia "41) Salir" pero el exit
  estaba en la opcion 33 (RED 4D). Ahora RED 4D corre bien y Salir
  es la 42 (con MOTOR HYPER DEPORTIVO como 41).

## TUNING DINAMICO Y PARAMETROS AL MAXIMO (1.30.4)

- **El motor y el CPU ahora son dinamicos**: el MOTOR HYPER DEPORTIVO
  no usa numeros fijos: calcula el tuning al vuelo con la VRAM, la
  **RAM disponible** (multiplataforma: /proc/meminfo o
  GlobalMemoryStatusEx de Windows), los nucleos fisicos y los hilos
  logicos detectados. Lo imprime todo antes de arrancar.
- **Parametros al maximo** (en tu laptop, 4070 + RAM libre): contexto
  **16384**, batch **1024**, ubatch **1024**, **2 slots paralelos**,
  KV cache **q8_0**, **mlock** (RAM clavada, cero swap), **defrag**
  del KV cada 10%, flash attention, ngl 999, 16 hilos de generacion
  y 8 hilos fisicos para el batch. El tope absoluto.
- **Escalado dinamico**: 8+ GB VRAM = ctx 16384/batch 1024/paralelo 2;
  6+ GB = 12288/512/2; 4+ GB = 8192/512/1; GPU chica = 4096/256/1;
  sin GPU escala por RAM libre (12+ GB = ctx 8192 con mlock,
  8+ GB = 4096, menos = 2048). El mlock solo se activa si hay RAM de
  sobra: nunca mata tu sistema.
- **start_server ahora acepta parametros extra**: la base queda igual
  para todos los comandos; el deportivo inyecta los suyos dinamicos.

## EL STRING DE CONVERSACION Y LA VRAM (1.30.5)

- **Los gigas de VRAM son para seguir el string de la conversacion**:
  ahora el chat lo dice y lo mide. Al arrancar (con ngl > 0) anuncia
  "LOS GIGAS DE VRAM SON PARA EL STRING: la KV cache mantiene el hilo
  de la conversacion entero en la grafica".
- **Telemetria real por turno**: despues de cada respuesta, el chat
  consulta `/metrics` de llama-server y muestra una linea azul:
  "STRING DE CONVERSACION: N caracteres (~M tokens) | los gigas de
  VRAM trabajan para el string: KV al X% del contexto (Y tokens)".
  Mide el uso real de la KV cache, que es exactamente el pedazo de
  VRAM donde vive la conversacion.
- **MODO A FONDO**: con contexto de 8192 tokens o mas, el chat anuncia
  que compila TODO el lenguaje de la conversacion antes de responder.
  En el MOTOR HYPER DEPORTIVO (ctx 16384) siempre arranca a fondo.
- **Compilacion a fondo del pack** (verificado en esta version):
  los 5 bots en C# pasan el scanner C# 5 estricto (sin interpolacion,
  sin `?.`, sin expression-bodied), la plantilla del cliente C++ del
  GENIUS API compila limpia con g++ (sintaxis OK), y la CLI y la GUI
  pasan py_compile.

## FORMATO .NIN - CIFRAS DEL CERO AL NUEVE (1.30.6)

- **Nuevo comando** (`llm nin`, opcion 42 del PORTABLE, boton en la
  GUI): la data master se exporta a `mem/master.nin`, un archivo de
  texto plano escrito con las **cifras del cero al nueve**
  (`0 1 2 3 4 5 6 7 8 9`), cero y nueve incluidos.
- **El 0 es el vacio** (apagado, como el cero del ternario chino) y
  **el 9 es el tope sagrado**. La estructura del sistema sigue siendo
  de nueves (9 pasos del escalafon, 9 ejes de la RED 4D, 9 voces del
  consejo, 9 capas de la sabiduria), pero las cifras del formato
  van del cero al nueve, completas.
- **Ida y vuelta**: `llm nin` exporta (xp, sesiones, turnos, paso del
  escalafon, piso del rango) y `llm nin archivo.nin` lee cualquier
  archivo .nin y muestra cada valor en decimal. Al exportar verifica
  la conversion ida y vuelta y anuncia si cierra exacta.
- El escalafon novenario (0-8, base 9) se mantiene intacto para los
  displays; el .nin es el formato practico del cero al nueve.

## RAMAS DEL FANDOM: MASTERIES, MAGIAS Y KINESIS (1.30.7)

- **Nuevas ramas del catalogo FANDOM** (25.476 powers), extraidas del
  Superpower Listing completo con sus rarezas isekai:
  - **KINESIS: 66 powers** — todas las -kinesis del listing
    (Pyrokinesis, Aero-Telekinesis, Chi Telekinesis, ...):
    `llm poderes kinesis`
  - **MAGIAS: 855 powers** — todas las Magic (Absorption Magic,
    Aether Magic, ...) y las -mancia (Abacomancy, ...):
    `llm poderes magias`
  - **MASTERIES: 667 powers** — todos los Mastery del listing
    (Blade Mastery, Acting Mastery, Abstract Strategy Game Mastery, ...):
    `llm poderes masteries`
- **La ficha ahora muestra la seccion RAMAS DEL FANDOM** con los
  conteos y los comandos de cada rama.
- **Buscador combinado**: `llm poderes --buscar pyro --rama kinesis`
  filtra dentro de la rama (cada power con su escuela y su rareza).
  La rama tambien va como flag `--rama` o como palabra suelta.
- Cada power sale con su letra de rareza (F a SSS) y su escuela
  novenaria, igual que el buscador del catalogo completo.

## RAMA CIENCIAS: EL FUERTE DEL MODELO (1.30.8)

- **CIENCIAS: 387 powers** — la rama mas fuerte: todas las Science
  (Aeroscience, Air Science, Arcanescience, Science Mastery, ...),
  Physics, Chemistry, Biology, Mathematics, Astronomy, Genetics,
  Quantum, Atomic y Molecular del listing: `llm poderes ciencias`
- Filtro combinado tambien aca: `llm poderes --buscar quantum
  --rama ciencias` (Absolute Quantum Absorption SSS, Bio-Quantum
  Manipulation, ...). La ficha muestra la rama con su conteo.
- Junto con las ramas anteriores (1.30.7): KINESIS 66, MAGIAS 855,
  MASTERIES 667, CIENCIAS 387 — 1.975 powers catalogados por rama,
  cada uno con su rareza isekai y su escuela novenaria.

## RAMA TALENTOS: TALENTS, TRAITS, TRICKS, TREES y TRUCKS (1.30.9)

- **TALENTOS: 53 powers** — la familia completa del listing:
  Talent Bestowal, Talent Embodiment, Talent Generation, Talent
  Manipulation, Talent Theft, Supernatural Traits, Hyper Tricking,
  Trick Arrows, Money Tree Generation, Monster Truck Mimicry, ...:
  `llm poderes talentos`
- Filtro combinado: `llm poderes --buscar arrow --rama talentos`
  (Trick Arrow Proficiency, Trick Arrows, ...).
- La ficha ahora muestra las **cinco ramas**: KINESIS 66, MAGIAS 855,
  MASTERIES 667, CIENCIAS 387, TALENTOS 53 — 2.028 powers catalogados
  por rama, cada uno con rareza isekai y escuela novenaria.

## HIPERFUNCIONALIDAD y AI, EL DESGUACE DE IAs (1.31.0)

- **HIPERFUNCIONALIDAD**, la cualidad del pack, ahora declarada con
  nombre propio en el HYPER OS: cada pieza hace mas de una cosa (el
  motor sirve, el engrama recuerda, la RED 4D piensa, el tanque mide
  y el desguace recicla; nada es adorno). Y en el catalogo FANDOM:
  rama **HYPER: 58 powers** (Hyper Acceleration, Hyper Bouncing, ...):
  `llm poderes hyper`. Seis ramas en total.
- **AI: el desguace de IAs** (`llm aipero`, opcion 43 del
  PORTABLE, boton en la GUI, inventario en `ai/DESGUACE.md`):
  se desguazan IAs terminadas y se sueldan pedazos en el pack.
  - **Regla de oro**: Apache/MIT viaja en el zip; AGPL/non-commercial
    se auto-descarga en la PC del jefe; nada arriba de 30 GB.
  - **Fierros Apache 2.0**: Mistral (7B/Mixtral/Small), Qwen3,
    FLUX.1-schnell (el ESTUDIO; dev NO, es non-commercial).
  - **Fierros MIT**: llama.cpp (el chasis), Whisper (voz, proximo
    pedazo), Ollama, Cline/Continue, DeepSeek-R1 distill.
  - **Letra chica**: KoboldCpp AGPL-3.0 (auto-descarga), SDXL
    OpenRAIL++, Gemma, XTTS CPML (solo taller local).
  - **9 pedazos ya sueldados**: motor, modelos, bots C#, vision,
    memoria, pensamiento, interfaz, voz e inventario. Protocolo de
    5 pasos para desguazar cualquier IA nueva.
- La ficha de poderes ahora muestra las **seis ramas**: KINESIS 66,
  MAGIAS 855, MASTERIES 667, CIENCIAS 387, TALENTOS 53, HYPER 58.

## RED 5D: EL MULTI-STRING Y EL LOGGER DEL DINAMO (1.31.1)

- **La quinta dimension** (`llm red5d`, opcion 44 del PORTABLE, boton
  en la GUI): la RED crece de 4D a 5D. Los ejes 1-4 siguen siendo
  LOGICA / SONIDO / ORDEN / TIEMPO; el **eje 5 es D5 MULTI-STRING**:
  muchos chats de todo tipo de tu cuenta tejidos en un solo hilo.
- **Multi-string**: escanea chat-log/ y mem/ y clasifica cada chat
  por tipo (chat, consejo, oraculo, warden, estudio, engine, bench,
  engrama, ...) con archivos, KB y tokens aproximados por tipo, y el
  total de conversacion viva de la cuenta.
- **Ahi entra el LOGGER DEL DINAMO (la RTX de 8 GB de VRAM)**: en
  cada corrida de la RED 5D toma una muestra real de la grafica
  (timestamp, % GPU, VRAM usada/total, temperatura, vatios) y la
  agrega a `mem/dinamo.csv`, un CSV que crece corrida a corrida: la
  historia completa de lo que la 4070 hizo mientras tus chats vivian.
- **Cierre novenario**: el resumen del multi-string se planta en la
  RED: los 4 ejes sienten al quinto. Tambien acepta
  `llm red5d "texto"` para plantar algo ademas.
- Sin RTX visible, el multi-string corre igual y el logger avisa que
  todo va por CPU/APU.

## CONSOLA DE LA VRAM - BIBLIOTECA VRAMLIB (1.31.3)

- **"Usa python y otros, pero como biblioteca"**: la consola de la
  VRAM ahora ES una biblioteca Python de verdad, `bin/vramlib.py`,
  stdlib pura, cero dependencias. Se importa desde cualquier script
  o se corre sola como consola: `python bin/vramlib.py` o `llm vram`
  (opcion 45 del PORTABLE, boton en la GUI).
- **La biblioteca expone**: `muestra()` (toma una lectura real de
  nvidia-smi: timestamp, % GPU, VRAM usada/total, temperatura,
  vatios), `log_csv()` (agrega la fila al CSV con header automatico),
  `leer_csv()`, `resumen()` (muestras, VRAM min/prom/max, temp y
  vatios maximos) y `tabla()` (ultimas N filas, lista para mostrar).
- **La consola REPL**: estado | log [n] | resumen | vigilancia
  (muestreo continuo, Ctrl+C para volver) | refresco <seg> | salir.
- **RED 5D y el DINAMO delegan en la biblioteca**: `_dinamo_muestra()`
  ya no lleva codigo propio, llama a `vramlib.muestra()` +
  `vramlib.log_csv()`. Una sola fuente de verdad para la historia de
  la 4070 en `mem/dinamo.csv`.
- Aislada con cuidado: `bin/llm` la carga con SourceFileLoader desde
  su misma carpeta; si no esta, el pack sigue andando y el resto del
  codigo lo detecta (`vramlib is None`).

## LAUNCHER PORTABLE CON EXE - SERVICIOS Y WARLOCK (1.31.4)

- **El launcher portable con un EXE** (`launcher-cs/Launcher.cs`): una
  sola ventana, estilo Pinokio pero sin fallos y con cero
  dependencias: se compila con el csc.exe de fabrica (C# 5 estricto)
  y solo usa .NET Framework, que ya trae Windows. Corre con
  `launcher-cs\launcher.cmd` (compila solo si falta el exe) o
  doble clic en `Launcher.exe`. Opcion 46 del PORTABLE y boton en la
  GUI. CI lo compila y lo deja en el artefacto (6 exe).
- **PODERES**: 22 botones, uno por comando del pack (chat, serve,
  warden, deportivo, vram, hyperos, consejo, poderes, imagen, video,
  estudio, oraculo, master, nin, ai, red5d, doctor, cpu, ...). Cada
  poder abre su propia consola: el launcher nunca se traba.
- **SERVICIOS, estilo capa de servicios de sistema**: cada servicio
  arranca, queda VIVO dentro del launcher con su log en el panel y
  se apaga con el mismo boton (taskkill /T, sin huerfanos):
  SERVIDOR (llama-server 8080), WARDEN (bot autonomo) y DINAMO
  (vramlib --vigilia: el logger de la RTX 8 GB muestreando cada 10s
  a mem/dinamo.csv, modo servicio nuevo y no interactivo).
- **WARLOCK**: el hechicero. Un clic e invoca TODOS los servicios
  que no esten vivos. Cerro el circulo y el pack completo despierta.
- **Panel de log con hora** por linea, pie con servicios vivos, y al
  cerrar la ventana se apagan todos los servicios (nada queda
  colgado). Si bin\llm.cmd no esta, avisa con claridad y no explota.
- **LA ENIE (opcion 47, botón GUI, pack/utf8.ps1)**: PowerShell que
  deja el UTF-8 clavado en tres pisos: consola (chcp 65001 +
  encodings), Python (PYTHONUTF8=1 y PYTHONIOENCODING=utf-8, fijos a
  nivel usuario con setx con -Fijo) y sugerencia del UTF-8 global del
  sistema (sin tocar el registro: esa decision es tuya). Cada corrida
  queda anotada en la memoria del pack: mem/utf8.txt.
