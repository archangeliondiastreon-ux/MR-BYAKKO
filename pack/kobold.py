"""KoboldCpp para LLMPack: descarga el motor, elige modelo y lanza con GPU.

Uso:  python pack/kobold.py [modelo.gguf] [--gpulayers N] [--contextsize N]
      o desde PORTABLE.cmd (opcion Kobold).
"""
import os
import subprocess
import sys
import time
import urllib.request

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
EXE = os.path.join(HERE, "koboldcpp.exe")
VERSION = "1.125.1"
URL = f"https://github.com/LostRuins/koboldcpp/releases/download/v{VERSION}/koboldcpp.exe"
MODELS_DIR = os.path.join(ROOT, "models")

GPU_LAYERS = "16"
CONTEXT = "4096"


def human(n):
    for unit in ("B", "KB", "MB", "GB"):
        if n < 1024:
            return f"{n:.1f} {unit}"
        n /= 1024
    return f"{n:.1f} TB"


def download():
    print(f"KoboldCpp v{VERSION}: descarga unica ({human(659164749)}).")
    print("La proxima vez arranca directo.\n")
    tmp = EXE + ".part"
    done = os.path.getsize(tmp) if os.path.exists(tmp) else 0
    while True:
        req = urllib.request.Request(URL, headers={"Range": f"bytes={done}-"})
        try:
            with urllib.request.urlopen(req, timeout=60) as r:
                total = int(r.headers.get("Content-Range", "0/0").split("/")[-1]) or None
                mode = "ab" if done else "wb"
                with open(tmp, mode) as f:
                    t0 = time.time()
                    while True:
                        chunk = r.read(1 << 20)
                        if not chunk:
                            break
                        f.write(chunk)
                        done += len(chunk)
                        if time.time() - t0 > 2:
                            pct = f" {done*100//total}%" if total else ""
                            print(f"\r  {human(done)} / {human(total) if total else '?'}{pct}",
                                  end="", flush=True)
                            t0 = time.time()
        except Exception as e:
            print(f"\n  [i] corte de red ({e}), reanudando desde {human(done)}...")
            time.sleep(3)
            continue
        print()
        break
    os.replace(tmp, EXE)
    print(f"OK: koboldcpp.exe instalado ({human(os.path.getsize(EXE))}).")


def choose_model():
    ggufs = []
    for base, _, names in os.walk(MODELS_DIR):
        ggufs += [os.path.join(base, n) for n in sorted(names) if n.endswith(".gguf")]
    if not ggufs:
        sys.exit("No hay modelos en models/. Bajalos con: bin\\llm.cmd pull mixtral")
    print("\nModelos disponibles:")
    for i, g in enumerate(ggufs, 1):
        print(f"  {i}) {os.path.basename(g)}  ({human(os.path.getsize(g))})")
    while True:
        try:
            n = input("Cual cargamos? (numero)> ").strip()
            gguf = ggufs[int(n) - 1]
            break
        except (ValueError, IndexError):
            print("Numero invalido, capo.")
    return gguf


def main():
    args = sys.argv[1:]
    if not os.path.exists(EXE):
        download()
    model = None
    layers, ctx = GPU_LAYERS, CONTEXT
    rest = []
    i = 0
    while i < len(args):
        a = args[i]
        if a.endswith(".gguf"):
            model = a
        elif a == "--gpulayers":
            layers = args[i + 1]; i += 1
        elif a == "--contextsize":
            ctx = args[i + 1]; i += 1
        else:
            rest.append(a)
        i += 1
    if not model or not os.path.exists(model):
        model = choose_model()
    cmd = [EXE, "--gpulayers", layers, "--contextsize", ctx,
           "--flashattention", "--port", "5001", model] + rest
    print(f"\nLevantando Kobold en http://localhost:5001")
    print(f"  modelo: {os.path.basename(model)}")
    print(f"  GPU: {layers} capas | contexto: {ctx} | flash-attention ON")
    print("  API OpenAI-compat: http://localhost:5001/v1  (Cline/chatui)")
    print("  Ctrl+C para bajar.\n")
    try:
        subprocess.run(cmd, cwd=ROOT)
    except KeyboardInterrupt:
        pass


if __name__ == "__main__":
    main()
