# Receta anti-RAM de BYAKKO-GAME

Fisica del asunto, sin humo:

## 1. MoE = solo despierta lo que usa

El cerebro tiene 35B de parametros, pero por cada token solo activa ~3B
(8 expertores de 128). Un modelo denso de 7B gasta MAS RAM activa que este
MoE de 35B. Ese es el truco entero.

## 2. mmap = el cerebro vive en disco

llama.cpp y KoboldCpp mapean el archivo GGUF directo al disco. La RAM solo
recibe las paginas que el turno pide. Un expertor que nunca se activa nunca
entra en RAM. Por eso un GGUF de 22.7 GB corre en una laptop de 16 GB.

## 3. Quant imatrix (UD) = inteligencia sin grasa

Los quants UD de unsloth/mradermacher usan matriz de importancia: los pesos
que mas aportan al razonamiento quedan con mas bits, los de relleno se
aprietan. Resultado: Q4_K_M pierde menos del 2-3% de calidad frente al fp16
y pesa 4 veces menos.

## 4. cpu-moe = cada pieza en su lugar

```
--ngl 999 --cpu-moe
```

- La atencion (velocidad critica) se va entera a la GPU (8 GB de la 4070).
- Los expertores (90% del peso, RAM hambrienta) quedan en CPU/disco.

## 5. Contexto ajustado + KV cuantizado

```
-c 2048            (con turbo: -ctk q4_0 -ctv q4_0, KV en 4 bits)
```

El contexto es RAM pura. 2048 tokens alcanza para el juego y ahorra gigas.

## Tabla real en tu laptop (16 GB, 4070 8 GB)

| Modo | RAM usada | VRAM usada | Velocidad esperada |
|---|---|---|---|
| `-ngl 999 --cpu-moe -c 2048` | ~5-7 GB | ~4-5 GB | 8-15 tok/s |
| modo turbo (fa + KV q4_0) | ~1 GB menos | igual | +15-25% tok/s |
| todo CPU (sin GPU) | ~8-10 GB | 0 | 3-6 tok/s |

## Lo que NO hay que hacer

- No cargar el GGUF completo sin mmap (desactiva mmap y moris en RAM).
- No subir el contexto a 32k "por las dudas": cada token de contexto cuesta
  RAM y no vuelve.
- No combinar turbo con `-sm tensor` (el KV cuantizado rompe el split).
- No usar MoE denso cuantizado agresivo por debajo de Q4: ahi si se cae la
  inteligencia y empezas a hablar con el mlao.
