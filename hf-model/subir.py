#!/usr/bin/env python3
# sube BYAKKO-GAME a tu repo de Hugging Face
# uso:
#   pip install -U "huggingface_hub[cli]"
#   hf auth login          (pegar el token ahi, NUNCA en un chat)
#   python hf-model\subir.py tu-usuario/byakko-game
# para subir ademas un GGUF pesado (con resume):
#   python hf-model\subir.py tu-usuario/byakko-game --gguf models\BYAKKO-GAME-Q4_K_M.gguf
# para que el modelo viaje con el BYAKKO ENGINE (motor-cs completo, carpeta engine/):
#   python hf-model\subir.py tu-usuario/byakko-game --engine

import os
import sys

REPO_TIPO = "model"


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    flags = [a for a in sys.argv[1:] if a.startswith("--")]
    if len(args) < 1:
        repo_id = input("repo id (ej: tu-usuario/byakko-game)> ").strip()
        if not repo_id:
            print("repo id vacio, saliendo")
            sys.exit(1)
    else:
        repo_id = args[0]
    gguf = None
    if "--gguf" in flags:
        idx = sys.argv.index("--gguf")
        gguf = sys.argv[idx + 1]
        if os.path.isfile(gguf) and os.path.getsize(gguf) > 30e9:
            print(f"FRENADO: {gguf} pesa {os.path.getsize(gguf) / 1e9:.1f} GB y el tope es 30 GB.")
            print("Quantizá más bajo (q3/iq3) o subilo por partes.")
            sys.exit(1)

    try:
        from huggingface_hub import HfApi
    except ImportError:
        print("falta huggingface_hub:  pip install -U huggingface_hub")
        sys.exit(1)

    if "HF_TOKEN" in os.environ:
        api = HfApi(token=os.environ["HF_TOKEN"])
    else:
        api = HfApi()

    print(f"creando repo {repo_id} (publico)...")
    url = api.create_repo(repo_id=repo_id, repo_type=REPO_TIPO, exist_ok=True)
    print(f"repo listo: {url}")

    aqui = os.path.dirname(os.path.abspath(__file__))
    for nombre in ["README.md", "byakko-game.persona.md", "receta-anti-ram.md", "LEEME.txt"]:
        ruta = os.path.join(aqui, nombre)
        if os.path.isfile(ruta):
            print(f"subiendo {nombre}...")
            api.upload_file(
                path_or_fileobj=ruta,
                path_in_repo=nombre,
                repo_id=repo_id,
                repo_type=REPO_TIPO,
            )
            print(f"  ok")

    # el ENGINE viaja con el modelo: la carpeta motor-cs completa
    if "--engine" in flags or "--todo" in flags:
        raiz = os.path.dirname(aqui)
        motor = os.path.join(raiz, "motor-cs")
        if os.path.isdir(motor):
            print("subiendo el ENGINE (motor-cs/) al repo, carpeta engine/ ...")
            api.upload_folder(
                folder_path=motor,
                path_in_repo="engine",
                repo_id=repo_id,
                repo_type=REPO_TIPO,
            )
            print("  ENGINE ok: Engine.cs + build.cmd + engine.cmd en engine/")
        else:
            print("aviso: no encuentro motor-cs/ al lado del paquete, el ENGINE no viajo")

    if gguf:
        print(f"subiendo GGUF con resume (corta y reanuda solo): {gguf}")
        api.upload_large_file(
            path_or_fileobj=gguf,
            path_in_repo=os.path.basename(gguf),
            repo_id=repo_id,
            repo_type=REPO_TIPO,
        )
        print("GGUF ok")

    print("LISTO. el modelo vive en:")
    print(f"  https://huggingface.co/{repo_id}")


if __name__ == "__main__":
    main()
