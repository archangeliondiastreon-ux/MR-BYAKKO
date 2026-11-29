// ============================================================
//  MOTORES v1.0 - gestor del musculo nativo en C# puro
//  Inventario y descarga de motores C++ del stack:
//    - llama.cpp  (C++, motor principal: llama-server / llama-cli)
//    - KoboldCpp  (C++, UI + API Kobold en el puerto 5001)
//    - llamafile  (C++, motor y servidor en un solo exe)
//    - Ollama     (Go con llama.cpp adentro, si lo tenes aparte)
//  Descarga con reanudacion (Range), cero dependencias externas.
//  Sin PIN ni secretos: solo mueve archivos y procesos.
//  Compila con el csc.exe que trae Windows (.NET Framework 4.x):
//    build.cmd  (o: csc /out:Motores.exe Motores.cs)
// ============================================================
using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;

namespace Byakko
{
    class Motores
    {
        const string VERSION = "1.0";
        static string Root = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ".."));
        static string BinDir = AppDomain.CurrentDomain.BaseDirectory;
        static string PackDir = Path.Combine(Root, "pack");

        const string KOBOLD_URL = "https://github.com/LostRuins/koboldcpp/releases/download/v1.125.1/koboldcpp.exe";
        const string LLAMAFILE_URL = "https://github.com/Mozilla-Ocho/llamafile/releases/download/0.9.3/llamafile-0.9.3";

        static int Main(string[] args)
        {
            Console.Title = "MOTORES v" + VERSION + " - musculo nativo";
            Banner();
            try
            {
                if (args.Length >= 2 && args[0] == "pull") return Pull(args[1]);
                if (args.Length >= 1 && args[0] == "run" && args.Length >= 2) return Run(args[1]);
                return Status();
            }
            catch (Exception e)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("[X] " + e.Message);
                Console.ResetColor();
                return 1;
            }
        }

        static void Banner()
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("==========================================");
            Console.WriteLine("  MOTORES v" + VERSION + "  -  musculo nativo (C++)");
            Console.WriteLine("  Descarga con resume, sin instalar nada");
            Console.WriteLine("==========================================");
            Console.ResetColor();
        }

        // ---------------- busqueda de binarios ----------------

        static string FindOnPath(string exe)
        {
            string path = Environment.GetEnvironmentVariable("PATH") ?? "";
            foreach (string dir in path.Split(';'))
            {
                if (dir.Trim() == "") continue;
                string cand = Path.Combine(dir.Trim(), exe);
                if (File.Exists(cand)) return cand;
            }
            return null;
        }

        static string FindLlama(string exe)
        {
            string[] sitios = new string[] {
                Path.Combine(Root, "llama.cpp", "build", "bin", exe),
                Path.Combine(BinDir, exe),
            };
            foreach (string s in sitios) if (File.Exists(s)) return s;
            return FindOnPath(exe);
        }

        static string Human(double n)
        {
            string[] units = { "B", "KB", "MB", "GB" };
            int u = 0;
            while (n >= 1024 && u < 3) { n /= 1024; u++; }
            return n.ToString("0.0") + " " + units[u];
        }

        // ---------------- inventario ----------------

        static int Status()
        {
            bool completo = true;

            string llamaServer = FindLlama("llama-server.exe");
            string llamaCli = FindLlama("llama-cli.exe");
            Console.Write(Estado(llamaServer != null));
            Console.Write(" llama.cpp (C++): ");
            if (llamaServer != null) Console.WriteLine(llamaServer + (llamaCli != null ? " (+llama-cli)" : ""));
            else { Console.WriteLine("no encontrado. Bajalo precompilado con: pack\\wizard.py"); completo = false; }

            string kobold = Path.Combine(PackDir, "koboldcpp.exe");
            bool koboldOk = File.Exists(kobold);
            Console.Write(Estado(koboldOk));
            Console.Write(" KoboldCpp (C++): ");
            Console.WriteLine(koboldOk ? Human(new FileInfo(kobold).Length) + " - listear con pack\\kobold.cmd"
                                       : "no descargado. Bajalo: Motores.exe pull kobold");
            if (!koboldOk) completo = false;

            string llamafile = Path.Combine(BinDir, "llamafile.exe");
            if (!File.Exists(llamafile)) llamafile = FindOnPath("llamafile.exe");
            bool lfOk = llamafile != null;
            Console.Write(Estado(lfOk));
            Console.Write(" llamafile (C++, un solo exe): ");
            Console.WriteLine(lfOk ? llamafile : "no descargado. Bajalo: Motores.exe pull llamafile");
            if (!lfOk) completo = false;

            string ollama = FindOnPath("ollama.exe");
            bool ollamaVivo = false;
            if (ollama != null)
            {
                try
                {
                    var req = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:11434/api/version");
                    req.Method = "GET";
                    req.Timeout = 2000;
                    using (var resp = (HttpWebResponse)req.GetResponse()) ollamaVivo = resp.StatusCode == HttpStatusCode.OK;
                }
                catch { }
            }
            Console.Write(Estado(ollamaVivo));
            Console.Write(" Ollama (Go con llama.cpp adentro): ");
            Console.WriteLine(ollamaVivo ? "corriendo en :11434" : (ollama != null ? "instalado pero abajo (ollama serve)" : "no instalado (opcional)"));

            Console.WriteLine();
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("Uso: Motores.exe pull kobold    (660 MB: UI Kobold + API)");
            Console.WriteLine("     Motores.exe pull llamafile (200 MB: motor en un solo exe)");
            Console.WriteLine("     Motores.exe run kobold     (lanza KoboldCpp)");
            Console.ResetColor();
            Console.WriteLine();
            Console.WriteLine(completo ? "Musculo al dia, capo." : "Falta musculo: usa los pull de arriba.");
            return 0;
        }

        static ConsoleColor Estado(bool ok)
        {
            return ok ? ConsoleColor.Green : ConsoleColor.Yellow;
        }

        // ---------------- descarga con resume ----------------

        static int Pull(string nombre)
        {
            string url, dest;
            if (nombre == "kobold") { url = KOBOLD_URL; dest = Path.Combine(PackDir, "koboldcpp.exe"); }
            else if (nombre == "llamafile") { url = LLAMAFILE_URL; dest = Path.Combine(BinDir, "llamafile.exe"); }
            else
            {
                Console.WriteLine("[X] motor desconocido: opciones kobold o llamafile");
                return 1;
            }
            if (File.Exists(dest))
            {
                Console.WriteLine("Ya existe: " + dest);
                return 0;
            }
            if (!Directory.Exists(PackDir)) Directory.CreateDirectory(PackDir);
            Console.WriteLine("Bajando " + nombre + " a " + dest);
            Console.WriteLine("Se reanuda solo si se corta la red.\n");
            Download(url, dest);
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine("\nOK: " + dest + " (" + Human(new FileInfo(dest).Length) + ")");
            Console.ResetColor();
            return 0;
        }

        static void Download(string url, string dest)
        {
            string tmp = dest + ".part";
            long done = File.Exists(tmp) ? new FileInfo(tmp).Length : 0;
            var sw = Stopwatch.StartNew();
            while (true)
            {
                try
                {
                    var req = (HttpWebRequest)WebRequest.Create(url);
                    req.Method = "GET";
                    req.Timeout = 600000;
                    req.ReadWriteTimeout = 600000;
                    if (done > 0) req.AddRange(done);
                    using (var resp = (HttpWebResponse)req.GetResponse())
                    {
                        long total = resp.ContentLength + (resp.StatusCode == HttpStatusCode.PartialContent ? done : 0);
                        FileMode modo = (resp.StatusCode == HttpStatusCode.PartialContent && done > 0)
                            ? FileMode.Append : FileMode.Create;
                        using (Stream input = resp.GetResponseStream())
                        using (var output = new FileStream(tmp, modo))
                        {
                            long t0 = sw.ElapsedMilliseconds;
                            long baseBytes = done;
                            byte[] buf = new byte[1 << 20];
                            int n;
                            while ((n = input.Read(buf, 0, buf.Length)) > 0)
                            {
                                output.Write(buf, 0, n);
                                done += n;
                                if (sw.ElapsedMilliseconds - t0 > 500)
                                {
                                    t0 = sw.ElapsedMilliseconds;
                                    double mbps = (done - baseBytes) / 1e6 / Math.Max(0.5, (sw.ElapsedMilliseconds - t0) / 1000.0);
                                    string pct = total > 0 ? " " + (done * 100 / total) + "%" : "";
                                    Console.Write("\r  " + Human(done) + " / " + (total > 0 ? Human(total) : "?") + pct + "   ");
                                }
                            }
                        }
                    }
                    File.Move(tmp, dest);
                    return;
                }
                catch (Exception e)
                {
                    Console.WriteLine("\n  [i] corte de red (" + e.Message + "), reanudando desde " + Human(done) + "...");
                    Thread.Sleep(3000);
                }
            }
        }

        // ---------------- lanzar ----------------

        static int Run(string nombre)
        {
            if (nombre == "kobold")
            {
                string exe = Path.Combine(PackDir, "koboldcpp.exe");
                if (!File.Exists(exe))
                {
                    Console.WriteLine("[X] no esta: bajalo primero con Motores.exe pull kobold");
                    return 1;
                }
                Console.WriteLine("Levantando KoboldCpp (UI + API en el puerto 5001, Ctrl+C aqui no lo mata)...");
                Process.Start(exe, "--host 127.0.0.1 --port 5001");
                return 0;
            }
            Console.WriteLine("[X] no se como lanzar '" + nombre + "' (solo kobold por ahora)");
            return 1;
        }
    }
}
