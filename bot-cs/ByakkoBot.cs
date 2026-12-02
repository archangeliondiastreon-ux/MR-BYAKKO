// ============================================================
//  BYAKKO BOT v2.0 - IA propia en C# puro, motor KoboldCpp
//  Estilo bot-creator de alta seguridad:
//    - SOLO loopback: si la URL no es 127.0.0.1/localhost, no arranca
//    - Memoria persistente CIFRADA con DPAPI de Windows (CurrentUser)
//    - Engrama de largo plazo CIFRADA (/remember, sobrevive sesiones)
//    - Acceso con PIN (guardado cifrado, nunca en texto plano)
//    - STREAMING token a token (SSE), como un videojuego
//    - Auto-refresh: el contexto se resume solo cuando se llena
//    - Sin telemetria, sin nube, sin dependencias externas
//  Compila con el csc.exe que trae Windows (.NET Framework 4.x):
//    build.cmd  (o: csc /out:ByakkoBot.exe /r:System.Security.dll ByakkoBot.cs)
// ============================================================
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Byakko
{
    static class Secure
    {
        // DPAPI: solo el usuario de Windows que creo el dato puede leerlo
        public static byte[] Protect(byte[] data)
        {
            return ProtectedData.Protect(data, Encoding.UTF8.GetBytes("ByakkoBot"), DataProtectionScope.CurrentUser);
        }
        public static byte[] Unprotect(byte[] data)
        {
            return ProtectedData.Unprotect(data, Encoding.UTF8.GetBytes("ByakkoBot"), DataProtectionScope.CurrentUser);
        }
        public static void SaveEncrypted(string path, string text)
        {
            File.WriteAllBytes(path, Protect(Encoding.UTF8.GetBytes(text)));
            File.SetAttributes(path, FileAttributes.Hidden);
        }
        public static string LoadEncrypted(string path)
        {
            return Encoding.UTF8.GetString(Unprotect(File.ReadAllBytes(path)));
        }
    }

    static class MiniJson
    {
        // Escapa un string para JSON sin usar ninguna libreria
        public static string Escape(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s)
            {
                if (c == '"') sb.Append("\\\"");
                else if (c == '\\') sb.Append("\\\\");
                else if (c == '\n') sb.Append("\\n");
                else if (c == '\r') sb.Append("\\r");
                else if (c == '\t') sb.Append("\\t");
                else if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4"));
                else sb.Append(c);
            }
            return sb.ToString();
        }

        // Extrae el valor string de una clave JSON (soporta null literal)
        public static string ExtractString(string json, string key)
        {
            string needle = "\"" + key + "\"";
            int i = json.IndexOf(needle);
            if (i < 0) return null;
            i = json.IndexOf(':', i + needle.Length);       // hasta los dos puntos
            if (i < 0) return null;
            i++;
            while (i < json.Length && (json[i] == ' ' || json[i] == '\t')) i++;
            if (i >= json.Length) return null;
            if (json[i] == 'n') return null;                // valor null
            if (json[i] != '"') return null;                // no es string
            i++;
            var sb = new StringBuilder();
            while (i < json.Length)
            {
                char c = json[i];
                if (c == '"') return sb.ToString();
                if (c == '\\' && i + 1 < json.Length)
                {
                    char e = json[i + 1];
                    if (e == 'n') sb.Append('\n');
                    else if (e == 't') sb.Append('\t');
                    else if (e == 'r') sb.Append('\r');
                    else if (e == 'u') { sb.Append((char)Convert.ToInt32(json.Substring(i + 2, 4), 16)); i += 4; }
                    else sb.Append(e);
                    i += 2;
                }
                else { sb.Append(c); i++; }
            }
            return sb.ToString();
        }

        // Extrae "choices":[{"delta":{"content":"..."}}] de una linea SSE
        public static string ExtractDelta(string sseLine)
        {
            return ExtractString(sseLine, "content");
        }

        // Extrae "choices":[{"message":{"content":"..."}}] de una respuesta no-stream
        public static string ExtractMessage(string json)
        {
            return ExtractString(json, "content");
        }
    }

    class ByakkoBot
    {
        const string VERSION = "2.0.0";
        static string Root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..");
        static string SecDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "secure");
        static string MemPath = Path.Combine(SecDir, "memoria.dat");
        static string PinPath = Path.Combine(SecDir, "pin.dat");
        static string EngramPath = Path.Combine(SecDir, "engrama.dat");
        static string PersonaPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "persona.txt");

        string baseUrl = Environment.GetEnvironmentVariable("BYAKKO_URL") ?? "http://127.0.0.1:5001";
        string model = "kobold";
        List<string[]> history = new List<string[]>();   // [rol, contenido]
        List<string> engrama = new List<string>();       // memoria de largo plazo
        int budgetTokens = 512;                          // presupuesto de respuesta por turno
        double temperatura = 0.7;
        int turnos = 0;
        double tokPorSegSuma = 0;
        int tokPorSegVueltas = 0;
        const int CONTEXTO_TOPE = 6000;                  // tope estimado en tokens

        static int Main(string[] args)
        {
            try { return new ByakkoBot().Run(); }
            catch (Exception e)
            {
                Console.WriteLine("[X] " + e.Message);
                return 1;
            }
        }

        // ---------------- seguridad ----------------

        string AskPin(bool create)
        {
            Console.Write(create ? "Defini tu PIN (queda cifrado con DPAPI): " : "PIN: ");
            string pin = "";
            while (true)
            {
                ConsoleKeyInfo k = Console.ReadKey(true);
                if (k.Key == ConsoleKey.Enter) break;
                if (k.Key == ConsoleKey.Backspace)
                {
                    if (pin.Length > 0) { pin = pin.Substring(0, pin.Length - 1); Console.Write("\b \b"); }
                }
                else if (!char.IsControl(k.KeyChar)) { pin += k.KeyChar; Console.Write("*"); }
            }
            Console.WriteLine();
            return pin;
        }

        bool Gate()
        {
            if (!Directory.Exists(SecDir)) Directory.CreateDirectory(SecDir);
            if (File.Exists(PinPath))
            {
                string real = Secure.LoadEncrypted(PinPath);
                for (int intento = 0; intento < 3; intento++)
                {
                    if (AskPin(false) == real) return true;
                    Console.WriteLine("PIN incorrecto. Te quedan " + (2 - intento) + ".");
                }
                Console.WriteLine("Tres fallas. Cerrando el bot por seguridad.");
                return false;
            }
            string nuevo = AskPin(true);
            if (nuevo.Length < 4) { Console.WriteLine("PIN de 4+ caracteres, capo."); return false; }
            Secure.SaveEncrypted(PinPath, nuevo);
            Console.WriteLine("PIN guardado cifrado. No se te olvida mas.");
            return true;
        }

        // ---------------- memoria ----------------

        void LoadMemory()
        {
            if (File.Exists(MemPath))
            {
                string raw = Secure.LoadEncrypted(MemPath);
                foreach (string line in raw.Split('\n'))
                {
                    int sep = line.IndexOf('|');
                    if (sep > 0) history.Add(new string[] { line.Substring(0, sep), line.Substring(sep + 1) });
                }
                if (history.Count > 0)
                    Console.WriteLine("Memoria cargada: " + history.Count + " mensajes (cifrada en disco).");
            }
        }

        void SaveMemory()
        {
            var sb = new StringBuilder();
            foreach (string[] m in history) sb.Append(m[0]).Append('|').Append(m[1]).Append('\n');
            Secure.SaveEncrypted(MemPath, sb.ToString());
        }

        void LoadEngram()
        {
            if (File.Exists(EngramPath))
            {
                string raw = Secure.LoadEncrypted(EngramPath);
                foreach (string line in raw.Split('\n'))
                    if (line.Trim() != "") engrama.Add(line);
                if (engrama.Count > 0)
                    Console.WriteLine("Engrama cargada: " + engrama.Count + " datos que no se olvidan (/mem para verlos).");
            }
        }

        void SaveEngram()
        {
            var sb = new StringBuilder();
            foreach (string d in engrama) sb.Append(d).Append('\n');
            Secure.SaveEncrypted(EngramPath, sb.ToString());
        }

        string Persona()
        {
            if (File.Exists(PersonaPath)) return File.ReadAllText(PersonaPath);
            return "Sos BYAKKO, un bot de IA carismatico al estilo creador de redes: "
                 + "simpatico, directo, con onda argentina, hace preguntas para enganchar "
                 + "y siempre deja la puerta abierta a seguir charlando. Respuestas cortas.";
        }

        string SystemPrompt()
        {
            string p = Persona();
            if (engrama.Count > 0)
            {
                p += "\n\nENGRAMA (cosas que recordas del jefe, no las repitas todas juntas):\n";
                int desde = Math.Max(0, engrama.Count - 20);
                for (int i = desde; i < engrama.Count; i++) p += "- " + engrama[i] + "\n";
            }
            return p;
        }

        // ---------------- red ----------------

        string Post(string path, string body)
        {
            byte[] data = Encoding.UTF8.GetBytes(body);
            var req = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(baseUrl + path);
            req.Method = "POST";
            req.ContentType = "application/json";
            req.Timeout = 600000;
            req.ReadWriteTimeout = 600000;
            using (Stream s = req.GetRequestStream()) s.Write(data, 0, data.Length);
            using (var resp = (System.Net.HttpWebResponse)req.GetResponse())
            using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                return sr.ReadToEnd();
        }

        // Streaming SSE: llama a onDelta por cada pedazo de texto que llega
        string PostStream(string path, string body, Action<string> onDelta)
        {
            byte[] data = Encoding.UTF8.GetBytes(body);
            var req = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(baseUrl + path);
            req.Method = "POST";
            req.ContentType = "application/json";
            req.Timeout = 600000;
            req.ReadWriteTimeout = 600000;
            using (Stream s = req.GetRequestStream()) s.Write(data, 0, data.Length);
            var sb = new StringBuilder();
            using (var resp = (System.Net.HttpWebResponse)req.GetResponse())
            using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
            {
                string line;
                while ((line = sr.ReadLine()) != null)
                {
                    if (line == "" || line.StartsWith(":")) continue;
                    if (!line.StartsWith("data:")) continue;
                    string payload = line.Substring(5).Trim();
                    if (payload == "[DONE]") break;
                    string piece = MiniJson.ExtractDelta(payload);
                    if (piece == null || piece == "") continue;
                    sb.Append(piece);
                    onDelta(piece);
                }
            }
            return sb.ToString();
        }

        string Get(string path)
        {
            var req = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(baseUrl + path);
            req.Method = "GET";
            req.Timeout = 10000;
            using (var resp = (System.Net.HttpWebResponse)req.GetResponse())
            using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                return sr.ReadToEnd();
        }

        // ---------------- cuerpo de la peticion ----------------

        string BuildBody(bool stream)
        {
            var msgs = new StringBuilder();
            msgs.Append("{\"model\":\"").Append(MiniJson.Escape(model))
                .Append("\",\"max_tokens\":").Append(budgetTokens)
                .Append(",\"temperature\":").Append(temperatura.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture))
                .Append(",\"stream\":").Append(stream ? "true" : "false")
                .Append(",\"messages\":[");
            msgs.Append("{\"role\":\"system\",\"content\":\"").Append(MiniJson.Escape(SystemPrompt())).Append("\"}");
            foreach (string[] m in history)
                msgs.Append(",{\"role\":\"").Append(m[0]).Append("\",\"content\":\"").Append(MiniJson.Escape(m[1])).Append("\"}");
            msgs.Append("]}");
            return msgs.ToString();
        }

        // ---------------- auto-refresh de contexto ----------------

        int EstTokens()
        {
            int est = 0;
            foreach (string[] m in history) est += m[1].Length / 4 + 8;
            return est;
        }

        void TrimContext()
        {
            if (EstTokens() < CONTEXTO_TOPE * 7 / 10 || history.Count < 6) return;
            var old = new List<string[]>();
            var recent = new List<string[]>();
            for (int i = 0; i < history.Count; i++)
            {
                if (i < history.Count - 4) old.Add(history[i]);
                else recent.Add(history[i]);
            }
            var body = new StringBuilder();
            body.Append("{\"model\":\"").Append(MiniJson.Escape(model))
                .Append("\",\"max_tokens\":250,\"stream\":false,\"messages\":[")
                .Append("{\"role\":\"system\",\"content\":\"Sos un resumidor de conversaciones. Resumi en hasta 150 palabras, conservando datos, decisiones, nombres y pendientes. Respondes solo el resumen.\"}");
            foreach (string[] m in old)
                body.Append(",{\"role\":\"").Append(m[0]).Append("\",\"content\":\"").Append(MiniJson.Escape(m[1])).Append("\"}");
            body.Append(",{\"role\":\"user\",\"content\":\"Hace el resumen ahora.\"}]}");
            try
            {
                string res = Post("/v1/chat/completions", body.ToString());
                string summary = MiniJson.ExtractMessage(res);
                if (summary != null && summary.Trim() != "")
                {
                    history.Clear();
                    history.Add(new string[] { "user", "(resumen automatico de la conversacion previa: " + summary.Trim() + ")" });
                    foreach (string[] m in recent) history.Add(m);
                    SaveMemory();
                    Console.ForegroundColor = ConsoleColor.Magenta;
                    Console.WriteLine("[AUTO-REFRESH] contexto resumido: " + (old.Count) + " turnos compactados. La engrama no se toca.");
                    Console.ResetColor();
                }
            }
            catch { /* si falla el resumen, seguimos como estamos */ }
        }

        // ---------------- HUD ----------------

        void Banner()
        {
            Console.Title = "BYAKKO BOT v" + VERSION;
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("==========================================");
            Console.WriteLine("  BYAKKO BOT v" + VERSION + "  -  MODO CARRERA");
            Console.WriteLine("  Streaming + engrama + auto-refresh");
            Console.WriteLine("  Alta seguridad: 100% local, sin nube");
            Console.WriteLine("==========================================");
            Console.ResetColor();
        }

        void Barra()
        {
            int pct = EstTokens() * 100 / CONTEXTO_TOPE;
            if (pct > 100) pct = 100;
            int bloques = pct / 10;
            Console.Write("      HP contexto [");
            Console.ForegroundColor = pct > 80 ? ConsoleColor.Red : (pct > 50 ? ConsoleColor.Yellow : ConsoleColor.Green);
            for (int i = 0; i < 10; i++) Console.Write(i < bloques ? "#" : ".");
            Console.ResetColor();
            Console.WriteLine("] " + pct + "%  (" + EstTokens() + " toks aprox)");
        }

        void Stats()
        {
            double prom = tokPorSegVueltas > 0 ? tokPorSegSuma / tokPorSegVueltas : 0;
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("  turnos jugados: " + turnos
                + " | mensajes en memoria: " + history.Count
                + " | engrama: " + engrama.Count + " datos");
            Console.WriteLine("  velocidad promedio: " + prom.ToString("0.0") + " tok/s | modelo: " + model
                + " | temp: " + temperatura.ToString("0.0"));
            Console.ResetColor();
            Barra();
        }

        // ---------------- bucle principal ----------------

        int Run()
        {
            Banner();

            // ---- Seguro 1: solo loopback, sin excepciones ----
            Uri u = new Uri(baseUrl);
            if (u.Host != "127.0.0.1" && u.Host != "localhost")
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("[X] Rechazado: solo se permite loopback (127.0.0.1/localhost).");
                Console.WriteLine("    Tus chats no salen de la maquina. Punto.");
                Console.ResetColor();
                return 1;
            }

            // ---- Seguro 2: acceso con PIN ----
            if (!Gate()) return 1;

            // ---- Chequear el motor Kobold ----
            Console.Write("Buscando KoboldCpp en " + baseUrl + " ... ");
            bool vivo = false;
            string version = "";
            try { version = MiniJson.ExtractString(Get("/v1/models"), "id") ?? "ok"; vivo = true; }
            catch { }
            if (!vivo)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("CAIDO.");
                Console.ResetColor();
                Console.WriteLine("Levantalo: pack\\kobold.cmd  (UI y API en el puerto 5001)");
                return 1;
            }
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine("OK (" + version + ")");
            Console.ResetColor();

            LoadMemory();
            LoadEngram();
            Console.WriteLine();
            Ayuda();

            while (true)
            {
                Console.ForegroundColor = ConsoleColor.Cyan;
                Console.Write("[TURNO " + (turnos + 1).ToString("00") + "] Vos> ");
                Console.ResetColor();
                string user = Console.ReadLine();
                if (user == null || user.Trim() == "") continue;
                user = user.Trim();

                if (user == "/exit" || user == "/quit") break;
                if (user == "/help" || user == "/?") { Ayuda(); continue; }
                if (user == "/stats") { Stats(); continue; }
                if (user == "/reset") { history.Clear(); SaveMemory(); Console.WriteLine("[i] contexto limpio, memoria vacia. La engrama sigue viva."); continue; }
                if (user == "/forget") { history.Clear(); if (File.Exists(MemPath)) File.Delete(MemPath); Console.WriteLine("[i] memoria borrada. La engrama sigue (usa /wipe para todo)."); continue; }
                if (user == "/wipe")
                {
                    history.Clear(); engrama.Clear();
                    if (File.Exists(MemPath)) File.Delete(MemPath);
                    if (File.Exists(EngramPath)) File.Delete(EngramPath);
                    Console.WriteLine("[i] memoria y engrama borradas. Partida nueva.");
                    continue;
                }
                if (user == "/mem")
                {
                    if (engrama.Count == 0) { Console.WriteLine("[i] engrama vacia: nada anotado todavia."); continue; }
                    Console.ForegroundColor = ConsoleColor.Magenta;
                    Console.WriteLine("ENGRAMA (" + engrama.Count + " datos):");
                    foreach (string d in engrama) Console.WriteLine("  - " + d);
                    Console.ResetColor();
                    continue;
                }
                if (user.StartsWith("/remember "))
                {
                    string dato = user.Substring(10).Trim();
                    if (dato == "") { Console.WriteLine("[i] usa: /remember <dato>"); continue; }
                    engrama.Add("[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "] " + dato);
                    SaveEngram();
                    Console.ForegroundColor = ConsoleColor.Magenta;
                    Console.WriteLine("[ENGRAMA +] grabado cifrado: " + dato);
                    Console.ResetColor();
                    continue;
                }
                if (user.StartsWith("/temp "))
                {
                    double t;
                    if (double.TryParse(user.Substring(6).Trim().Replace(",", "."), System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out t) && t >= 0 && t <= 2)
                    { temperatura = t; Console.WriteLine("[i] temperatura: " + t.ToString("0.0")); }
                    else Console.WriteLine("[i] temperatura entre 0 y 2. Ej: /temp 0.9");
                    continue;
                }
                if (user.StartsWith("/model "))
                {
                    model = user.Substring(7).Trim();
                    Console.WriteLine("[i] modelo solicitado: " + model);
                    continue;
                }

                // ---- turno: trim + streaming ----
                TrimContext();
                history.Add(new string[] { "user", user });
                turnos++;

                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.Write("\nBYAKKO> ");
                Console.ResetColor();

                var sw = Stopwatch.StartNew();
                string reply = "";
                try { reply = PostStream("/v1/chat/completions", BuildBody(true), delegate(string piece) { Console.Write(piece); }); }
                catch (Exception e)
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine("\n[X] Kobold no respondio: " + e.Message);
                    Console.ResetColor();
                    history.RemoveAt(history.Count - 1);
                    turnos--;
                    continue;
                }
                sw.Stop();
                Console.WriteLine();

                if (reply.Trim() == "")
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine("[X] respuesta vacia (revisa el modelo en /stats).");
                    Console.ResetColor();
                    history.RemoveAt(history.Count - 1);
                    turnos--;
                    continue;
                }

                double secs = sw.Elapsed.TotalSeconds;
                int aproxTok = reply.Length / 4;
                double tps = secs > 0 ? aproxTok / secs : 0;
                if (tps > 0) { tokPorSegSuma += tps; tokPorSegVueltas++; }

                Console.ForegroundColor = ConsoleColor.Green;
                Console.Write("      [+ " + aproxTok + " tok | " + secs.ToString("0.0") + "s | " + tps.ToString("0.0") + " tok/s]");
                if (turnos % 10 == 0)
                    Console.Write("  << NIVEL " + (turnos / 10 + 1) + ": " + turnos + " turnos trabajando para vos >>");
                Console.ResetColor();
                Console.WriteLine();
                Barra();

                history.Add(new string[] { "assistant", reply });
                SaveMemory();
            }

            SaveMemory();
            SaveEngram();
            Console.WriteLine("Memoria y engrama guardadas cifradas. Hasta la proxima, capo.");
            return 0;
        }

        void Ayuda()
        {
            Console.ForegroundColor = ConsoleColor.DarkCyan;
            Console.WriteLine("Comandos: /exit salir | /reset contexto | /forget memoria | /wipe todo");
            Console.WriteLine("          /remember <dato> anota en la engrama | /mem lista la engrama");
            Console.WriteLine("          /stats HUD completo | /temp 0.0-2.0 | /model <nombre>");
            Console.ResetColor();
        }
    }
}
