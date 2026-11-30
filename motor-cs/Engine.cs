// ============================================================
//  BYAKKO ENGINE v1.0 - el LLM corre en tu PC COMO un AAA, en C#
//  No es un juego de texto: es el runtime del motor presentado
//  como un videojuego triple A:
//    - Boot de motor: chequeos en pantalla (motor, GPU, nucleos)
//    - FPS en vivo: tokens por segundo contados como frames
//    - Telemetria: CPU %, GPU % y VRAM como medidores de juego
//    - Presets de calidad: ULTRA / ALTO / ECO (temperatura, presupuesto)
//    - Streaming token a token desde KoboldCpp / llama-server
//    - SOLO loopback. Sin telemetria externa, sin dependencias
//
//  Compila:  build.cmd   (csc /out:Engine.exe Engine.cs)
//  Corre:    engine.cmd
// ============================================================
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;

namespace Byakko
{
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

    class Engine
    {
        const string VERSION = "1.0";
        static string Root = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ".."));
        static string LogDir = Path.Combine(Root, "chat-log");

        string baseUrl = Environment.GetEnvironmentVariable("BYAKKO_URL") ?? "http://127.0.0.1:8080";
        int turnos = 0;
        double fpsProm = 0;
        int fpsVueltas = 0;
        double fpsPico = 0;
        bool mostrarTelemetria = true;

        // preset de calidad (como graficos de un AAA)
        string preset = "ULTRA";
        double temperatura = 0.8;
        int presupuesto = 512;

        PerformanceCounter cpuCounter;
        DateTime gpuUltimaVez = DateTime.MinValue;
        string gpuCache = "GPU: sin datos (nvidia-smi no encontrado)";

        static int Main(string[] args)
        {
            Console.Title = "BYAKKO ENGINE v" + VERSION;
            try { return new Engine().Run(args); }
            catch (Exception e)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("[X] " + e.Message);
                Console.ResetColor();
                return 1;
            }
        }

        // ---------------- telemetria ----------------

        string Cpu()
        {
            try
            {
                if (cpuCounter == null)
                    cpuCounter = new PerformanceCounter("Processor", "% Processor Time", "_Total");
                float v = cpuCounter.NextValue();
                Thread.Sleep(150);
                v = cpuCounter.NextValue();
                return "CPU " + v.ToString("0") + "%";
            }
            catch { return "CPU n/d"; }
        }

        string Gpu()
        {
            if ((DateTime.Now - gpuUltimaVez).TotalSeconds < 5) return gpuCache;
            gpuUltimaVez = DateTime.Now;
            try
            {
                var psi = new ProcessStartInfo();
                psi.FileName = "nvidia-smi";
                psi.Arguments = "--query-gpu=utilization.gpu,memory.used,memory.total --format=csv,noheader";
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.CreateNoWindow = true;
                using (var p = Process.Start(psi))
                {
                    string outp = p.StandardOutput.ReadToEnd().Trim();
                    p.WaitForExit(3000);
                    if (outp != "")
                    {
                        string[] partes = outp.Split(',');
                        if (partes.Length >= 3)
                        {
                            gpuCache = "GPU " + partes[0].Trim() + " | VRAM " + partes[1].Trim() + " / " + partes[2].Trim();
                            return gpuCache;
                        }
                    }
                }
            }
            catch { }
            gpuCache = "GPU: sin nvidia-smi (corriendo en CPU/APU)";
            return gpuCache;
        }

        string PresetInfo()
        {
            if (preset == "ULTRA")
                return "ULTRA: todo al maximo. Servidor recomendado: llm serve --ngl 999 --cpu-moe -c 4096";
            if (preset == "ALTO")
                return "ALTO: equilibrio. Servidor recomendado: llm serve --ngl 999 --cpu-moe -c 2048";
            return "ECO: ahorro total. Servidor recomendado: llm serve -c 1024 (todo en CPU)";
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

        // streaming con contador de FPS en vivo (tokens = frames)
        string PostStreamFps(string path, string body)
        {
            byte[] data = Encoding.UTF8.GetBytes(body);
            var req = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(baseUrl + path);
            req.Method = "POST";
            req.ContentType = "application/json";
            req.Timeout = 600000;
            req.ReadWriteTimeout = 600000;
            using (Stream s = req.GetRequestStream()) s.Write(data, 0, data.Length);
            var sb = new StringBuilder();
            var sw = Stopwatch.StartNew();
            int chars = 0;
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
                    chars += piece.Length;
                    Console.Write(piece);
                }
            }
            sw.Stop();
            return sb.ToString();
        }

        string BuildBody(int maxTokens)
        {
            var msgs = new StringBuilder();
            msgs.Append("{\"model\":\"local\",\"max_tokens\":").Append(maxTokens)
                .Append(",\"temperature\":").Append(temperatura.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture))
                .Append(",\"stream\":true,\"messages\":[");
            foreach (string[] m in history)
                msgs.Append("{\"role\":\"").Append(m[0]).Append("\",\"content\":\"").Append(MiniJson.Escape(m[1])).Append("\"},");
            if (history.Count > 0) msgs.Length--;
            msgs.Append("]}");
            return msgs.ToString();
        }

        // ---------------- HUD ----------------

        void Banner()
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("=================================================");
            Console.WriteLine("   B Y A K K O   E N G I N E   v" + VERSION);
            Console.WriteLine("   Tu LLM corriendo COMO un triple A, en local");
            Console.WriteLine("=================================================");
            Console.ResetColor();
        }

        void Boot()
        {
            Console.Write("\n   [BOOT] motor en " + baseUrl + " ... ");
            bool vivo = false;
            string modelo = "";
            try
            {
                var req = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(baseUrl + "/v1/models");
                req.Method = "GET";
                req.Timeout = 5000;
                using (var resp = (System.Net.HttpWebResponse)req.GetResponse())
                using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    string res = sr.ReadToEnd();
                    modelo = MiniJson.ExtractString(res, "id") ?? "";
                }
                vivo = true;
            }
            catch { }
            if (!vivo)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("APAGADO.");
                Console.ResetColor();
                Console.WriteLine("   Encendelo:  llm serve --ngl 999 --cpu-moe -c 4096   (puerto 8080)");
                Console.WriteLine("   o:          pack\\kobold.cmd                          (puerto 5001)");
                Environment.Exit(1);
            }
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine("OK");
            Console.ResetColor();

            Console.Write("   [BOOT] " + Cpu() + " ... " + Gpu() + " ... nucleos: " + Environment.ProcessorCount + " ... ");
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine("LISTO");
            Console.ResetColor();
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("   [CARGADO] preset: " + preset + " | modelo: " + (modelo != "" ? modelo : "local"));
            Console.ResetColor();
            Console.WriteLine("   (como un AAA: el motor arranca, carga shaders y entra al menu)");
        }

        void Telemetria()
        {
            if (!mostrarTelemetria) return;
            Console.ForegroundColor = ConsoleColor.DarkCyan;
            Console.WriteLine("   " + Cpu() + "  " + Gpu() + "  |  preset " + preset + "  |  temp " + temperatura.ToString("0.0") + "  |  presupuesto " + presupuesto + " frames");
            if (fpsVueltas > 0)
                Console.WriteLine("   FPS promedio: " + (fpsProm / fpsVueltas).ToString("0.0") + " tok/s  |  PICO: " + fpsPico.ToString("0.0") + " tok/s  |  turnos: " + turnos);
            Console.ResetColor();
        }

        void Ayuda()
        {
            Console.ForegroundColor = ConsoleColor.DarkCyan;
            Console.WriteLine("   Comandos: /ultra | /alto | /eco   (presets de calidad)");
            Console.WriteLine("             /temp 0.0-2.0 | /fps (telemetria on/off) | /reset | /exit");
            Console.ResetColor();
        }

        List<string[]> history = new List<string[]>();

        int Run(string[] args)
        {
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i].StartsWith("--url=")) baseUrl = args[i].Substring(6);
                else if (args[i] == "--url") { i++; if (i < args.Length) baseUrl = args[i]; }
            }
            Banner();
            Uri u = new Uri(baseUrl);
            if (u.Host != "127.0.0.1" && u.Host != "localhost")
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("[X] Rechazado: solo se permite loopback (127.0.0.1/localhost).");
                Console.ResetColor();
                return 1;
            }
            Boot();
            if (!Directory.Exists(LogDir)) Directory.CreateDirectory(LogDir);
            string logPath = Path.Combine(LogDir, "engine-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".log");
            Console.WriteLine();
            Ayuda();

            while (true)
            {
                Console.WriteLine();
                Telemetria();
                Console.ForegroundColor = ConsoleColor.Cyan;
                Console.Write("[FRAME " + (turnos + 1).ToString("000") + "] TU PROMPT> ");
                Console.ResetColor();
                string user = Console.ReadLine();
                if (user == null || user.Trim() == "") continue;
                user = user.Trim();

                if (user == "/exit" || user == "/quit") break;
                if (user == "/ultra") { preset = "ULTRA"; temperatura = 0.8; presupuesto = 512; Console.WriteLine("   preset: ULTRA (graficos al mango)"); continue; }
                if (user == "/alto") { preset = "ALTO"; temperatura = 0.7; presupuesto = 384; Console.WriteLine("   preset: ALTO (equilibrio)"); continue; }
                if (user == "/eco") { preset = "ECO"; temperatura = 0.5; presupuesto = 200; Console.WriteLine("   preset: ECO (ahorro)"); continue; }
                if (user.StartsWith("/temp "))
                {
                    double t;
                    if (double.TryParse(user.Substring(6).Trim().Replace(",", "."), System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out t) && t >= 0 && t <= 2)
                    { temperatura = t; Console.WriteLine("   temperatura: " + t.ToString("0.0")); }
                    else Console.WriteLine("   temperatura entre 0 y 2");
                    continue;
                }
                if (user == "/fps") { mostrarTelemetria = !mostrarTelemetria; Console.WriteLine("   telemetria: " + (mostrarTelemetria ? "ON" : "OFF")); continue; }
                if (user == "/reset") { history.Clear(); Console.WriteLine("   mundo reiniciado (nueva partida del motor)."); continue; }
                if (user == "/help" || user == "/?") { Ayuda(); continue; }

                history.Add(new string[] { "user", user });
                turnos++;

                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.Write("\n   MOTOR> ");
                Console.ResetColor();

                var sw = Stopwatch.StartNew();
                string reply = "";
                try { reply = PostStreamFps("/v1/chat/completions", BuildBody(presupuestoActual())); }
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
                    Console.WriteLine("   [X] respuesta vacia.");
                    Console.ResetColor();
                    history.RemoveAt(history.Count - 1);
                    turnos--;
                    continue;
                }

                try { File.AppendAllText(logPath, "\n=== FRAME " + turnos + " ===\n" + reply + "\n", Encoding.UTF8); }
                catch { }

                double secs = sw.Elapsed.TotalSeconds;
                int frames = reply.Length / 4;
                double fps = secs > 0 ? frames / secs : 0;
                if (fps > 0)
                {
                    fpsProm += fps;
                    fpsVueltas++;
                    if (fps > fpsPico) fpsPico = fps;
                }
                Console.ForegroundColor = ConsoleColor.Green;
                Console.Write("   [TURNO COMPLETO] " + frames + " frames | " + secs.ToString("0.0") + "s | " + fps.ToString("0.0") + " FPS");
                Console.ResetColor();
                Console.WriteLine();

                history.Add(new string[] { "assistant", reply });
            }

            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("Motor apagado limpio. FPS promedio de la sesion: "
                + (fpsVueltas > 0 ? (fpsProm / fpsVueltas).ToString("0.0") : "0") + " tok/s. Hasta la proxima, capo.");
            Console.ResetColor();
            return 0;
        }

        int presupuestoActual() { return presupuesto; }
    }
}
