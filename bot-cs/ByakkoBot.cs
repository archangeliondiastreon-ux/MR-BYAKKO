// ============================================================
//  BYAKKO BOT v1.0 - IA propia en C# puro, motor KoboldCpp
//  Estilo bot-creator de alta seguridad:
//    - SOLO loopback: si la URL no es 127.0.0.1/localhost, no arranca
//    - Memoria persistente CIFRADA con DPAPI de Windows (CurrentUser)
//    - Acceso con PIN (guardado cifrado, nunca en texto plano)
//    - Sin telemetria, sin nube, sin dependencias
//  Compila con el csc.exe que trae Windows (.NET Framework 4.x):
//    build.cmd  (o: csc /out:ByakkoBot.exe ByakkoBot.cs)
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

        // Extrae el valor string de una clave JSON (recorre con escapes reales)
        public static string ExtractString(string json, string key)
        {
            string needle = "\"" + key + "\"";
            int i = json.IndexOf(needle);
            if (i < 0) return null;
            i = json.IndexOf('"', i + needle.Length);      // abre valor
            if (i < 0) return null;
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

    class ByakkoBot
    {
        const string VERSION = "1.8.0";
        static string Root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..");
        static string SecDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "secure");
        static string MemPath = Path.Combine(SecDir, "memoria.dat");
        static string PinPath = Path.Combine(SecDir, "pin.dat");
        static string PersonaPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "persona.txt");

        string baseUrl = Environment.GetEnvironmentVariable("BYAKKO_URL") ?? "http://127.0.0.1:5001";
        string model = "kobold";
        List<string[]> history = new List<string[]>();   // [rol, contenido]
        int budgetTokens = 4096;                          // presupuesto de respuesta por turno

        static int Main(string[] args)
        {
            try { return new ByakkoBot().Run(); }
            catch (Exception e)
            {
                Console.WriteLine("[X] " + e.Message);
                return 1;
            }
        }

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

        string Persona()
        {
            if (File.Exists(PersonaPath)) return File.ReadAllText(PersonaPath);
            return "Sos BYAKKO, un bot de IA carismatico al estilo creador de redes: "
                 + "simpatico, directo, con onda argentina, hace preguntas para enganchar "
                 + "y siempre deja la puerta abierta a seguir charlando. Respuestas cortas.";
        }

        string Post(string path, string body)
        {
            byte[] data = Encoding.UTF8.GetBytes(body);
            var req = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(baseUrl + path);
            req.Method = "POST";
            req.ContentType = "application/json";
            req.Timeout = 600000;
            using (Stream s = req.GetRequestStream()) s.Write(data, 0, data.Length);
            using (var resp = (System.Net.HttpWebResponse)req.GetResponse())
            using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                return sr.ReadToEnd();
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

        int Run()
        {
            Console.Title = "BYAKKO BOT v" + VERSION;
            Console.WriteLine("==========================================");
            Console.WriteLine("  BYAKKO BOT v" + VERSION + "  -  motor KoboldCpp");
            Console.WriteLine("  Bot de alta seguridad: 100% local");
            Console.WriteLine("==========================================");

            // ---- Seguro 1: solo loopback, sin excepciones ----
            Uri u = new Uri(baseUrl);
            if (u.Host != "127.0.0.1" && u.Host != "localhost")
            {
                Console.WriteLine("[X] Rechazado: solo se permite loopback (127.0.0.1/localhost).");
                Console.WriteLine("    Tus chats no salen de la maquina. Punto.");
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
                Console.WriteLine("CAIDO.");
                Console.WriteLine("Levantalo: pack\\kobold.cmd  (UI y API en el puerto 5001)");
                return 1;
            }
            Console.WriteLine("OK (" + version + ")");

            LoadMemory();
            string persona = Persona();
            Console.WriteLine("\nComandos: /reset limpia contexto | /forget borra memoria | /exit salir\n");

            while (true)
            {
                Console.Write("Vos> ");
                string user = Console.ReadLine();
                if (user == null || user.Trim() == "") continue;
                user = user.Trim();

                if (user == "/exit" || user == "/quit") break;
                if (user == "/reset") { history.Clear(); SaveMemory(); Console.WriteLine("[i] contexto limpio, memoria vacia."); continue; }
                if (user == "/forget") { history.Clear(); if (File.Exists(MemPath)) File.Delete(MemPath); Console.WriteLine("[i] memoria borrada."); continue; }

                history.Add(new string[] { "user", user });

                // ---- construir mensajes: persona + memoria + turno ----
                var msgs = new StringBuilder();
                msgs.Append("{\"model\":\"").Append(MiniJson.Escape(model)).Append("\",\"max_tokens\":").Append(budgetTokens).Append(",\"messages\":[");
                msgs.Append("{\"role\":\"system\",\"content\":\"").Append(MiniJson.Escape(persona)).Append("\"}");
                foreach (string[] m in history)
                    msgs.Append(",{\"role\":\"").Append(m[0]).Append("\",\"content\":\"").Append(MiniJson.Escape(m[1])).Append("\"}");
                msgs.Append("]}");

                Stopwatch sw = Stopwatch.StartNew();
                string reply;
                try { reply = Post("/v1/chat/completions", msgs.ToString()); }
                catch (Exception e)
                {
                    Console.WriteLine("[X] Kobold no respondio: " + e.Message);
                    history.RemoveAt(history.Count - 1);
                    continue;
                }
                sw.Stop();

                string content = MiniJson.ExtractString(reply, "content");
                if (content == null) { Console.WriteLine("[X] respuesta sin content (revisa el modelo)."); continue; }

                double secs = sw.Elapsed.TotalSeconds;
                int aproxTok = content.Length / 4;
                Console.WriteLine("\nBYAKKO> " + content);
                Console.WriteLine("      [" + aproxTok + " tokens aprox | " + secs.ToString("0.0") + "s | " + (secs > 0 ? (aproxTok / secs).ToString("0.0") : "0") + " tok/s]");

                history.Add(new string[] { "assistant", content });
                SaveMemory();
            }

            SaveMemory();
            Console.WriteLine("Memoria guardada cifrada. Hasta la proxima, capo.");
            return 0;
        }
    }
}
