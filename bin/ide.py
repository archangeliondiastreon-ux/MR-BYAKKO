#!/usr/bin/env python3
"""LLM IDE Premium Deluxe — editor + consola + IA local en el navegador.

Uso:  llm ide [modelo] [--port 8090] [-t N] [-c ctx] [--ngl N] [--root DIR]
"""

import importlib.util
from importlib.machinery import SourceFileLoader
import json
import os
import subprocess
import sys
import time
import urllib.request
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

CLI_PATH = os.path.join(os.path.dirname(os.path.abspath(__file__)), "llm")


def load_cli():
    spec = importlib.util.spec_from_file_location(
        "llmcli", CLI_PATH, loader=SourceFileLoader("llmcli", CLI_PATH))
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


STATE = {"root": os.getcwd(), "bport": None, "proc": None, "model": ""}

AI_MODES = {
    "explica": "Sos un desarrollador senior. Explicá el código que te mandan, breve y en criollo.",
    "refactor": "Sos un desarrollador senior. Refactorizá el código que te mandan: devolvé SOLO el código final mejorado, sin explicación.",
    "genera": "Sos un desarrollador senior. Generá el código que te piden: devolvé SOLO código, listo para pegar.",
    "debug": "Sos un desarrollador senior. Encontrá el bug del código que te mandan: explicá la causa en 3 líneas y devolvé el fix.",
}

PAGE = """<!doctype html>
<html lang="es"><head><meta charset="utf-8"><title>LLM IDE Premium Deluxe</title>
<style>
:root{--bg:#0d1117;--panel:#161b22;--edge:#30363d;--fg:#e6edf3;--dim:#8b949e;
--acc:#d1258f;--acc2:#7c3aed;--ok:#3fb950;--warn:#d29922}
*{box-sizing:border-box;margin:0}
body{background:var(--bg);color:var(--fg);font:14px/1.45 "Segoe UI",sans-serif;height:100vh;display:flex;flex-direction:column}
header{display:flex;align-items:center;gap:12px;padding:8px 14px;background:linear-gradient(90deg,#1a1040,#2a0f3a);border-bottom:1px solid var(--edge)}
header b{background:linear-gradient(90deg,var(--acc),#f97316);-webkit-background-clip:text;background-clip:text;color:transparent}
header .badge{font-size:11px;color:#0d1117;background:linear-gradient(90deg,var(--acc),#f97316);padding:2px 8px;border-radius:10px;font-weight:700}
header .model{margin-left:auto;color:var(--dim);font-size:12px}
main{flex:1;display:grid;grid-template-columns:220px 1fr 380px;min-height:0}
#tree{background:var(--panel);border-right:1px solid var(--edge);overflow:auto;padding:8px}
#tree div{padding:3px 6px;border-radius:5px;cursor:pointer;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
#tree div:hover{background:#21262d}
#tree .dir{color:var(--acc);font-weight:600}
#tree .sel{background:#2a1f4d;outline:1px solid var(--acc2)}
#center{display:flex;flex-direction:column;min-width:0}
#path{padding:6px 12px;color:var(--dim);border-bottom:1px solid var(--edge);font-family:monospace;font-size:12px}
#editor{flex:1;background:#0a0e14;color:#c9d1d9;border:none;resize:none;padding:14px;font:13px/1.5 Consolas,monospace;white-space:pre;tab-size:4;outline:none}
#bar{display:flex;gap:8px;padding:8px;border-top:1px solid var(--edge);background:var(--panel)}
button{background:#21262d;color:var(--fg);border:1px solid var(--edge);border-radius:6px;padding:6px 14px;cursor:pointer;font-weight:600}
button:hover{border-color:var(--acc2)}
button.pri{background:linear-gradient(90deg,var(--acc2),var(--acc));border:none}
#term{height:160px;overflow:auto;background:#000;color:#7ee787;padding:10px;font:12px Consolas,monospace;border-top:1px solid var(--edge)}
#ai{background:var(--panel);border-left:1px solid var(--edge);display:flex;flex-direction:column;min-height:0}
#ai h3{padding:8px 12px;border-bottom:1px solid var(--edge);font-size:12px;color:var(--dim);letter-spacing:1px}
#chat{flex:1;overflow:auto;padding:10px;display:flex;flex-direction:column;gap:8px}
.msg{padding:8px 10px;border-radius:8px;max-width:100%;white-space:pre-wrap;font-size:13px}
.msg.user{align-self:flex-end;background:#1f2937}
.msg.bot{align-self:flex-start;background:#111827;border:1px solid var(--edge)}
#modes{display:flex;gap:6px;padding:0 10px 6px;flex-wrap:wrap}
#modes button{font-size:11px;padding:4px 10px}
#aiin{display:flex;gap:6px;padding:10px;border-top:1px solid var(--edge)}
#aiin input{flex:1;background:#0a0e14;border:1px solid var(--edge);border-radius:6px;color:var(--fg);padding:7px 10px}
footer{padding:4px 14px;font-size:11px;color:var(--dim);border-top:1px solid var(--edge);display:flex;justify-content:space-between}
</style></head><body>
<header><b>◆ LLM IDE</b><span class="badge">PREMIUM DELUXE</span>
<span class="model" id="hdrmodel"></span></header>
<main>
<div id="tree"></div>
<div id="center">
  <div id="path">sin archivo</div>
  <textarea id="editor" spellcheck="false" placeholder="Abrí un archivo del proyecto a la izquierda..."></textarea>
  <div id="bar">
    <button onclick="save()" class="pri">💾 Guardar</button>
    <button onclick="run()">▶ Ejecutar</button>
    <button onclick="ai('explica')">Explicar</button>
    <button onclick="ai('refactor')">Refactor</button>
    <button onclick="ai('debug')">Debug</button>
    <button onclick="newfile()">+ Archivo</button>
  </div>
  <div id="term">consola lista.</div>
</div>
<div id="ai">
  <h3>IA LOCAL — EL GERENTE</h3>
  <div id="chat"><div class="msg bot">Gerente a cargo. Pedime lo que necesites.</div></div>
  <div id="aiin"><input id="aiq" placeholder="Pedile algo al modelo..."
    onkeydown="if(event.key=='Enter')ai('genera')"><button class="pri" onclick="ai('genera')">IR</button></div>
</div>
</main>
<footer><span>LLM Pack · todo local, cero nube</span><span id="stat"></span></footer>
<script>
let cur=null;
async function jget(u){const r=await fetch(u);return r.json()}
async function jpost(u,b){const r=await fetch(u,{method:"POST",headers:{"Content-Type":"application/json"},body:JSON.stringify(b)});return r.json()}
async function tree(p=""){
  const t=await jget("/api/tree?p="+encodeURIComponent(p));
  const el=document.getElementById("tree");el.innerHTML="";
  for(const it of t.items){
    const d=document.createElement("div");
    d.textContent=(it.dir?"📁 ":"📄 ")+it.name;
    if(it.dir)d.className="dir";else d.dataset.p=it.path;
    d.onclick=()=>it.dir?tree(it.path):openf(it.path);
    el.appendChild(d);
  }
}
async function openf(p){
  const f=await jget("/api/file?p="+encodeURIComponent(p));
  cur=p;document.getElementById("path").textContent=p;
  document.getElementById("editor").value=f.text;
}
async function save(){
  if(!cur)return term("abri un archivo primero");
  await jpost("/api/save",{p:cur,text:document.getElementById("editor").value});
  term("guardado: "+cur);
}
async function newfile(){
  const n=prompt("nombre del archivo:");if(!n)return;
  await jpost("/api/save",{p:n,text:""});tree();openf(n);
}
function term(t){const e=document.getElementById("term");e.textContent+="\\n"+t;e.scrollTop=e.scrollHeight}
async function run(){
  if(!cur)return term("abri un archivo .py primero");
  term("▶ ejecutando "+cur+"...");
  const r=await jpost("/api/run",{p:cur});
  term(r.out||"(sin salida)");if(r.err)term(r.err);
}
function add(role,text){const d=document.createElement("div");d.className="msg "+(role=="vos"?"user":"bot");d.textContent=text;document.getElementById("chat").appendChild(d);d.scrollIntoView()}
async function ai(mode){
  const q=document.getElementById("aiq").value.trim();
  const code=document.getElementById("editor").value;
  if(mode=="genera"&&!q)return;
  if(mode!="genera"&&!code)return term("abri un archivo primero");
  add("vos",(mode=="genera"?"":("["+mode+"] "))+q||code.slice(0,80)+"...");
  document.getElementById("aiq").value="";
  document.getElementById("stat").textContent="pensando...";
  const t0=performance.now();
  const r=await jpost("/api/ai",{mode,q,code,path:cur});
  const dt=(performance.now()-t0)/1000;
  add("bot",r.text||("error: "+(r.err||"?")));
  document.getElementById("stat").textContent=r.text?`⚡ ${r.tps||"?"} tok/s (${r.dt||dt.toFixed(1)}s)`:"";
}
tree();
document.getElementById("hdrmodel").textContent=document.title;
jget("/api/info").then(i=>document.getElementById("hdrmodel").textContent="modelo: "+i.model);
</script></body></html>"""


def safe_path(p):
    root = os.path.realpath(STATE["root"])
    full = os.path.realpath(os.path.join(root, p or ""))
    if full != root and not full.startswith(root + os.sep):
        raise ValueError("ruta fuera del proyecto")
    return full


def list_dir(base, rel):
    items = []
    try:
        for name in sorted(os.listdir(base)):
            if name.startswith("."):
                continue
            full = os.path.join(base, name)
            items.append({"name": name, "dir": os.path.isdir(full),
                          "path": os.path.relpath(full, STATE["root"])})
    except OSError:
        pass
    return items


class Handler(BaseHTTPRequestHandler):
    def log_message(self, *a):
        pass

    def _json(self, data, code=200):
        out = json.dumps(data, ensure_ascii=False).encode()
        self.send_response(code)
        self.send_header("Content-Type", "application/json; charset=utf-8")
        self.send_header("Content-Length", str(len(out)))
        self.end_headers()
        self.wfile.write(out)

    def do_GET(self):
        if self.path == "/" or self.path.startswith("/index"):
            page = PAGE.encode()
            self.send_response(200)
            self.send_header("Content-Type", "text/html; charset=utf-8")
            self.send_header("Content-Length", str(len(page)))
            self.end_headers()
            self.wfile.write(page)
        elif self.path.startswith("/api/info"):
            self._json({"model": os.path.basename(STATE["model"]),
                        "root": STATE["root"]})
        elif self.path.startswith("/api/tree"):
            p = self.path.split("p=", 1)[-1]
            base = safe_path(p.replace("%2F", "/"))
            self._json({"items": list_dir(base, p)})
        elif self.path.startswith("/api/file"):
            p = self.path.split("p=", 1)[-1]
            try:
                with open(safe_path(p), encoding="utf-8", errors="replace") as f:
                    self._json({"text": f.read()})
            except OSError as e:
                self._json({"err": str(e)}, 404)
        else:
            self.send_error(404)

    def do_POST(self):
        length = int(self.headers.get("Content-Length", 0))
        body = json.loads(self.rfile.read(length) or b"{}")
        try:
            if self.path.startswith("/api/save"):
                with open(safe_path(body["p"]), "w", encoding="utf-8") as f:
                    f.write(body["text"])
                self._json({"ok": True})
            elif self.path.startswith("/api/run"):
                target = safe_path(body["p"])
                if not target.endswith(".py"):
                    return self._json({"err": "solo ejecuto .py"}, 400)
                r = subprocess.run([sys.executable, target], cwd=STATE["root"],
                                   capture_output=True, text=True, timeout=20)
                self._json({"out": r.stdout, "err": r.stderr})
            elif self.path.startswith("/api/ai"):
                mode = body.get("mode", "genera")
                system = AI_MODES.get(mode, AI_MODES["genera"])
                user = body.get("q") or ""
                if mode != "genera" and body.get("code"):
                    user = (f"Archivo {body.get('path', 'sin-nombre')}:\n"
                            f"```\n{body['code']}\n```\n{user}").strip()
                msgs = [{"role": "system", "content": system},
                        {"role": "user", "content": user or "decí algo"}]
                fwd = json.dumps({"messages": msgs, "max_tokens": 400,
                                  "stream": False}).encode()
                t0 = time.time()
                req = urllib.request.Request(
                    f"http://127.0.0.1:{STATE['bport']}/v1/chat/completions",
                    data=fwd, headers={"Content-Type": "application/json"})
                with urllib.request.urlopen(req, timeout=900) as r:
                    text = json.load(r)["choices"][0]["message"]["content"]
                dt = max(time.time() - t0, 0.1)
                tps = len(text.split()) * 1.33 / dt
                self._json({"text": text, "tps": round(tps, 1),
                            "dt": round(dt, 1)})
            else:
                self.send_error(404)
        except Exception as e:
            self._json({"err": str(e)}, 500)


def launch(model_query, threads, port, ctx, ngl, root):
    cli = load_cli()
    model = cli.find_model(model_query)
    proc, bport = cli.start_server(model, threads, cli.free_port(), ngl, ctx)
    STATE.update({"root": os.path.abspath(root or os.getcwd()),
                  "bport": bport, "model": model, "proc": proc})
    print(f"◆ LLM IDE Premium Deluxe: http://127.0.0.1:{port}")
    print(f"  modelo: {os.path.basename(model)}")
    print(f"  proyecto: {STATE['root']}")
    try:
        ThreadingHTTPServer(("127.0.0.1", port), Handler).serve_forever()
    finally:
        proc.terminate()


if __name__ == "__main__":
    import argparse
    ap = argparse.ArgumentParser()
    ap.add_argument("model", nargs="?", default="mistral-7b")
    ap.add_argument("-t", type=int, default=os.cpu_count())
    ap.add_argument("--port", type=int, default=8090)
    ap.add_argument("-c", "--ctx", type=int, default=8192)
    ap.add_argument("--ngl", type=int, default=0)
    ap.add_argument("--root", default=None)
    a = ap.parse_args()
    launch(a.model, a.t, a.port, a.ctx, a.ngl, a.root)
