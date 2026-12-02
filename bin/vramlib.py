#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""VRAMLIB - biblioteca y consola de la VRAM del LLMPack.

Biblioteca pura de stdlib para vigilar la grafica (el DINAMO, la RTX
de 8 GB): muestra puntual, logger CSV, historico y resumen.

Como biblioteca:
    import vramlib
    fila = vramlib.muestra()          # dict con el estado de la VRAM
    vramlib.log_csv(ruta, fila)       # agrega la muestra al logger
    filas = vramlib.leer_csv(ruta)    # todo el historico
    vramlib.resumen(filas)            # minimos, maximos, promedios

Como consola:
    python bin/vramlib.py             # REPL: estado, log, resumen,
                                      # vigilancia, refresco, salir
Sin grafica detectada, la biblioteca funciona igual: muestra() da
None y la consola avisa que todo corre en CPU/APU.
"""

import os
import subprocess
import time

SMI = "nvidia-smi"
CAMPOS = ("timestamp", "gpu_pct", "vram_usada_mb", "vram_total_mb", "temp_c", "watts")
HEADER_CSV = ",".join(CAMPOS)


def muestra(smi=SMI):
    """Estado actual de la VRAM como dict, o None si no hay grafica."""
    try:
        out = subprocess.run(
            [smi, "--query-gpu=timestamp,utilization.gpu,memory.used,"
                   "memory.total,temperature.gpu,power.draw",
             "--format=csv,noheader,nounits"],
            capture_output=True, timeout=5)
        if out.returncode != 0:
            return None
        partes = [x.strip() for x in
                  out.stdout.decode(errors="replace").strip().split("\n")[0].split(",")]
        if len(partes) != 6:
            return None
        return dict(zip(CAMPOS, partes))
    except Exception:
        return None


def log_csv(ruta, fila):
    """Agrega una muestra al logger CSV (crea el header si es nuevo)."""
    d = os.path.dirname(ruta)
    if d:
        os.makedirs(d, exist_ok=True)
    nuevo = not os.path.exists(ruta)
    with open(ruta, "a", encoding="utf-8") as f:
        if nuevo:
            f.write(HEADER_CSV + "\n")
        f.write(",".join(str(fila[c]) for c in CAMPOS) + "\n")


def leer_csv(ruta):
    """Lee el logger CSV y devuelve una lista de dicts (sin el header)."""
    if not os.path.exists(ruta):
        return []
    filas = []
    with open(ruta, encoding="utf-8") as f:
        for linea in f:
            linea = linea.strip()
            if not linea or linea.startswith("timestamp"):
                continue
            partes = linea.split(",")
            if len(partes) == 6:
                filas.append(dict(zip(CAMPOS, partes)))
    return filas


def _a_num(x, defecto=0.0):
    try:
        return float(str(x).strip())
    except ValueError:
        return defecto


def resumen(filas):
    """Minimo, maximo y promedio de VRAM usada; picos de temp y vatios."""
    if not filas:
        return None
    usadas = [_a_num(f["vram_usada_mb"]) for f in filas]
    temps = [_a_num(f["temp_c"]) for f in filas]
    watts = [_a_num(f["watts"]) for f in filas]
    totales = [_a_num(f["vram_total_mb"]) for f in filas]
    return {
        "muestras": len(filas),
        "vram_min_mb": min(usadas),
        "vram_max_mb": max(usadas),
        "vram_prom_mb": sum(usadas) / len(usadas),
        "vram_total_mb": max(totales) if totales else 0,
        "temp_max_c": max(temps),
        "watts_max": max(watts),
    }


def tabla(filas, n=10):
    """Ultimas n muestras formateadas, de la mas vieja a la mas nueva."""
    out = []
    for f in filas[-n:]:
        out.append("  {timestamp} | GPU {gpu_pct}% | VRAM {vram_usada_mb} MB"
                   " | {temp_c} C | {watts} W".format(**f))
    return out


def vigilia(ruta_csv=None, refresco=10):
    """Modo servicio: muestrea para siempre, sin interaccion.
    Es lo que corre el DINAMO del launcher: bin/vramlib.py --vigilia 10
    """
    if ruta_csv is None:
        base = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
        ruta_csv = os.path.join(base, "mem", "dinamo.csv")
    print("DINAMO EN VIGILIA: una muestra cada " + str(refresco)
          + "s -> " + ruta_csv + " (Ctrl+C para cortar)")
    while True:
        fila = muestra()
        if fila:
            log_csv(ruta_csv, fila)
            print("GPU {gpu_pct}% | VRAM {vram_usada_mb}/{vram_total_mb} MB"
                  " | {temp_c} C | {watts} W".format(**fila))
        else:
            print("Sin grafica visible: todo corre en CPU/APU.")
        time.sleep(refresco)


def consola(ruta_csv=None, refresco=10):
    """REPL de la VRAM: estado, log, resumen, vigilancia, refresco, salir."""
    if ruta_csv is None:
        base = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
        ruta_csv = os.path.join(base, "mem", "dinamo.csv")
    print("=" * 56)
    print("  CONSOLA DE LA VRAM - biblioteca vramlib (stdlib)")
    print("=" * 56)
    print("Comandos: estado | log [n] | resumen | vigilancia |"
          " refresco <seg> | salir")
    fila = muestra()
    if fila:
        print("Dinamo vivo: GPU {gpu_pct}% | VRAM {vram_usada_mb}/"
              "{vram_total_mb} MB | {temp_c} C | {watts} W".format(**fila))
        log_csv(ruta_csv, fila)
    else:
        print("Sin grafica visible: todo corre en CPU/APU.")
    while True:
        try:
            linea = input("vram:~$ ").strip()
        except (EOFError, KeyboardInterrupt):
            print()
            break
        if not linea:
            continue
        partes = linea.split()
        cmd = partes[0].lower()
        if cmd == "salir" or cmd == "exit":
            break
        elif cmd == "estado":
            fila = muestra()
            if fila:
                print("GPU {gpu_pct}% | VRAM {vram_usada_mb}/{vram_total_mb} MB"
                      " | {temp_c} C | {watts} W".format(**fila))
                log_csv(ruta_csv, fila)
            else:
                print("Sin grafica visible.")
        elif cmd == "log":
            n = int(partes[1]) if len(partes) > 1 else 10
            filas = leer_csv(ruta_csv)
            if not filas:
                print("Logger vacio todavia.")
            else:
                print("Ultimas " + str(min(n, len(filas))) + " de "
                      + str(len(filas)) + " muestras:")
                for l in tabla(filas, n):
                    print(l)
        elif cmd == "resumen":
            r = resumen(leer_csv(ruta_csv))
            if not r:
                print("Logger vacio todavia.")
            else:
                print("Muestras: {muestras} | VRAM min/prom/max: "
                      "{vram_min_mb:.0f}/{vram_prom_mb:.0f}/{vram_max_mb:.0f} MB"
                      " de {vram_total_mb:.0f} MB | temp max {temp_max_c:.0f} C"
                      " | watts max {watts_max:.0f}".format(**r))
        elif cmd == "vigilancia":
            try:
                ciclo = refresco
                print("Vigilando cada " + str(ciclo) + "s (Ctrl+C para cortar)...")
                while True:
                    fila = muestra()
                    if fila:
                        log_csv(ruta_csv, fila)
                        print("GPU {gpu_pct}% | VRAM {vram_usada_mb} MB"
                              " | {temp_c} C | {watts} W".format(**fila))
                    else:
                        print("Sin grafica visible.")
                    time.sleep(ciclo)
            except KeyboardInterrupt:
                print("Vigilancia cortada.")
        elif cmd == "refresco":
            if len(partes) > 1:
                try:
                    refresco = max(1, int(partes[1]))
                    print("Refresco: " + str(refresco) + "s")
                except ValueError:
                    print("Uso: refresco <segundos>")
            else:
                print("Refresco actual: " + str(refresco) + "s")
        else:
            print("Comando desconocido. estado | log | resumen |"
                  " vigilancia | refresco | salir")


if __name__ == "__main__":
    import sys
    if "--vigilia" in sys.argv:
        i = sys.argv.index("--vigilia")
        seg = 10
        if len(sys.argv) > i + 1:
            try:
                seg = max(1, int(sys.argv[i + 1]))
            except ValueError:
                pass
        vigilia(refresco=seg)
    else:
        consola()
