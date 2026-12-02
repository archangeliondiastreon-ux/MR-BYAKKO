"""EL WITCHER OF INSTALLATIONS - wizard de instalacion de LLMPack.

Uso:  pythonw pack/wizard.py      (GUI, viene con Python)
      python  pack/wizard.py      (GUI, con consola)
      python  pack/wizard.py --consola   (modo texto si tkinter falta)
"""
import os
import subprocess
import sys
import threading
import time
import urllib.request
import zipfile

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
BIN = os.path.join(ROOT, "bin")
MODELS = os.path.join(ROOT, "models")
TAG = "b12849"
BASE = f"https://github.com/ggml-org/llama.cpp/releases/download/{TAG}"

ENGINES = {
    "vulkan": {
        "label": "Vulkan (38 MB) - 4070 Y 780M, recomendado",
        "files": [f"llama-{TAG}-bin-win-vulkan-x64.zip"],
        "desc": "Un solo zip, sin dependencias. Usa cualquier GPU (NVIDIA, AMD, Intel).",
    },
    "cuda": {
        "label": "CUDA 12.4 (727 MB) - maximo jugo en la 4070",
        "files": [f"llama-{TAG}-bin-win-cuda-12.4-x64.zip",
                  f"cudart-llama-bin-win-cuda-12.4-x64.zip"],
        "desc": "Mas rapido en la 4070, pero son dos zips pesados.",
    },
    "cpu": {
        "label": "CPU (24 MB) - sin GPU",
        "files": [f"llama-{TAG}-bin-win-cpu-x64.zip"],
        "desc": "Corre en el procesador solo. Lento pero siempre funciona.",
    },
}


def human(n):
    for u in ("B", "KB", "MB", "GB"):
        if n < 1024:
            return f"{n:.1f} {u}"
        n /= 1024
    return f"{n:.1f} TB"


def dl(url, dest, log=print):
    tmp = dest + ".part"
    done = os.path.getsize(tmp) if os.path.exists(tmp) else 0
    while True:
        req = urllib.request.Request(url, headers={"Range": f"bytes={done}-"})
        try:
            with urllib.request.urlopen(req, timeout=60) as r:
                total = int(r.headers.get("Content-Range", "0/0").split("/")[-1]) or None
                with open(tmp, "ab" if done else "wb") as f:
                    while True:
                        chunk = r.read(1 << 20)
                        if not chunk:
                            break
                        f.write(chunk)
                        done += len(chunk)
                        log(f"    {human(done)}" + (f" / {human(total)}" if total else ""))
        except Exception as e:
            log(f"    [i] corte ({e}), reanudando...")
            time.sleep(3)
            continue
        break
    os.replace(tmp, dest)


def install_engine(key, log=print):
    spec = ENGINES[key]
    for fname in spec["files"]:
        url = f"{BASE}/{fname}"
        zpath = os.path.join(HERE, fname)
        log(f"  Bajando {fname}...")
        dl(url, zpath, log)
        log(f"  Extrayendo...")
        with zipfile.ZipFile(zpath) as z:
            for info in z.namelist():
                base = os.path.basename(info)
                if base in ("llama-server.exe", "llama-cli.exe", "llama-server.dll",
                            "ggml.dll", "ggml-base.dll", "ggml-cpu.dll",
                            "ggml-vulkan.dll", "ggml-cuda.dll", "ggml-opencl.dll",
                            "vulkan-1.dll", "cudart64_12.dll", "cudart64_135.dll",
                            "cublas64_12.dll", "cublas64_135.dll", "cublasLt64_12.dll",
                            "cublasLt64_135.dll", "cudadevrt.dll", "ggml-hip.dll"):
                    z.extract(info, BIN)
        os.remove(zpath)
    found = [f for f in ("llama-server.exe",) if os.path.exists(os.path.join(BIN, f))]
    return bool(found)


def system_report():
    lines = [f"Python {sys.version.split()[0]}", f"Carpeta: {ROOT}"]
    gpu = "no detectada (CPU)"
    try:
        out = subprocess.run(["nvidia-smi", "--query-gpu=name,memory.total",
                              "--format=csv,noheader"], capture_output=True, text=True, timeout=5)
        if out.stdout.strip():
            gpu = out.stdout.strip().splitlines()[0]
    except Exception:
        pass
    lines.append(f"GPU: {gpu}")
    return "\n".join(lines)


def run_doctor():
    r = subprocess.run([sys.executable, os.path.join(BIN, "llm"), "doctor"],
                       capture_output=True, text=True, cwd=ROOT)
    return r.stdout or r.stderr


# ---------------- MODO CONSOLA (fallback) ----------------
def consola():
    print("EL WITCHER OF INSTALLATIONS - LLMPack\n")
    print(system_report(), "\n")
    print("Motor:")
    for i, (k, e) in enumerate(ENGINES.items(), 1):
        print(f"  {i}) {e['label']}")
    print("  4) Saltar (ya tengo koboldcpp u otro motor)")
    eleccion = {str(i): k for i, k in enumerate(ENGINES, 1)}
    op = input("Elegi (1-4)> ").strip()
    if op in eleccion:
        if install_engine(eleccion[op]):
            print("  OK: llama-server.exe instalado en bin/\n")
        else:
            print("  [X] No quedo instalado. Revisá bin/\n")
    if input("¿Descargar KoboldCpp tambien? (629MB) s/n> ").strip().lower() == "s":
        subprocess.run([sys.executable, os.path.join(HERE, "kobold.py")], cwd=ROOT)
    print("\n=== DOCTOR FINAL ===")
    print(run_doctor())
    print("\nListo. Doble clic en pack\\PORTABLE.cmd y a laburar.")


# ---------------- MODO GUI ----------------
def gui():
    import tkinter as tk
    from tkinter import scrolledtext

    win = tk.Tk()
    win.title("EL WITCHER OF INSTALLATIONS - LLMPack")
    win.geometry("640x480")
    win.configure(bg="#12121a")
    step = {"n": 0}

    title = tk.Label(win, text="", bg="#12121a", fg="#e8c872",
                     font=("Consolas", 13, "bold"), wraplength=600, justify="left")
    title.pack(pady=(16, 6), padx=20)
    body = scrolledtext.ScrolledText(win, bg="#1a1a26", fg="#d8d8e8",
                                     font=("Consolas", 9), height=16, wrap="word", state="disabled")
    body.pack(padx=20, pady=6, fill="both", expand=True)

    def log(msg):
        body.configure(state="normal")
        body.insert("end", msg + "\n")
        body.see("end")
        body.configure(state="disabled")

    btns = tk.Frame(win, bg="#12121a")
    btns.pack(pady=10)
    action = {"fn": None}

    def next_step():
        step["n"] += 1
        for b in btns.winfo_children():
            b.destroy()
        if step["n"] == 1:
            title.config(text="Paso 1: Tu sistema")
            log(system_report())
            log("\nTodo lo que se baja de acá queda DENTRO de esta carpeta.")
            log("Nada se instala en Windows. Portable de libro.")
            add("Siguiente >>", next_step)
        elif step["n"] == 2:
            title.config(text="Paso 2: Elegí el motor")
            keys = list(ENGINES)
            for i, k in enumerate(keys, 1):
                tk.Button(btns, text=f"{i}) {ENGINES[k]['label']}", width=52, anchor="w",
                          bg="#1e1e2e", fg="#e6e6f0", activebackground="#2c2c40",
                          relief="flat", font=("Consolas", 9),
                          command=lambda k=k: pick_engine(k)).pack(pady=2, ipady=4)
            tk.Button(btns, text="4) Saltar (ya tengo KoboldCpp/otro motor)", width=52,
                      anchor="w", bg="#1e1e2e", fg="#8888a0", relief="flat",
                      font=("Consolas", 9), command=next_step).pack(pady=2, ipady=4)
            log("Vulkan corre en tu 4070 Y en la 780M con 38MB. CUDA pesa 727MB\n"
                "pero exprime mas la 4070. Sin GPU: CPU.\n")
        elif step["n"] == 3:
            title.config(text="Paso 3: KoboldCpp (opcional)")
            log("Kobold te da UI de chat + API en el puerto 5001, motor listo\n"
                "para usar (629MB, descarga unica con resume).\n")
            add("Descargar KoboldCpp", start_kobold)
            add("Saltar >>", next_step)
        elif step["n"] == 4:
            title.config(text="Paso 4: Diagnostico final")
            add("Terminar", win.destroy)
            log(run_doctor())
            log("\nDoble clic en pack\\PORTABLE.cmd y a laburar, capo.")
        else:
            win.destroy()

    def busy(label, target, *a):
        for b in btns.winfo_children():
            b.config(state="disabled")
        log(f"\n{label}")
        def work():
            try:
                target(*a)
            finally:
                win.after(0, next_step)
        threading.Thread(target=work, daemon=True).start()

    def pick_engine(k):
        title.config(text="Descargando motor...")
        busy(f"Bajando {ENGINES[k]['label']}...", install_engine, k, log)
        log("  (esto puede tardar; si se corta la red, reanuda solo)")

    def start_kobold():
        title.config(text="Descargando KoboldCpp...")
        busy("KoboldCpp:", lambda: dl(
            "https://github.com/LostRuins/koboldcpp/releases/download/v1.125.1/koboldcpp.exe",
            os.path.join(HERE, "koboldcpp.exe"), log))

    def add(text, fn):
        tk.Button(btns, text=text, width=52, bg="#2c2c40", fg="#e8c872",
                  activebackground="#3c3c54", relief="flat", font=("Consolas", 9, "bold"),
                  command=lambda: (btns.destroy_children() if False else [b.destroy() for b in btns.winfo_children()], fn())).pack(ipady=5)

    log("Bienvenido, lobo blanco. Vamos a dejar el LLMPack andando en 4 pasos.\n")
    next_step()
    win.mainloop()


if __name__ == "__main__":
    if "--consola" in sys.argv:
        consola()
        raise SystemExit(0)
    try:
        import tkinter  # noqa
        gui()
    except Exception as e:
        print(f"(sin GUI: {e}) - modo consola\n")
        consola()
