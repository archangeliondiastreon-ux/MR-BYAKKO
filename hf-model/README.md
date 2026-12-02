---
license: apache-2.0
language:
- es
- en
tags:
- moe
- roleplay
- game
- gguf
- local
- llama.cpp
- koboldcpp
base_model: Qwen/Qwen3-30B-A3B
library_name: gguf
---

# BYAKKO-GAME 35B-A3B

MoE gamificado para correr en local. No es un modelo entrenado desde cero (eso necesita meses de GPU): es un motor de juego armado sobre un MoE real con 3B de parametros activos, quant imatrix y receta anti-RAM. La gracia es que el cerebro pesado (35B) vive en disco y solo baja a RAM lo que usa en cada turno, como un videojuego que streamea assets.

## Ficha del juego

| Stat | Valor |
|---|---|
| Clase | MoE (Mixture of Experts) |
| Cerebro total | 35B (30B-A3B base) |
| Expertos activos por token | ~3B (solo 8 de 128 expertores despiertan) |
| Cuantizacion | UD-Q4_K_M (imatrix, inteligencia intacta) |
| Disco | ~22.7 GB |
| RAM activa en runtime | ~4-6 GB con contexto 2048 |
| VRAM | configuracion flexible (0 a 8 GB) |
| Motor | llama.cpp o KoboldCpp |
| Modo de juego | RPG / narrativo / boss fight |

## Por que no gasta RAM como otros

Un modelo denso de 35B carga TODO a RAM (~20 GB minimo). Un MoE no:

1. **3B activos**: por cada token solo se usan ~3B de parametros. El resto de los expertores duermen en disco.
2. **mmap**: llama.cpp y KoboldCpp mapean el GGUF al disco y pagan por pagina bajo demanda. Los expertores que no se usan jamas tocan RAM.
3. **Quant imatrix (UD)**: perdida minima de inteligencia por GB, cuantizado con matriz de importancia y no al azar.
4. **cpu-moe**: los expertores (que son el 90% del peso) quedan en CPU/disco, y la atencion (lo que necesita velocidad) en GPU.
5. **KV cache cuantizado**: el contexto se guarda en q4_0 en lugar de fp16.

## Receta anti-RAM (llama.cpp)

```
llm chat byakko-game --mem --ngl 999 --cpu-moe -c 2048
```

Con doble GPU (4070 + 780M) sumar `-ts 8,2`. Turbo (`-fa on -ctk q4_0 -ctv q4_0 --no-warmup`) NO se combina con `-sm tensor`.

## Receta KoboldCpp

```
koboldcpp --gpulayers 16 --contextsize 4096 --flashattention --port 5001 BYAKKO-GAME-Q4_K_M.gguf
```

## Descarga del cerebro

En tu PC, con el pack instalado:

```
llm.cmd pull qwen
```

o directo desde Hugging Face (quants UD de unsloth, resume incluido).

## Persona videojuego

Este repo incluye `byakko-game.persona.md`: un system prompt que convierte cualquier MoE en un motor de RPG con estadisticas, turnos, inventario y boss final. El bot BYAKKO (carpeta bot-cs del pack) lo carga y queda jugando.

## Hardware minimo

- CPU moderno 8 nucleos
- 16 GB RAM (con la receta anti-RAM alcanza)
- Opcional: GPU de 8 GB (RTX 4070) para acelerar la atencion
- 25 GB de disco

## Licencia

Apache 2.0. El pack completo vive en https://github.com/archangeliondiastreon-ux/MR-BYAKKO

## BYAKKO ENGINE incluido

Subi el modelo con `--engine` y el repo viaja con el runtime completo
en la carpeta `engine/`: `Engine.cs` (C# 5 puro, cero dependencias),
`build.cmd` (compila con el csc.exe de fabrica de Windows) y
`engine.cmd` (arranca: boot AAA, FPS = tok/s, telemetria CPU/GPU/VRAM,
presets ULTRA/ALTO/ECO, benchmark BYAKKO MARK con grado S/A/B/C,
stress test y logros).

    python hf-model\subir.py tu-usuario/byakko-game --engine --gguf models\BYAKKO-GAME.gguf

El que descarga el modelo se lleva el motor: compila con un comando
y corre el LLM COMO un triple A.
