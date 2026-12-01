// ============================================================
//  OBRERO v1.0 - bot autonomo en C# puro, motor KoboldCpp
//  El set de LLMs convertido en obrero: le das la mision y el
//  planifica, ejecuta, verifica y entrega el informe final.
//
//    - Herramientas: cmd, read, write, list, remember, done
//    - Sandbox: archivos solo dentro de la carpeta del stack
//    - Engrama CIFRADA con DPAPI (memoria que sobrevive sesiones)
//    - Auto-refresh: el contexto se resume solo cuando se llena
//    - HUD de videojuego: turnos, XP, niveles, informe final
//    - SOLO loopback. Sin telemetria, sin nube, sin dependencias
//
//  Compila con el csc.exe que trae Windows (.NET Framework 4.x):
//    build.cmd  (o: csc /out:Obrero.exe /r:System.Security.dll Obrero.cs)
//  Uso:
//    Obrero.exe -m "la mision" [--auto] [--steps 25] [--url http://127.0.0.1:5001]
//    Obrero.exe --registrar "C:\ruta\mi-proyecto"   registra un proyecto (cifrado)
//    Obrero.exe --proyectos                         lista los proyectos registrados
//    Obrero.exe -m "..." --proyecto 2               trabaja en el proyecto numero 2
//    Obrero.exe -m "..." --proyecto "C:\ruta"       trabaja en esa carpeta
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
            return ProtectedData.Protect(data, Encoding.UTF8.GetBytes("ByakkoObrero"), DataProtectionScope.CurrentUser);
        }
        public static byte[] Unprotect(byte[] data)
        {
            return ProtectedData.Unprotect(data, Encoding.UTF8.GetBytes("ByakkoObrero"), DataProtectionScope.CurrentUser);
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

        // Devuelve el primer objeto JSON balanceado de la respuesta
        public static string FindObject(string s)
        {
            int ini = -1, depth = 0;
            bool enString = false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (enString)
                {
                    if (c == '\\') i++;
                    else if (c == '"') enString = false;
                    continue;
                }
                if (c == '"') { enString = true; if (ini < 0) ini = i; continue; }
                if (c == '{')
                {
                    if (depth == 0) ini = i;
                    depth++;
                }
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0 && ini >= 0) return s.Substring(ini, i - ini + 1);
                }
            }
            return null;
        }
    }

    class Obrero
    {
        const string VERSION = "1.1";
        static string Root = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ".."));
        static string SecDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "secure");
        static string EngramPath = Path.Combine(SecDir, "engrama.dat");
        static string ProyectosPath = Path.Combine(SecDir, "proyectos.dat");
        static string LogDir = Path.Combine(Root, "chat-log");

        const string BLOQUEADOS = @"\b(format\s|diskpart|shutdown|bcdedit|vssadmin|cipher\s+/w|reg\s+(add|delete)|netsh)";
        const string PELIGROSOS = @"(\bdel\s+/[sq]|\brd\s+/s|\brmdir\s+/s|remove-item\s.*-recurse|\brm\s+-[rf]+|\bgit\s+push|\bpip\s+install|\bnpm\s+(install|i)\b)";

        string baseUrl = "http://127.0.0.1:5001";
        string mission = "";
        int steps = 25;
        bool auto = false;
        bool caja = false;
        int xp = 0;
        string proyecto = "";
        List<string> engrama = new List<string>();
        List<string> proyectos = new List<string>();
        List<string[]> history = new List<string[]>();

        const string SYS = "Sos EL OBRERO, un bot autonomo que trabaja para tu jefe. Haces el 95% del trabajo: "
            + "el jefe solo da la mision y lee el informe final.\n\n"
            + "MISION ACTUAL: {MISSION}\n\n"
            + "REGLAS:\n"
            + "1. En cada turno respondes SOLO un JSON con una accion, sin texto fuera del JSON. Herramientas:\n"
            + "   {\"tool\": \"cmd\", \"command\": \"...\"}  correr un comando\n"
            + "   {\"tool\": \"read\", \"path\": \"...\"}  leer un archivo\n"
            + "   {\"tool\": \"write\", \"path\": \"...\", \"content\": \"...\"}  crear o sobrescribir\n"
            + "   {\"tool\": \"list\", \"path\": \"...\"}  listar una carpeta\n"
            + "   {\"tool\": \"remember\", \"text\": \"...\"}  grabar dato en la engrama permanente\n"
            + "   {\"tool\": \"done\", \"report\": \"...\"}  terminar con el informe final\n"
            + "2. Pensas como capataz: primero exploras (list/read), despues actulas, y verificas antes de dar nada por hecho.\n"
            + "3. Trabajas por pasos chicos: un paso = una accion.\n"
            + "4. No preguntas: decidis solo y seguis. Si algo falla, probas otro camino.\n"
            + "5. Cuando la mision esta cumplida y verificada, cerras con done y un informe claro.\n"
            + "6. Los archivos se manejan dentro de la carpeta de trabajo.\n";

        static int Main(string[] args)
        {
            Console.Title = "OBRERO v" + VERSION + " - modo videojuego";
            try { return new Obrero().Run(args); }
            catch (Exception e)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("[X] " + e.Message);
                Console.ResetColor();
                return 1;
            }
        }

        // ---------------- argumentos ----------------

        int Run(string[] args)
        {
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (a == "-m" || a == "--mission") { i++; if (i < args.Length) mission = args[i]; }
                else if (a.StartsWith("--mission=")) mission = a.Substring(10);
                else if (a == "--auto") auto = true;
                else if (a == "--caja") caja = true;
                else if (a.StartsWith("--steps=")) int.TryParse(a.Substring(8), out steps);
                else if (a == "--steps") { i++; if (i < args.Length) int.TryParse(args[i], out steps); }
                else if (a.StartsWith("--url=")) baseUrl = a.Substring(6);
                else if (a == "--url") { i++; if (i < args.Length) baseUrl = args[i]; }
                else if (a == "--proyectos") { ListarProyectos(); return 0; }
                else if (a == "--registrar") { i++; if (i < args.Length) return Registrar(args[i]); }
                else if (a.StartsWith("--registrar=")) return Registrar(a.Substring(11));
                else if (a == "--proyecto") { i++; if (i < args.Length) proyecto = args[i]; }
                else if (a.StartsWith("--proyecto=")) proyecto = a.Substring(11);
                else if (mission == "" && !a.StartsWith("-")) mission = a;
            }
            if (mission == "")
            {
                Console.Write("Mision del jefe> ");
                mission = Console.ReadLine();
                if (mission == null || mission.Trim() == "")
                {
                    Console.WriteLine("[X] sin mision no hay turno.");
                    return 1;
                }
                mission = mission.Trim();
            }

            LoadProyectos();
            if (proyecto != "")
            {
                string elegido = proyecto;
                int num;
                if (int.TryParse(proyecto, out num) && num >= 1 && num <= proyectos.Count)
                    elegido = proyectos[num - 1];
                if (!Directory.Exists(elegido))
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine("[X] proyecto invalido: " + elegido);
                    Console.ResetColor();
                    return 1;
                }
                proyecto = Path.GetFullPath(elegido);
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

            if (!Directory.Exists(SecDir)) Directory.CreateDirectory(SecDir);
            if (!Directory.Exists(LogDir)) Directory.CreateDirectory(LogDir);
            string logPath = Path.Combine(LogDir, "obrero-cs-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".log");
            LoadEngram();

            history.Add(new string[] { "user", "Arranca la mision. Primera accion en JSON." });
            string informe = null;

            for (int paso = 1; paso <= steps; paso++)
            {
                TrimContext();
                string reply;
                try { reply = Post("/v1/chat/completions", BuildBody(false)); }
                catch (Exception e)
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine("[X] el motor no respondio: " + e.Message);
                    Console.ResetColor();
                    break;
                }
                AppendLog(logPath, "=== TURNO " + paso + " ===\n" + reply + "\n");

                string json = MiniJson.FindObject(reply);
                if (json == null)
                {
                    history.Add(new string[] { "assistant", reply });
                    history.Add(new string[] { "user", "Eso no es una accion. Responde SOLO el JSON de una herramienta." });
                    continue;
                }

                string tool = MiniJson.ExtractString(json, "tool") ?? "?";
                string detalle = MiniJson.ExtractString(json, "command");
                if (detalle == null) detalle = MiniJson.ExtractString(json, "path");
                if (detalle == null) detalle = MiniJson.ExtractString(json, "text");
                if (detalle != null && detalle.Length > 90) detalle = detalle.Substring(0, 90);

                Console.ForegroundColor = ConsoleColor.Cyan;
                Console.Write("[TURNO " + paso.ToString("00") + "/" + steps + "] " + tool.ToUpper() + "> ");
                Console.ResetColor();
                Console.WriteLine(detalle);

                string resultado;
                if (tool == "cmd")
                {
                    string comando = MiniJson.ExtractString(json, "command") ?? "";
                    if (Regex.IsMatch(comando, BLOQUEADOS))
                    {
                        resultado = "BLOQUEADO (comando destructivo prohibido, no se ejecuta ni en modo auto)";
                    }
                    else if (!auto && Regex.IsMatch(comando, PELIGROSOS))
                    {
                        Console.ForegroundColor = ConsoleColor.Yellow;
                        Console.Write("    [EVENTO] comando delicado. Permis? [s/N] ");
                        Console.ResetColor();
                        string ok = Console.ReadLine();
                        if (ok == null || ok.Trim().ToLower() != "s") resultado = "DENEGADO por el jefe. Elegi otro camino.";
                        else resultado = Ejecutar(comando);
                    }
                    else resultado = Ejecutar(comando);
                }
                else if (tool == "read") resultado = Leer(MiniJson.ExtractString(json, "path"));
                else if (tool == "write") resultado = Escribir(MiniJson.ExtractString(json, "path"), MiniJson.ExtractString(json, "content") ?? "");
                else if (tool == "list") resultado = Listar(MiniJson.ExtractString(json, "path"));
                else if (tool == "remember")
                {
                    string dato = MiniJson.ExtractString(json, "text") ?? "";
                    engrama.Add("[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "] " + dato);
                    if (engrama.Count > 200) engrama.RemoveRange(0, engrama.Count - 200);
                    SaveEngram();
                    xp += 15;
                    resultado = "OK: grabado en la engrama";
                }
                else if (tool == "done")
                {
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    Console.WriteLine("\n=== BOSS DERROTADO: MISION CUMPLIDA ===");
                    Console.ResetColor();
                    informe = MiniJson.ExtractString(json, "report") ?? "(sin informe)";
                    break;
                }
                else resultado = "ERROR: herramienta desconocida '" + tool + "'";

                if (resultado.StartsWith("OK") || resultado.StartsWith("exit=0"))
                {
                    xp += 10;
                    Console.ForegroundColor = ConsoleColor.Green;
                    Console.Write("    [OK +10 XP]");
                    if (xp % 50 == 0) Console.Write("  << NIVEL " + (xp / 50 + 1) + " >>");
                    Console.ResetColor();
                }
                else if (resultado.StartsWith("ERROR") || resultado.StartsWith("DENEGADO")
                      || resultado.StartsWith("TIMEOUT") || resultado.StartsWith("BLOQUEADO"))
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.Write("    [FALLO]");
                    Console.ResetColor();
                }
                else
                {
                    Console.ForegroundColor = ConsoleColor.DarkCyan;
                    Console.Write("    [DATA]");
                    Console.ResetColor();
                }
                string vista = resultado.Replace("\n", " | ");
                if (vista.Length > 300) vista = vista.Substring(0, 300);
                Console.WriteLine(" " + vista);
                AppendLog(logPath, "RESULTADO: " + resultado + "\n");

                history.Add(new string[] { "assistant", json });
                string paraModelo = resultado.Length > 3000 ? resultado.Substring(0, 3000) : resultado;
                history.Add(new string[] { "user", "RESULTADO DE LA ACCION:\n" + paraModelo
                    + "\n\nSiguiente accion (JSON). Si la mision esta cumplida y verificada, cierra con done y el informe." });
            }

            if (informe == null) informe = "GAME OVER: se agoto el presupuesto de " + steps + " turnos. XP final: " + xp + ".";
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("\n=== BOTIN: INFORME DEL OBRERO ===");
            Console.ResetColor();
            Console.WriteLine(informe);
            Console.ForegroundColor = ConsoleColor.Magenta;
            Console.WriteLine("[XP FINAL: " + xp + " | NIVEL " + (xp / 50 + 1) + "]");
            Console.ResetColor();
            Console.WriteLine("Log completo: " + logPath);
            return 0;
        }

        void Banner()
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("==========================================");
            Console.WriteLine("  OBRERO v" + VERSION + "  -  MODO VIDEOJUEGO (C#)");
            Console.WriteLine("  Bot autonomo: el 95% del trabajo es suyo");
            Console.WriteLine("==========================================");
            Console.ResetColor();
            Console.WriteLine("  MISION: " + mission);
            Console.WriteLine("  HP (turnos): " + steps + "   XP: 0   NIVEL: 1");
            Console.WriteLine("  MODO: " + (auto ? "AUTO TOTAL" : "SUPERVISADO (pide permiso en comandos delicados)"));
            Console.WriteLine("  CAJA: " + (caja ? (RutaCaja() != null ? "ACTIVA (Job Object: RAM, CPU, timeout, kill total)" : "PEDIDA pero no encontre caja-cs\\Caja.exe: corre sin caja") : "no (usa --caja para blindar)"));
            Console.WriteLine("  PROYECTO: " + (proyecto != "" ? proyecto : "el stack (obrero-cs/../)"));
            Console.WriteLine("  Motor: " + baseUrl + " (solo loopback)");
            Console.WriteLine("==========================================");
        }

        // ---------------- herramientas ----------------

        string Sandbox(string path)
        {
            if (path == null || path.Trim() == "") return null;
            if (!Path.IsPathRooted(path))
            {
                string baseRel = proyecto != "" ? proyecto : Root;
                path = Path.Combine(baseRel, path);
            }
            try { path = Path.GetFullPath(path); }
            catch { return null; }
            string r1 = Path.GetFullPath(Root).TrimEnd('\\', '/');
            string r2 = Path.GetFullPath(Directory.GetCurrentDirectory()).TrimEnd('\\', '/');
            if (path == r1 || path.StartsWith(r1 + Path.DirectorySeparatorChar)
                || path == r2 || path.StartsWith(r2 + Path.DirectorySeparatorChar)) return path;
            if (proyecto != "")
            {
                string r3 = Path.GetFullPath(proyecto).TrimEnd('\\', '/');
                if (path == r3 || path.StartsWith(r3 + Path.DirectorySeparatorChar)) return path;
            }
            return null;
        }

        string RutaCaja()
        {
            string c1 = Path.Combine(Root, "caja-cs", "Caja.exe");
            if (File.Exists(c1)) return c1;
            string c2 = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Caja.exe");
            if (File.Exists(c2)) return c2;
            return null;
        }

        string Ejecutar(string comando)
        {
            if (comando.Trim() == "") return "ERROR: comando vacio";
            if (caja)
            {
                string rutaCaja = RutaCaja();
                if (rutaCaja != null) return EjecutarEnCaja(rutaCaja, comando);
            }
            var psi = new ProcessStartInfo();
            psi.FileName = "cmd.exe";
            psi.Arguments = "/c " + comando;
            psi.WorkingDirectory = proyecto != "" ? proyecto : Root;
            psi.UseShellExecute = false;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.CreateNoWindow = true;
            var sb = new StringBuilder();
            try
            {
                using (var p = Process.Start(psi))
                {
                    var hiloOut = new Thread(delegate()
                    {
                        string line;
                        while ((line = p.StandardOutput.ReadLine()) != null) lock (sb) sb.AppendLine(line);
                    });
                    var hiloErr = new Thread(delegate()
                    {
                        string line;
                        while ((line = p.StandardError.ReadLine()) != null) lock (sb) sb.AppendLine(line);
                    });
                    hiloOut.Start(); hiloErr.Start();
                    if (!p.WaitForExit(180000))
                    {
                        try { p.Kill(); } catch { }
                        return "TIMEOUT: el comando corrio mas de 180s y se corto";
                    }
                    hiloOut.Join(3000); hiloErr.Join(3000);
                    string salida = sb.ToString().Trim();
                    if (salida.Length > 3000) salida = salida.Substring(0, 3000);
                    return "exit=" + p.ExitCode + (salida != "" ? "\n" + salida : "\n(sin salida)");
                }
            }
            catch (Exception e) { return "ERROR: " + e.Message; }
        }

        string EjecutarEnCaja(string rutaCaja, string comando)
        {
            string dir = proyecto != "" ? proyecto : Root;
            var psi = new ProcessStartInfo();
            psi.FileName = rutaCaja;
            psi.Arguments = "-c \"" + comando + "\" --dir \"" + dir + "\" --auto --seg 170 --ram 1024";
            psi.WorkingDirectory = dir;
            psi.UseShellExecute = false;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.CreateNoWindow = true;
            var sb = new StringBuilder();
            try
            {
                using (var p = Process.Start(psi))
                {
                    var hiloOut = new Thread(delegate()
                    {
                        string line;
                        while ((line = p.StandardOutput.ReadLine()) != null) lock (sb) sb.AppendLine(line);
                    });
                    var hiloErr = new Thread(delegate()
                    {
                        string line;
                        while ((line = p.StandardError.ReadLine()) != null) lock (sb) sb.AppendLine(line);
                    });
                    hiloOut.Start(); hiloErr.Start();
                    if (!p.WaitForExit(180000))
                    {
                        try { p.Kill(); } catch { }
                        return "TIMEOUT: el comando corrio mas de 180s y se corto";
                    }
                    hiloOut.Join(3000); hiloErr.Join(3000);
                    string salida = sb.ToString().Trim();
                    if (salida.Length > 3000) salida = salida.Substring(0, 3000);
                    return salida != "" ? salida : "(sin salida)";
                }
            }
            catch (Exception e) { return "ERROR en la caja: " + e.Message; }
        }

        string Leer(string path)
        {
            string p = Sandbox(path);
            if (p == null || !File.Exists(p))
                return "ERROR: no puedo leer '" + path + "' (fuera de la carpeta de trabajo o inexistente)";
            string txt = File.ReadAllText(p);
            return txt.Length > 3000 ? txt.Substring(0, 3000) : txt;
        }

        string Escribir(string path, string content)
        {
            string p = Sandbox(path);
            if (p == null) return "ERROR: no puedo escribir fuera de la carpeta de trabajo: " + path;
            string dir = Path.GetDirectoryName(p);
            if (dir != null && dir != "" && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(p, content);
            return "OK: escrito " + p + " (" + content.Length + " bytes)";
        }

        string Listar(string path)
        {
            string p = Sandbox(path == null ? "." : path);
            if (p == null || !Directory.Exists(p))
                return "ERROR: carpeta invalida: " + path;
            string[] entradas = Directory.GetFileSystemEntries(p);
            Array.Sort(entradas, StringComparer.OrdinalIgnoreCase);
            var sb = new StringBuilder();
            int n = 0;
            foreach (string e in entradas)
            {
                if (n++ >= 200) { sb.AppendLine("..."); break; }
                sb.Append(Directory.Exists(e) ? "[D] " : "[F] ").AppendLine(Path.GetFileName(e));
            }
            return sb.ToString().TrimEnd();
        }

        // ---------------- proyectos ----------------

        void LoadProyectos()
        {
            if (!Directory.Exists(SecDir)) Directory.CreateDirectory(SecDir);
            if (!File.Exists(ProyectosPath)) return;
            string raw = Secure.LoadEncrypted(ProyectosPath);
            foreach (string line in raw.Split('\n')) if (line.Trim() != "") proyectos.Add(line);
        }

        void SaveProyectos()
        {
            var sb = new StringBuilder();
            foreach (string p in proyectos) sb.AppendLine(p);
            Secure.SaveEncrypted(ProyectosPath, sb.ToString());
        }

        int Registrar(string ruta)
        {
            if (ruta == null || ruta.Trim() == "" || !Directory.Exists(ruta))
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("[X] carpeta invalida: " + ruta);
                Console.ResetColor();
                return 1;
            }
            string full = Path.GetFullPath(ruta);
            LoadProyectos();
            if (proyectos.Contains(full))
            {
                Console.WriteLine("Ya estaba registrado: " + full);
                return 0;
            }
            proyectos.Add(full);
            SaveProyectos();
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine("[OK] proyecto registrado (cifrado): " + full);
            Console.ResetColor();
            Console.WriteLine("Usalo con: Obrero.exe -m \"...\" --proyecto " + proyectos.Count);
            return 0;
        }

        int ListarProyectos()
        {
            LoadProyectos();
            if (proyectos.Count == 0)
            {
                Console.WriteLine("No hay proyectos registrados. Registra uno:");
                Console.WriteLine("  Obrero.exe --registrar \"C:\\ruta\\mi-proyecto\"");
                return 0;
            }
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("PROYECTOS registrados (cifrados): " + proyectos.Count);
            for (int i = 0; i < proyectos.Count; i++)
                Console.WriteLine("  " + (i + 1) + ") " + proyectos[i]);
            Console.ResetColor();
            return 0;
        }

        // ---------------- memoria ----------------

        void LoadEngram()
        {
            if (!File.Exists(EngramPath)) return;
            string raw = Secure.LoadEncrypted(EngramPath);
            foreach (string line in raw.Split('\n')) if (line.Trim() != "") engrama.Add(line);
            if (engrama.Count > 0)
            {
                Console.ForegroundColor = ConsoleColor.Magenta;
                Console.WriteLine("Engrama cargada: " + engrama.Count + " datos cifrados de misiones previas.");
                Console.ResetColor();
            }
        }

        void SaveEngram()
        {
            var sb = new StringBuilder();
            foreach (string d in engrama) sb.AppendLine(d);
            Secure.SaveEncrypted(EngramPath, sb.ToString());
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

        string BuildBody(bool stream)
        {
            var msgs = new StringBuilder();
            msgs.Append("{\"model\":\"kobold\",\"max_tokens\":400,\"stream\":false,\"messages\":[");
            msgs.Append("{\"role\":\"system\",\"content\":\"").Append(MiniJson.Escape(SystemPrompt())).Append("\"}");
            foreach (string[] m in history)
                msgs.Append(",{\"role\":\"").Append(m[0]).Append("\",\"content\":\"").Append(MiniJson.Escape(m[1])).Append("\"}");
            msgs.Append("]}");
            return msgs.ToString();
        }

        string SystemPrompt()
        {
            string p = SYS.Replace("{MISSION}", mission);
            if (engrama.Count > 0)
            {
                p += "\nENGRAMA (memoria de misiones previas):\n";
                int desde = Math.Max(0, engrama.Count - 10);
                for (int i = desde; i < engrama.Count; i++) p += "- " + engrama[i] + "\n";
            }
            return p;
        }

        // ---------------- auto-refresh ----------------

        int EstTokens()
        {
            int est = 0;
            foreach (string[] m in history) est += m[1].Length / 4 + 8;
            return est;
        }

        void TrimContext()
        {
            if (EstTokens() < 2800 || history.Count < 6) return;
            var old = new List<string[]>();
            var recent = new List<string[]>();
            for (int i = 0; i < history.Count; i++)
            {
                if (i < history.Count - 4) old.Add(history[i]);
                else recent.Add(history[i]);
            }
            var body = new StringBuilder();
            body.Append("{\"model\":\"kobold\",\"max_tokens\":250,\"stream\":false,\"messages\":[")
                .Append("{\"role\":\"system\",\"content\":\"Sos un resumidor. Resumi en hasta 150 palabras conservando datos, decisiones y pendientes. Respondes solo el resumen.\"}");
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
                    history.Add(new string[] { "user", "(resumen automatico de turnos previos: " + content.Trim() + ")" });
                    foreach (string[] m in recent) history.Add(m);
                    Console.ForegroundColor = ConsoleColor.Magenta;
                    Console.WriteLine("[AUTO-REFRESH] contexto resumido. La engrama no se toca.");
                    Console.ResetColor();
                }
            }
            catch { }
        }

        static void AppendLog(string path, string text)
        {
            try { File.AppendAllText(path, text, Encoding.UTF8); }
            catch { }
        }
    }
}
