// ============================================================
//  BYAKKO EL JUEGO v1.0 - la IA corre COMO un videojuego, en C#
//  No es un launcher: la conversacion ES la partida.
//    - El LLM narra el mundo y imprime la linea de estado:
//      [HP 80/100 | ORO 120 | NIVEL 2 | INVENTARIO: ...]
//    - El cliente C# la PARSEA y la pinta como HUD vivo:
//      barra de HP, oro, nivel, botin, turnos
//    - Checkpoint CIFRADO (DPAPI): guardar/cargar partida
//    - Autosave cada 10 turnos
//    - Streaming token a token + auto-refresh de contexto
//    - SOLO loopback, PIN de acceso, cero dependencias
//
//  Compila:  build.cmd   (csc /out:Juego.exe /r:System.Security.dll Juego.cs)
//  Corre:    juego.cmd
// ============================================================
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Byakko
{
    static class Secure
    {
        public static byte[] Protect(byte[] data)
        {
            return ProtectedData.Protect(data, Encoding.UTF8.GetBytes("ByakkoJuego"), DataProtectionScope.CurrentUser);
        }
        public static byte[] Unprotect(byte[] data)
        {
            return ProtectedData.Unprotect(data, Encoding.UTF8.GetBytes("ByakkoJuego"), DataProtectionScope.CurrentUser);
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

        public static string ExtractString(string json, string key)
        {
            string needle = "\"" + key + "\"";
            int i = json.IndexOf(needle);
            if (i < 0) return null;
            i = json.IndexOf(':', i + needle.Length);
            if (i < 0) return null;
            i++;
            while (i < json.Length && (json[i] == ' ' || json[i] == '\t')) i++;
            if (i >= json.Length) return null;
            if (json[i] == 'n') return null;
            if (json[i] != '"') return null;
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
    }

    class Juego
    {
        const string VERSION = "1.0";
        static string BaseDir = AppDomain.CurrentDomain.BaseDirectory;
        static string Root = Path.GetFullPath(Path.Combine(BaseDir, ".."));
        static string SecDir = Path.Combine(BaseDir, "secure");
        static string PartidaPath = Path.Combine(SecDir, "partida.dat");
        static string PinPath = Path.Combine(SecDir, "pin.dat");
        static string PersonaPath = Path.Combine(Root, "hf-model", "byakko-game.persona.md");
        static string LogDir = Path.Combine(Root, "chat-log");

        static readonly Regex RxEstado = new Regex(
            @"\[HP\s*(\d+)/(\d+)\s*\|\s*ORO\s*(\d+)\s*\|\s*NIVEL\s*(\d+)\s*\|\s*INVENTARIO:\s*([^\]]*)\]",
            RegexOptions.IgnoreCase);

        string baseUrl = Environment.GetEnvironmentVariable("BYAKKO_URL") ?? "http://127.0.0.1:5001";
        List<string[]> history = new List<string[]>();
        int hp = 100, hpMax = 100, oro = 0, nivelJuego = 1;
        string inventario = "(vacio)";
        int turnos = 0;
        double tokSuma = 0;
        int tokVueltas = 0;
        const int CONTEXTO_TOPE = 6000;
        const int BUDGET = 512;

        static int Main(string[] args)
        {
            Console.Title = "BYAKKO EL JUEGO v" + VERSION;
            try { return new Juego().Run(); }
            catch (Exception e)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("[X] " + e.Message);
                Console.ResetColor();
                return 1;
            }
        }

        // ---------------- seguridad ----------------

        string AskPin(bool create)
        {
            Console.Write(create ? "Defini tu PIN de partida (queda cifrado): " : "PIN: ");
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
                Console.WriteLine("Tres fallas. No es tu partida (o no es tu dia).");
                return false;
            }
            string nuevo = AskPin(true);
            if (nuevo.Length < 4) { Console.WriteLine("PIN de 4+ caracteres, capo."); return false; }
            Secure.SaveEncrypted(PinPath, nuevo);
            Console.WriteLine("PIN guardado cifrado.");
            return true;
        }

        // ---------------- persona ----------------

        string Persona()
        {
            if (File.Exists(PersonaPath)) return File.ReadAllText(PersonaPath);
            return "Sos BYAKKO, el motor de un videojuego de rol dark-fantasy con estetica mafia. No sos un chatbot: sos el juego. "
                 + "Cada respuesta arranca con la linea de estado exacta: "
                 + "[HP 80/100 | ORO 120 | NIVEL 2 | INVENTARIO: item1, item2]. "
                 + "Narras en segunda persona, maximo 6 lineas, y ofreces 3 opciones (A/B/C) mas una libre. "
                 + "Las acciones riesgosas se resuelven con tiradas [FUERZA 14+ = exito]. "
                 + "El BOSS es EL DON y aparece en el nivel 5. Prohibido romper el personaje.";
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

        string PostStream(string path, string body)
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
                    string piece = MiniJson.ExtractString(payload, "content");
                    if (piece == null || piece == "") continue;
                    sb.Append(piece);
                    Console.Write(piece);
                }
            }
            return sb.ToString();
        }

        string BuildBody(bool stream, int maxTokens)
        {
            var msgs = new StringBuilder();
            msgs.Append("{\"model\":\"kobold\",\"max_tokens\":").Append(maxTokens)
                .Append(",\"temperature\":0.8,\"stream\":").Append(stream ? "true" : "false")
                .Append(",\"messages\":[");
            msgs.Append("{\"role\":\"system\",\"content\":\"").Append(MiniJson.Escape(Persona())).Append("\"}");
            foreach (string[] m in history)
                msgs.Append(",{\"role\":\"").Append(m[0]).Append("\",\"content\":\"").Append(MiniJson.Escape(m[1])).Append("\"}");
            msgs.Append("]}");
            return msgs.ToString();
        }

        // ---------------- partida (checkpoint) ----------------

        void GuardarPartida()
        {
            if (!Directory.Exists(SecDir)) Directory.CreateDirectory(SecDir);
            var sb = new StringBuilder();
            sb.Append("STAT|").Append(hp).Append('|').Append(hpMax).Append('|')
              .Append(oro).Append('|').Append(nivelJuego).Append('|').Append(inventario).Append('\n');
            foreach (string[] m in history) sb.Append(m[0]).Append('|').Append(m[1]).Append('\n');
            Secure.SaveEncrypted(PartidaPath, sb.ToString());
        }

        bool CargarPartida()
        {
            if (!File.Exists(PartidaPath)) return false;
            string raw = Secure.LoadEncrypted(PartidaPath);
            history.Clear();
            bool hayStats = false;
            foreach (string line in raw.Split('\n'))
            {
                if (line.StartsWith("STAT|"))
                {
                    string[] p = line.Split('|');
                    if (p.Length >= 6)
                    {
                        int.TryParse(p[1], out hp);
                        int.TryParse(p[2], out hpMax);
                        int.TryParse(p[3], out oro);
                        int.TryParse(p[4], out nivelJuego);
                        inventario = p[5];
                        hayStats = true;
                    }
                }
                else
                {
                    int sep = line.IndexOf('|');
                    if (sep > 0) history.Add(new string[] { line.Substring(0, sep), line.Substring(sep + 1) });
                }
            }
            return hayStats && history.Count > 0;
        }

        // ---------------- HUD ----------------

        void Barra(string etiqueta, int valor, int max, ConsoleColor color)
        {
            int pct = max > 0 ? valor * 100 / max : 0;
            if (pct > 100) pct = 100;
            if (pct < 0) pct = 0;
            int bloques = pct / 5;
            Console.Write("   " + etiqueta + " [");
            Console.ForegroundColor = color;
            for (int i = 0; i < 20; i++) Console.Write(i < bloques ? "#" : ".");
            Console.ResetColor();
            Console.WriteLine("] " + valor + "/" + max);
        }

        void Hud()
        {
            Console.WriteLine();
            Console.ForegroundColor = ConsoleColor.White;
            Console.WriteLine("   +-------------- HUD --------------+");
            Barra("HP  ", hp, hpMax, hp * 100 / Math.Max(1, hpMax) > 60 ? ConsoleColor.Green
                        : (hp * 100 / Math.Max(1, hpMax) > 30 ? ConsoleColor.Yellow : ConsoleColor.Red));
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("   ORO: " + oro);
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("   NIVEL: " + nivelJuego + "   TURNO: " + turnos);
            Console.ForegroundColor = ConsoleColor.DarkCyan;
            Console.WriteLine("   BOTIN: " + inventario);
            Console.ResetColor();
            int est = EstTokens();
            int pct = est * 100 / CONTEXTO_TOPE;
            if (pct > 100) pct = 100;
            Console.Write("   MENTE [");
            Console.ForegroundColor = pct > 80 ? ConsoleColor.Red : (pct > 50 ? ConsoleColor.Yellow : ConsoleColor.Green);
            for (int i = 0; i < 10; i++) Console.Write(i < pct / 10 ? "#" : ".");
            Console.ResetColor();
            Console.WriteLine("] " + pct + "%");
            Console.WriteLine();
        }

        int EstTokens()
        {
            int est = 0;
            foreach (string[] m in history) est += m[1].Length / 4 + 8;
            return est;
        }

        // ---------------- auto-refresh ----------------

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
            body.Append("{\"model\":\"kobold\",\"max_tokens\":250,\"stream\":false,\"messages\":[")
                .Append("{\"role\":\"system\",\"content\":\"Sos un resumidor de partidas. Resumi en hasta 150 palabras conservando nombres, deudas, promesas, traiciones y el estado del jugador. Respondes solo el resumen.\"}");
            foreach (string[] m in old)
                body.Append(",{\"role\":\"").Append(m[0]).Append("\",\"content\":\"").Append(MiniJson.Escape(m[1])).Append("\"}");
            body.Append(",{\"role\":\"user\",\"content\":\"Hace el resumen ahora.\"}]}");
            try
            {
                string res = Post("/v1/chat/completions", body.ToString());
                string content = MiniJson.ExtractString(res, "content");
                if (content != null && content.Trim() != "")
                {
                    history.Clear();
                    history.Add(new string[] { "user", "(resumen de la historia hasta aqui: " + content.Trim() + ")" });
                    foreach (string[] m in recent) history.Add(m);
                    Console.ForegroundColor = ConsoleColor.Magenta;
                    Console.WriteLine("   [MEMORIA] la historia se compacto, nada se olvida (esta en el resumen).");
                    Console.ResetColor();
                }
            }
            catch { }
        }

        void ParsearEstado(string reply)
        {
            Match m = RxEstado.Match(reply);
            if (!m.Success) return;
            int nuevoHp = 0, nuevoMax = 0, nuevoOro = 0, nuevoNivel = 0;
            int.TryParse(m.Groups[1].Value, out nuevoHp);
            int.TryParse(m.Groups[2].Value, out nuevoMax);
            int.TryParse(m.Groups[3].Value, out nuevoOro);
            int.TryParse(m.Groups[4].Value, out nuevoNivel);
            if (nuevoMax > 0) hpMax = nuevoMax;
            if (nuevoMax == 0 && hp > 0) hpMax = hp;
            hp = nuevoHp;
            oro = nuevoOro;
            nivelJuego = nuevoNivel;
            string inv = m.Groups[5].Value.Trim();
            if (inv != "") inventario = inv;
        }

        // ---------------- bucle ----------------

        int Run()
        {
            Banner();

            Uri u = new Uri(baseUrl);
            if (u.Host != "127.0.0.1" && u.Host != "localhost")
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("[X] Rechazado: solo se permite loopback (127.0.0.1/localhost).");
                Console.ResetColor();
                return 1;
            }

            if (!Gate()) return 1;

            Console.Write("Buscando el motor en " + baseUrl + " ... ");
            bool vivo = false;
            try
            {
                var req = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(baseUrl + "/v1/models");
                req.Method = "GET";
                req.Timeout = 5000;
                using (var resp = (System.Net.HttpWebResponse)req.GetResponse()) vivo = true;
            }
            catch { }
            if (!vivo)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("CAIDO.");
                Console.ResetColor();
                Console.WriteLine("Levantalo: pack\\kobold.cmd  (API en el puerto 5001)");
                return 1;
            }
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine("OK");
            Console.ResetColor();

            if (!Directory.Exists(LogDir)) Directory.CreateDirectory(LogDir);
            string logPath = Path.Combine(LogDir, "juego-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".log");

            Console.WriteLine();
            if (File.Exists(PartidaPath))
            {
                Console.Write("Hay una partida guardada (cifrada). Cargar? [s/N] ");
                string r = Console.ReadLine();
                if (r != null && r.Trim().ToLower() == "s" && CargarPartida())
                {
                    Console.ForegroundColor = ConsoleColor.Green;
                    Console.WriteLine("   [PARTIDA CARGADA] HP " + hp + "/" + hpMax + " | ORO " + oro + " | NIVEL " + nivelJuego);
                    Console.ResetColor();
                }
            }

            if (history.Count == 0)
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine("\n   Pulsa ENTER para arrancar la partida...");
                Console.ResetColor();
                Console.ReadLine();
                history.Add(new string[] { "user", "START" });
            }

            Ayuda();

            while (true)
            {
                Hud();
                Console.ForegroundColor = ConsoleColor.Cyan;
                Console.Write("[TURNO " + (turnos + 1).ToString("00") + "] TU MOVIMIENTO> ");
                Console.ResetColor();
                string user = Console.ReadLine();
                if (user == null) user = "";
                user = user.Trim();
                if (user == "") continue;

                if (user == "/exit" || user == "/quit") break;
                if (user == "/help" || user == "/?") { Ayuda(); continue; }
                if (user == "/guardar") { GuardarPartida(); Console.ForegroundColor = ConsoleColor.Green; Console.WriteLine("   [PARTIDA GUARDADA] cifrada en disco."); Console.ResetColor(); continue; }
                if (user == "/cargar")
                {
                    if (CargarPartida())
                    {
                        Console.ForegroundColor = ConsoleColor.Green;
                        Console.WriteLine("   [PARTIDA CARGADA] HP " + hp + "/" + hpMax + " | ORO " + oro + " | NIVEL " + nivelJuego);
                        Console.ResetColor();
                    }
                    else Console.WriteLine("   [X] no hay partida guardada.");
                    continue;
                }
                if (user == "/wipe")
                {
                    history.Clear();
                    if (File.Exists(PartidaPath)) File.Delete(PartidaPath);
                    hp = 100; hpMax = 100; oro = 0; nivelJuego = 1; inventario = "(vacio)"; turnos = 0;
                    Console.WriteLine("   Partida borrada. Mundo nuevo.");
                    continue;
                }
                if (user == "/stats")
                {
                    double prom = tokVueltas > 0 ? tokSuma / tokVueltas : 0;
                    Console.ForegroundColor = ConsoleColor.Cyan;
                    Console.WriteLine("   turnos: " + turnos + " | velocidad promedio: " + prom.ToString("0.0") + " tok/s");
                    Console.ResetColor();
                    continue;
                }

                TrimContext();
                history.Add(new string[] { "user", user });
                turnos++;

                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.Write("\n   EL MUNDO> ");
                Console.ResetColor();

                var sw = Stopwatch.StartNew();
                string reply = "";
                try { reply = PostStream("/v1/chat/completions", BuildBody(true, BUDGET)); }
                catch (Exception e)
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine("\n[X] el motor no respondio: " + e.Message);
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
                    Console.WriteLine("   [X] el mundo no respondio nada.");
                    Console.ResetColor();
                    history.RemoveAt(history.Count - 1);
                    turnos--;
                    continue;
                }

                try { File.AppendAllText(logPath, "\n=== TURNO " + turnos + " ===\n" + reply + "\n", Encoding.UTF8); }
                catch { }

                ParsearEstado(reply);
                double secs = sw.Elapsed.TotalSeconds;
                int aproxTok = reply.Length / 4;
                double tps = secs > 0 ? aproxTok / secs : 0;
                if (tps > 0) { tokSuma += tps; tokVueltas++; }

                Console.ForegroundColor = ConsoleColor.Green;
                Console.Write("   [" + aproxTok + " tok | " + secs.ToString("0.0") + "s | " + tps.ToString("0.0") + " tok/s]");
                Console.ResetColor();
                Console.WriteLine();

                history.Add(new string[] { "assistant", reply });
                if (turnos % 10 == 0) { GuardarPartida(); Console.ForegroundColor = ConsoleColor.Magenta; Console.WriteLine("   [AUTOSAVE] partida guardada cifrada."); Console.ResetColor(); }
            }

            GuardarPartida();
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("Partida guardada cifrada. El mundo espera tu regreso, capo.");
            Console.ResetColor();
            return 0;
        }

        void Banner()
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("=================================================");
            Console.WriteLine("   B Y A K K O   E L   J U E G O   v" + VERSION);
            Console.WriteLine("   La IA corre COMO un videojuego (100% local)");
            Console.WriteLine("=================================================");
            Console.ResetColor();
        }

        void Ayuda()
        {
            Console.ForegroundColor = ConsoleColor.DarkCyan;
            Console.WriteLine("   Comandos: /guardar | /cargar | /wipe | /stats | /exit");
            Console.WriteLine("   Todo lo demas es tu movimiento dentro del mundo (A/B/C o libre).");
            Console.ResetColor();
        }
    }
}
