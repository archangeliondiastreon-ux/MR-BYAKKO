"""LLMPack - GUI compacta (tkinter, cero dependencias).

Uso:  pythonw gui.py        (sin consola)
      python gui.py         (con consola)
"""
import os
import subprocess
import sys
import tkinter as tk

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
LLM = os.path.join(ROOT, "bin", "llm.cmd")
CHATUI = os.path.join(ROOT, "bin", "chatui.py")
CREATE_NEW_CONSOLE = 0x00000010


def run(args, use_python=False):
    cmd = ["python", CHATUI] if use_python else [LLM] + args
    subprocess.Popen(cmd, cwd=ROOT, creationflags=CREATE_NEW_CONSOLE)


def run_kobold():
    subprocess.Popen(["python", os.path.join(ROOT, "pack", "kobold.py")],
                     cwd=ROOT, creationflags=CREATE_NEW_CONSOLE)


def run_wizard():
    subprocess.Popen(["python", os.path.join(ROOT, "pack", "wizard.py")],
                     cwd=ROOT, creationflags=CREATE_NEW_CONSOLE)


def run_hf_upload():
    subprocess.Popen(["python", os.path.join(ROOT, "hf-model", "subir.py")],
                     cwd=ROOT, creationflags=CREATE_NEW_CONSOLE)


def run_launcher():
    exe = os.path.join(ROOT, "launcher-cs", "launcher.cmd")
    subprocess.Popen(["cmd", "/c", exe], cwd=ROOT,
                     creationflags=CREATE_NEW_CONSOLE)


def run_utf8():
    ps1 = os.path.join(ROOT, "pack", "utf8.ps1")
    subprocess.Popen(["powershell", "-ExecutionPolicy", "Bypass", "-File", ps1],
                     cwd=ROOT, creationflags=CREATE_NEW_CONSOLE)


def run_warden_cs():
    subprocess.Popen(["cmd", "/c", os.path.join(ROOT, "warden-cs", "warden.cmd")],
                     cwd=ROOT, creationflags=CREATE_NEW_CONSOLE)


def run_engine():
    subprocess.Popen(["cmd", "/c", os.path.join(ROOT, "motor-cs", "engine.cmd")],
                     cwd=ROOT, creationflags=CREATE_NEW_CONSOLE)


def run_engine_bench():
    subprocess.Popen(["cmd", "/c", os.path.join(ROOT, "motor-cs", "engine.cmd"), "--bench"],
                     cwd=ROOT, creationflags=CREATE_NEW_CONSOLE)


def run_caja():
    subprocess.Popen(["cmd", "/c", os.path.join(ROOT, "caja-cs", "caja.cmd"), "--demo"],
                     cwd=ROOT, creationflags=CREATE_NEW_CONSOLE)


def run_warden_caja():
    subprocess.Popen(["cmd", "/c", os.path.join(ROOT, "warden-cs", "warden.cmd"), "--caja", "--auto"],
                     cwd=ROOT, creationflags=CREATE_NEW_CONSOLE)


def run_educar():
    subprocess.Popen(["cmd", "/c", os.path.join(ROOT, "bin", "llm.cmd"), "educar"],
                     cwd=ROOT, creationflags=CREATE_NEW_CONSOLE)


def run_trader():
    subprocess.Popen(["cmd", "/c", os.path.join(ROOT, "bin", "llm.cmd"), "trader"],
                     cwd=ROOT, creationflags=CREATE_NEW_CONSOLE)


def run_quilombo():
    subprocess.Popen(["cmd", "/c", os.path.join(ROOT, "caja-cs", "caja.cmd"), "--quilombo"],
                     cwd=ROOT, creationflags=CREATE_NEW_CONSOLE)


def run_vscode():
    subprocess.Popen(["cmd", "/c", os.path.join(ROOT, "bin", "llm.cmd"), "vscode"],
                     cwd=ROOT, creationflags=CREATE_NEW_CONSOLE)


def main():
    win = tk.Tk()
    win.title("LLMPack - Portable Premium")
    win.configure(bg="#12121a")
    win.resizable(False, False)
    tk.Label(win, text="LLM PACK  \u2022  MODO PORTABLE", bg="#12121a", fg="#e8c872",
             font=("Consolas", 14, "bold")).pack(padx=24, pady=(14, 2))
    tk.Label(win, text="Base de datos portable: models\\ mem\\ chat-log\\\nNo instala nada.",
             bg="#12121a", fg="#8888a0", font=("Consolas", 8), justify="center").pack(pady=(0, 10))

    buttons = [
        ("Chat con memoria (engrama + refresh)", lambda: run(["chat", "--mem", "--ngl", "999", "--cpu-moe", "-c", "2048"])),
        ("Chat TURBO (\u00faltimo giga)", lambda: run(["chat", "--mem", "--turbo", "--ngl", "999", "--cpu-moe", "-c", "2048"])),
        ("Servidor OpenAI-compat (Cline/Kobold)", lambda: run(["serve", "--port", "8080", "--ngl", "999", "--cpu-moe", "-c", "2048"])),
        ("Boss: el Don atiende las llamadas", lambda: run(["boss", "--port", "8080"])),
        ("IDE Premium Deluxe", lambda: run(["ide"])),
        ("Chat web Premium (Chrome, 8088)", lambda: run(["--port", "8088"], use_python=True)),
        ("KoboldCpp (motor listo para usar)", lambda: run_kobold()),
        ("WITCHER: instalacion guiada", lambda: run_wizard()),
        ("Modelos descargados", lambda: run(["models"])),
        ("Modelo HF: subir BYAKKO-GAME a Hugging Face", lambda: run_hf_upload()),
        ("WARDEN VIDEOJUEGO: bot autonomo (95% del trabajo)", lambda: run(["warden", "--ngl", "999", "--cpu-moe", "-c", "4096", "--auto"])),
        ("WARDEN C# nativo (compilado, cero dependencias)", lambda: run_warden_cs()),
        ("BYAKKO ENGINE: el LLM corre como un triple A", lambda: run_engine()),
        ("ENGINE v2: benchmark BYAKKO MARK (grado S/A/B/C)", lambda: run_engine_bench()),
        ("BYAKKO CAJA: la virtual box de la IA (sandbox)", lambda: run_caja()),
        ("WARDEN BLINDADO: autonomo DENTRO de la CAJA", lambda: run_warden_caja()),
        ("VS CODE: enchufar la IA local al editor (Continue/Cline)", lambda: run_vscode()),
        ("QUILOMBO: prueba de fuego de la CAJA (ataques)", lambda: run_quilombo()),
        ("TRADER ARST: bot de trading paper (auto, Stellar DEX)", lambda: run_trader()),
        ("EDUCADOR NUMERICO: el LLM escribe numeros como la gente", lambda: run_educar()),
        ("CONSEJO Y CONCILIO: 9 voces + EL MASTER (LLM)", lambda: run(["consejo"])),
        ("DATA MASTER: escalafon novenario (base 9)", lambda: run(["master"])),
        ("CHECKER LIST: 9 chequeos con colores", lambda: run(["check"])),
        ("ESTUDIO IMAGEN: alta fidelidad (FLUX/SDXL)", lambda: run(["imagen"])),
        ("ESTUDIO VIDEO: corta/une/gif/comprime (ffmpeg)", lambda: run(["video"])),
        ("MEMORIA EIDETICA: todo lo generado, buscable", lambda: run(["estudio"])),
        ("PODERES: angeles, skills, masteries, talents, proficiencies", lambda: run(["poderes"])),
        ("ORACULO DEL STAFF: las 9 voces responden (cifra novenaria)", lambda: run(["oraculo"])),
        ("HYPER OS: el sistema operativo de tu IA local", lambda: run(["hyperos"])),
        ("RED 4D: armado de pensamiento acelerado (4 ejes, novenario)", lambda: run(["red4d"])),
        ("HYPER START: cache calenta + HYPER MIND (10-15 GB, 4070 8GB)", lambda: run(["hyperstart"])),
        ("MESA DE CAMPEON: los 9 campeonatos (maestro campeon)", lambda: run(["campeon"])),
        ("SUPERGENIUS: estrategista corredor (3 lineas + plan de 9 pasos)", lambda: run(["genius"])),
        ("SABIDURIA ARTIFICIAL: piensa en 9 capas de sabiduria", lambda: run(["sabiduria"])),
        ("SAGACIDAD ARTIFICIAL: lee entre lineas (9 afinadas)", lambda: run(["sagacia"])),
        ("GENIUS API: genera un kit de API local para un modelo", lambda: run(["geniusapi", "miapi"])),
        ("CPU TOTAL: sin grafica, todos los cores e hilos", lambda: run(["cpu"])),
        ("MOTOR HYPER DEPORTIVO: alto rango, a fondo", lambda: run(["deportivo"])),
        ("FORMATO .NIN: data master del cero al nueve", lambda: run(["nin"])),
        ("AI: el desguace de IAs (Apache y otros)", lambda: run(["ai"])),
        ("RED 5D: multi-string de tus chats + logger VRAM", lambda: run(["red5d"])),
        ("CONSOLA DE LA VRAM: vigila el dinamo de 8 GB", lambda: run(["vram"])),
        ("LAUNCHER (exe): poderes + servicios + warlock", lambda: run_launcher()),
        ("LA ENIE: UTF-8 fijo en consola y Python", lambda: run_utf8()),
    ]
    for text, fn in buttons:
        tk.Button(win, text=text, command=fn, width=42, anchor="w",
                  bg="#1e1e2e", fg="#e6e6f0", activebackground="#2c2c40",
                  activeforeground="#e8c872", relief="flat",
                  font=("Consolas", 9)).pack(padx=16, pady=3, ipady=5)
    tk.Label(win, text="Apache 2.0 / MIT \u2014 corre 100% local",
             bg="#12121a", fg="#55556a", font=("Consolas", 7)).pack(pady=(6, 10))
    win.mainloop()


if __name__ == "__main__":
    sys.exit(main())
