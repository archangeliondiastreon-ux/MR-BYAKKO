#!/usr/bin/env python3
"""Chat Premium Deluxe — HUD estilo videojuego pesado sobre Ollama/llama-server.

Uso:  python3 bin/chatui.py [--port 8088] [--backend http://127.0.0.1:11434/v1]
Abrí http://localhost:8088 en Chrome.
"""

import argparse
import json
import os
import time
import urllib.request
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

STACK_ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
LOG_DIR = os.path.join(STACK_ROOT, "chat-log")
STATE = {"backend": "http://127.0.0.1:11434/v1", "model": ""}

PAGE = """<!doctype html>
<html lang="es"><head><meta charset="utf-8"><title>CHAT PREMIUM DELUXE</title>
<style>
:root{--bg:#07090f;--panel:#0d1117;--edge:#1f6feb33;--fg:#e6edf3;--dim:#7d8590;
--neon:#00ffd5;--hot:#ff2d78;--gold:#ffd166}
*{box-sizing:border-box;margin:0}
body{background:radial-gradient(1200px 600px at 70% -10%,#101b33,#07090f 60%);
color:var(--fg);font:14px/1.5 "Segoe UI",sans-serif;height:100vh;display:flex}
#side{width:250px;background:var(--panel);border-right:1px solid #30363d;display:flex;flex-direction:column}
#side h2{font:11px/1 sans-serif;letter-spacing:3px;color:var(--dim);padding:14px 12px 8px}
#ses{flex:1;overflow:auto;padding:0 8px}
#ses div{padding:8px 10px;border-radius:8px;cursor:pointer;font-size:12.5px;color:var(--dim);
border:1px solid transparent;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;margin-bottom:4px}
#ses div:hover{background:#161b22;color:var(--fg)}
#ses div.on{border-color:var(--neon);color:var(--fg);background:#0c1a22}
#side button{margin:10px;background:linear-gradient(90deg,#ff2d78,#ff8a00);border:none;border-radius:8px;
color:#fff;font-weight:700;padding:10px;cursor:pointer}
#main{flex:1;display:flex;flex-direction:column;min-width:0}
#hud{display:flex;gap:18px;align-items:center;padding:10px 16px;background:#0a0e14cc;
border-bottom:1px solid #30363d;backdrop-filter:blur(4px)}
#hud .cell{font:11px/1.3 Consolas,monospace;color:var(--dim)}
#hud .cell b{display:block;font-size:16px;color:var(--neon);text-shadow:0 0 8px #00ffd544}
#hud .title{font-weight:800;letter-spacing:2px;background:linear-gradient(90deg,var(--hot),var(--gold));
-webkit-background-clip:text;background-clip:text;color:transparent;margin-right:auto}
#log{flex:1;overflow:auto;padding:18px;display:flex;flex-direction:column;gap:12px}
.bub{max-width:72%;padding:10px 14px;border-radius:12px;white-space:pre-wrap;font-size:14px}
.yo{align-self:flex-end;background:linear-gradient(135deg,#1f2a44,#241f44);border:1px solid #2f3f6a;border-bottom-right-radius:3px}
.ia{align-self:flex-start;background:var(--panel);border:1px solid #30363d;border-bottom-left-radius:3px}
.ia .mk{font-size:10px;color:var(--neon);letter-spacing:2px;display:block;margin-bottom:4px}
#in{display:flex;gap:10px;padding:14px;background:#0a0e14;border-top:1px solid #30363d}
#q{flex:1;background:#0d1117;border:1px solid #30363d;border-radius:10px;color:var(--fg);
padding:12px 16px;font-size:14px;outline:none}
#q:focus{border-color:var(--neon);box-shadow:0 0 12px #00ffd522}
#go{background:linear-gradient(90deg,var(--neon),#3fb950);color:#04121a;border:none;border-radius:10px;
font-weight:800;padding:0 26px;cursor:pointer;letter-spacing:1px}
</style></head><body>
<div id="side"><h2>◆ REGISTRO</h2><div id="ses"></div><button onclick="nueva()">+ NUEVA PARTIDA</button></div>
<div id="main">
  <div id="hud">
    <span class="title">CHAT PREMIUM DELUXE</span>
    <span class="cell">MODELO<b><select id="msel" onchange="null" style="background:#0d1117;color:#00ffd5;border:1px solid #30363d;border-radius:6px;font:bold 13px Consolas;padding:2px 6px;max-width:150px"></select></b></span>
    <span class="cell">VELOCIDAD<b id="htps">0.0 t/s</b></span>
    <span class="cell">TOKENS SESSIÓN<b id="htok">0</b></span>
    <span class="cell">MENSAJES<b id="hmsg">0</b></span>
  </div>
  <div id="log"></div>
  <div id="in"><input id="q" placeholder="Esribí tu jugada..." onkeydown="if(event.key=='Enter')send()">
  <button id="go" onclick="send()">ENVIAR</button></div>
</div>
<script>
let msgs=[],toks=0,busy=false,cur=null,MODEL=null;
const $=id=>document.getElementById(id);
function bub(rol,t){const d=document.createElement("div");d.className="bub "+(rol=="yo"?"yo":"ia");
if(rol=="ia")d.innerHTML='<span class="mk">◆ IA LOCAL</span>';
d.appendChild(document.createTextNode(t||""));$("log").appendChild(d);d.scrollIntoView();return d}
async function models(){try{const j=await(await fetch("/api/models")).json();
const sel=$("msel");sel.innerHTML="";
const names=(j.data||[]).map(m=>m.id);
const octane=names.filter(n=>/mistral|mixtral|35b|large|small/i.test(n));
const order=[...octane,...names.filter(n=>!octane.includes(n))];
order.forEach(n=>{const o=document.createElement("option");o.textContent=n;sel.appendChild(o)});
MODEL=order[0]||"sin modelo";sel.value=MODEL;sel.onchange=()=>MODEL=sel.value;
}catch(e){MODEL="backend caído"}}
async function registro(){try{const j=await(await fetch("/api/log")).json();const s=$("ses");s.innerHTML="";
for(const it of j.items){const d=document.createElement("div");d.textContent=it.title;d.onclick=()=>cargar(it.name);
if(it.name==cur)d.className="on";s.appendChild(d)}}catch(e){}}
async function cargar(n){const j=await(await fetch("/api/log?n="+encodeURIComponent(n))).json();
cur=n;msgs=j.messages||[];toks=j.tokens||0;$("log").innerHTML="";msgs.forEach(m=>bub(m.role=="user"?"yo":"ia",m.content));
$("htok").textContent=toks;$("hmsg").textContent=msgs.length;registro()}
function nueva(){cur=null;msgs=[];toks=0;$("log").innerHTML="";$("htok").textContent=0;$("hmsg").textContent=0;registro()}
async function send(){
  if(busy)return;const q=$("q").value.trim();if(!q)return;
  $("q").value="";busy=true;$("go").textContent="...";
  bub("yo",q);msgs.push({role:"user",content:q});
  const d=bub("ia","");const t=d.querySelector(".mk");d.textContent="";d.appendChild(t);
  let txt="",t0=performance.now();
  const r=await fetch("/api/chat",{method:"POST",headers:{"Content-Type":"application/json"},
    body:JSON.stringify({messages:msgs,model:MODEL,max_tokens:512})});
  const rd=r.body.getReader(),dec=new TextDecoder();let buf="";
  while(true){const{done,value}=await rd.read();if(done)break;buf+=dec.decode(value,{stream:true});
    let i;while((i=buf.indexOf("\\n"))>=0){const line=buf.slice(0,i).trim();buf=buf.slice(i+1);
      if(!line.startsWith("data: "))continue;const p=line.slice(6);if(p=="[DONE]")continue;
      try{const j=JSON.parse(p);const dl=j.choices[0].delta;
        const rc=dl.reasoning||dl.reasoning_content||"",c=dl.content||"";
        if(rc&&!c){const s=document.createElement("span");s.style.color="#7d8590";s.textContent=rc;d.appendChild(s)}
        if(c){d.appendChild(document.createTextNode(c))}
        txt+=(c||rc);
        const dt=(performance.now()-t0)/1000;t.textContent="◆ IA · "+(txt.split(" ").length*1.33/dt).toFixed(1)+" t/s";
        d.scrollIntoView()}catch(e){}}}
  const dt=(performance.now()-t0)/1000,nt=Math.round(txt.split(" ").length*1.33);
  toks+=nt;msgs.push({role:"assistant",content:txt});
  $("htps").textContent=(nt/dt).toFixed(1)+" t/s";$("htok").textContent=toks;
  $("hmsg").textContent=msgs.length;busy=false;$("go").textContent="ENVIAR";
  await fetch("/api/save",{method:"POST",headers:{"Content-Type":"application/json"},
    body:JSON.stringify({name:cur,title:msgs[0].content.slice(0,42),messages:msgs,tokens:toks})})
    .then(r=>r.json()).then(j=>{cur=j.name;registro()});
}
registro();models();
</script></body></html>"""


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
        elif self.path.startswith("/api/models"):
            try:
                with urllib.request.urlopen(
                        f"{STATE['backend']}/models", timeout=5) as r:
                    self._json(json.load(r))
            except Exception as e:
                self._json({"object": "list", "data": [], "err": str(e)})
        elif self.path.startswith("/api/log"):
            os.makedirs(LOG_DIR, exist_ok=True)
            if "n=" in self.path:
                name = self.path.split("n=", 1)[1]
                p = os.path.join(LOG_DIR, os.path.basename(name))
                if os.path.exists(p):
                    with open(p, encoding="utf-8") as f:
                        self._json(json.load(f))
                else:
                    self._json({"messages": []}, 404)
            else:
                items = []
                for fn in sorted(os.listdir(LOG_DIR), reverse=True):
                    if fn.endswith(".json"):
                        try:
                            with open(os.path.join(LOG_DIR, fn), encoding="utf-8") as f:
                                items.append({"name": fn,
                                              "title": json.load(f).get("title", fn)})
                        except Exception:
                            items.append({"name": fn, "title": fn})
                self._json({"items": items})
        else:
            self.send_error(404)

    def do_POST(self):
        length = int(self.headers.get("Content-Length", 0))
        body = json.loads(self.rfile.read(length) or b"{}")
        if self.path.startswith("/api/chat"):
            fwd = json.dumps({"model": body.get("model") or STATE["model"],
                              "messages": body["messages"], "stream": True,
                              "max_tokens": body.get("max_tokens", 512)}).encode()
            req = urllib.request.Request(f"{STATE['backend']}/chat/completions",
                                         data=fwd, headers={"Content-Type": "application/json"})
            self.send_response(200)
            self.send_header("Content-Type", "text/event-stream")
            self.end_headers()
            try:
                with urllib.request.urlopen(req, timeout=900) as r:
                    for chunk in r:
                        self.wfile.write(chunk)
                        self.wfile.flush()
            except Exception:
                pass
        elif self.path.startswith("/api/save"):
            os.makedirs(LOG_DIR, exist_ok=True)
            name = body.get("name") or f"sesion-{time.strftime('%Y%m%d-%H%M%S')}.json"
            data = {"title": body.get("title", name), "messages": body.get("messages", []),
                    "tokens": body.get("tokens", 0)}
            with open(os.path.join(LOG_DIR, os.path.basename(name)), "w", encoding="utf-8") as f:
                json.dump(data, f, ensure_ascii=False)
            self._json({"ok": True, "name": name})
        else:
            self.send_error(404)


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--port", type=int, default=8088)
    ap.add_argument("--backend", default="http://127.0.0.1:11434/v1")
    ap.add_argument("--model", default=None, help="fija el modelo; vacío = el primero de la lista")
    a = ap.parse_args()
    STATE["backend"] = a.backend.rstrip("/")
    STATE["model"] = a.model
    print(f"◆ Chat Premium Deluxe: http://localhost:{a.port}")
    print(f"  backend: {STATE['backend']}")
    ThreadingHTTPServer(("127.0.0.1", a.port), Handler).serve_forever()
