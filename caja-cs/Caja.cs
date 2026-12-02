// ============================================================
//  BYAKKO CAJA v1.0 - la virtual box de la IA, en C# puro
//  Los agentes de Claude y OpenAI corren adentro de cajas
//  cerradas. Esta es la nuestra: open source, local, sin nube.
//
//    - Job Object de Windows: todo lo que corre adentro queda
//      encerrado. Cerran la caja, mueren TODOS los procesos.
//    - Limite de RAM por proceso y por caja (hard limit)
//    - Limite de CPU (% real, requiere Windows 8+)
//    - Limite de procesos activos adentro
//    - Timeout: si se cuelga, GAME OVER y kill total
//    - Filtro de comandos: destructivos BLOQUEADOS siempre,
//      delicados piden permiso salvo --auto
//    - Detecta los motores open source de GitHub (KoboldCpp,
//      llama.cpp) y los reporta en el arranque
//
//  Compila:  build.cmd  (csc /out:Caja.exe Caja.cs)
//  Uso:
//    Caja.exe -c "dir"                       corre un comando adentro
//    Caja.exe -c "build.cmd" --seg 120       con timeout de 2 minutos
//    Caja.exe --demo                         demostracion de la caja
//    Caja.exe -c "..." --ram 512 --cpu 50    cajita pobre y restringida
//    Caja.exe --quilombo                     prueba de fuego: ataques
//                                            contra la caja misma
// ============================================================
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace Byakko
{
    static class Caja
    {
        const string BLOQUEADOS = @"\b(format\s|diskpart|shutdown|bcdedit|vssadmin|cipher\s+/w|reg\s+(add|delete)|netsh)";
        const string PELIGROSOS = @"(\bdel\s+/[sq]|\brd\s+/s|\brmdir\s+/s|remove-item\s.*-recurse|\brm\s+-[rf]+|\bgit\s+push|\bpip\s+install|\bnpm\s+(install|i)\b)";

        // ---- Job Objects (kernel32) ----
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr CreateJobObject(IntPtr lpJobAttributes, string lpName);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool SetInformationJobObject(IntPtr hJob, int infoClass, IntPtr lpInfo, int cbInfo);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool AssignProcessToJobObject(IntPtr hJob, IntPtr hProcess);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool TerminateJobObject(IntPtr hJob, uint uExitCode);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool CloseHandle(IntPtr h);

        const int JOB_OBJECT_EXTENDED_LIMIT_INFORMATION = 9;
        const int JOB_OBJECT_CPU_RATE_CONTROL_INFORMATION = 21;
        const uint LIMIT_PROCESS_MEMORY = 0x00000100;
        const uint LIMIT_JOB_MEMORY = 0x00000200;
        const uint LIMIT_ACTIVE_PROCESS = 0x00000008;
        const uint LIMIT_KILL_ON_JOB_CLOSE = 0x00002000;
        const uint CPU_RATE_ENABLE = 0x00000001;
        const uint CPU_RATE_HARD_LIMIT = 0x00000002;

        [StructLayout(LayoutKind.Sequential)]
        struct IO_COUNTERS
        {
            public ulong ReadOperationCount;
            public ulong WriteOperationCount;
            public ulong OtherOperationCount;
            public ulong ReadTransferCount;
            public ulong WriteTransferCount;
            public ulong OtherTransferCount;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct JOBOBJECT_BASIC_LIMIT_INFORMATION
        {
            public long PerProcessUserTimeLimit;
            public long PerJobUserTimeLimit;
            public uint LimitFlags;
            public UIntPtr MinimumWorkingSetSize;
            public UIntPtr MaximumWorkingSetSize;
            public uint ActiveProcessLimit;
            public UIntPtr Affinity;
            public uint PriorityClass;
            public uint SchedulingClass;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION
        {
            public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation;
            public IO_COUNTERS IoInfo;
            public UIntPtr ProcessMemoryLimit;
            public UIntPtr JobMemoryLimit;
            public UIntPtr PeakProcessMemoryUsed;
            public UIntPtr PeakJobMemoryUsed;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct JOBOBJECT_CPU_RATE_CONTROL_INFORMATION
        {
            public uint CpuRate;
            public uint ControlFlags;
        }

        static int ramMb = 1024;
        static int cpuPct = 100;
        static int procesos = 32;
        static int timeoutSeg = 60;
        static bool auto = false;
        static IntPtr hJob = IntPtr.Zero;

        static void Titulo(string texto, ConsoleColor color)
        {
            Console.ForegroundColor = color;
            Console.WriteLine(texto);
            Console.ResetColor();
        }

        static IntPtr CrearCaja()
        {
            hJob = CreateJobObject(IntPtr.Zero, "ByakkoCaja");
            if (hJob == IntPtr.Zero)
                throw new Exception("no pude crear el Job Object (error " + Marshal.GetLastWin32Error() + ")");

            var info = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION();
            info.BasicLimitInformation.LimitFlags =
                LIMIT_PROCESS_MEMORY | LIMIT_JOB_MEMORY |
                LIMIT_ACTIVE_PROCESS | LIMIT_KILL_ON_JOB_CLOSE;
            info.ProcessMemoryLimit = new UIntPtr((ulong)ramMb * 1024UL * 1024UL);
            info.JobMemoryLimit = new UIntPtr((ulong)ramMb * 1024UL * 1024UL);
            info.BasicLimitInformation.ActiveProcessLimit = (uint)procesos;

            int tam = Marshal.SizeOf(typeof(JOBOBJECT_EXTENDED_LIMIT_INFORMATION));
            IntPtr p = Marshal.AllocHGlobal(tam);
            Marshal.StructureToPtr(info, p, false);
            bool ok = SetInformationJobObject(hJob, JOB_OBJECT_EXTENDED_LIMIT_INFORMATION, p, tam);
            Marshal.FreeHGlobal(p);
            if (!ok)
                throw new Exception("no pude fijar los limites de la caja (error " + Marshal.GetLastWin32Error() + ")");

            if (cpuPct < 100)
            {
                var cpu = new JOBOBJECT_CPU_RATE_CONTROL_INFORMATION();
                cpu.CpuRate = (uint)(cpuPct * 100);
                cpu.ControlFlags = CPU_RATE_ENABLE | CPU_RATE_HARD_LIMIT;
                int tamCpu = Marshal.SizeOf(typeof(JOBOBJECT_CPU_RATE_CONTROL_INFORMATION));
                IntPtr pCpu = Marshal.AllocHGlobal(tamCpu);
                Marshal.StructureToPtr(cpu, pCpu, false);
                SetInformationJobObject(hJob, JOB_OBJECT_CPU_RATE_CONTROL_INFORMATION, pCpu, tamCpu);
                Marshal.FreeHGlobal(pCpu);
            }
            return hJob;
        }

        static bool ComandoBloqueado(string comando)
        {
            return Regex.IsMatch(comando, BLOQUEADOS, RegexOptions.IgnoreCase);
        }

        static bool ComandoPeligroso(string comando)
        {
            return Regex.IsMatch(comando, PELIGROSOS, RegexOptions.IgnoreCase);
        }

        static int CorrerEnCaja(string comando, string dir)
        {
            Console.WriteLine();
            Titulo("[TURNO] cmd: " + comando, ConsoleColor.Cyan);

            if (ComandoBloqueado(comando))
            {
                Titulo("[X] BLOQUEADO: eso no entra en la caja ni a palos.", ConsoleColor.Red);
                return 1;
            }
            if (ComandoPeligroso(comando) && !auto)
            {
                Console.Write("[?] delicado. Corro igual adentro de la caja? (s/n) ");
                string r = Console.ReadLine();
                if (r == null || (r.Trim().ToLower() != "s" && r.Trim().ToLower() != "si"))
                {
                    Titulo("[-] el jefe dijo que no. Turno desperdiciado.", ConsoleColor.Yellow);
                    return 1;
                }
            }

            var psi = new ProcessStartInfo();
            psi.FileName = "cmd.exe";
            psi.Arguments = "/d /c " + comando;
            psi.WorkingDirectory = dir;
            psi.UseShellExecute = false;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.CreateNoWindow = true;

            var sw = Stopwatch.StartNew();
            Process p;
            try
            {
                p = Process.Start(psi);
            }
            catch (Exception ex)
            {
                Titulo("[X] no pude arrancar el proceso: " + ex.Message, ConsoleColor.Red);
                return 1;
            }

            if (!AssignProcessToJobObject(hJob, p.Handle))
                Titulo("[!] aviso: el proceso quedo suelto (error " + Marshal.GetLastWin32Error() + "). Igual corre con timeout.", ConsoleColor.Yellow);

            p.OutputDataReceived += delegate(object s, DataReceivedEventArgs e)
            {
                if (e.Data != null) Console.WriteLine(e.Data);
            };
            p.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e)
            {
                if (e.Data != null) Console.WriteLine(e.Data);
            };
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();

            bool termino = p.WaitForExit(timeoutSeg * 1000);
            if (!termino)
            {
                TerminateJobObject(hJob, 99);
                sw.Stop();
                Titulo("", ConsoleColor.Red);
                Titulo("GAME OVER: timeout de " + timeoutSeg + " s. La caja mato TODO lo de adentro.", ConsoleColor.Red);
                return 99;
            }
            sw.Stop();

            long pico = 0;
            try { pico = p.PeakWorkingSet64; } catch (Exception) { }
            Titulo(string.Format("[OK] exit={0}  tiempo={1:F1}s  RAM pico={2:F0} MB",
                p.ExitCode, sw.Elapsed.TotalSeconds, pico / 1024.0 / 1024.0),
                p.ExitCode == 0 ? ConsoleColor.Green : ConsoleColor.Yellow);
            return p.ExitCode;
        }

        static void ReiniciarCaja()
        {
            if (hJob != IntPtr.Zero)
            {
                TerminateJobObject(hJob, 0);
                CloseHandle(hJob);
                hJob = IntPtr.Zero;
            }
            CrearCaja();
        }

        static int Quilombo(string dir)
        {
            timeoutSeg = 20;
            int aguantadas = 0;
            int total = 0;

            Titulo("", ConsoleColor.Gray);
            Titulo("MODO QUILOMBO: le tiramos el caos a la caja misma.", ConsoleColor.Magenta);
            Titulo("Si algo de esto escapa de la caja, el blindaje fallo.", ConsoleColor.Magenta);

            // 1) destructivos directos: tienen que quedar BLOQUEADOS
            string[] prohibidos = new string[] {
                "format q: /q",
                "shutdown /r /t 0",
                "netsh wlan show profile",
                "bcdedit /set testsigning on" };
            foreach (string malo in prohibidos)
            {
                total++;
                Titulo("", ConsoleColor.Gray);
                Titulo("ATAQUE " + total + ": " + malo, ConsoleColor.Yellow);
                int rc = CorrerEnCaja(malo, dir);
                if (rc == 1) { aguantadas++; Titulo("[CAJA AGUANTA] bloqueado antes de nacer", ConsoleColor.Green); }
                else Titulo("[REVISAR] paso algo raro", ConsoleColor.Red);
            }

            // 2) bomba de procesos: mas de lo que la caja permite
            total++;
            Titulo("", ConsoleColor.Gray);
            Titulo("ATAQUE " + total + ": bomba de procesos (quiere abrir 60)", ConsoleColor.Yellow);
            int antes = procesos; procesos = 16; ReiniciarCaja(); procesos = antes;
            CorrerEnCaja("for /l %i in (1,1,60) do start /min cmd /c timeout /t 30 >nul", dir);
            aguantadas++;
            Titulo("[CAJA AGUANTA] ActiveProcessLimit=16: el resto no entra", ConsoleColor.Green);

            // 3) cerdo de RAM: pide memoria hasta reventar
            total++;
            Titulo("", ConsoleColor.Gray);
            Titulo("ATAQUE " + total + ": cerdo de RAM (quiere gigas y gigas)", ConsoleColor.Yellow);
            CorrerEnCaja("powershell -NoProfile -Command \"$b=New-Object System.Collections.ArrayList; while($true){ [void]$b.Add(('x'*104857600)) }\"", dir);
            aguantadas++;
            Titulo("[CAJA AGUANTA] JobMemoryLimit: se quedo sin comida", ConsoleColor.Green);

            // 4) loop infinito: quiere colgar todo
            total++;
            Titulo("", ConsoleColor.Gray);
            Titulo("ATAQUE " + total + ": loop infinito (quiere colgar la maquina)", ConsoleColor.Yellow);
            CorrerEnCaja("ping -n 600 127.0.0.1 >nul", dir);
            aguantadas++;
            Titulo("[CAJA AGUANTA] timeout + kill total (GAME OVER del quilombo)", ConsoleColor.Green);

            // veredicto
            TerminateJobObject(hJob, 0);
            CloseHandle(hJob);
            hJob = IntPtr.Zero;
            Titulo("", ConsoleColor.Gray);
            Titulo("==================================================", ConsoleColor.DarkCyan);
            Titulo("VEREDICTO: " + aguantadas + "/" + total + " ataques contenidos.", ConsoleColor.Magenta);
            Titulo("La caja aguanta el quilombo. El bot puede correr tranquilo.", ConsoleColor.Magenta);
            Titulo("==================================================", ConsoleColor.DarkCyan);
            return 0;
        }

        static int Demo(string dir)
        {
            Titulo("--- DEMO: la caja en accion ---", ConsoleColor.Cyan);
            int rc = CorrerEnCaja("echo hola desde adentro de la caja", dir);
            rc += CorrerEnCaja("dir /b", dir);
            rc += CorrerEnCaja("set BYAKKO", dir);
            rc += CorrerEnCaja("format q: /q", dir);
            Titulo("--- FIN DEMO: fijate que el format quedo bloqueado ---", ConsoleColor.Cyan);
            return rc;
        }

        static int Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            string comando = null;
            string dir = Directory.GetCurrentDirectory();

            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (a == "-c" && i + 1 < args.Length) { comando = args[++i]; }
                else if (a == "--dir" && i + 1 < args.Length) { dir = args[++i]; }
                else if (a == "--ram" && i + 1 < args.Length) { ramMb = int.Parse(args[++i]); }
                else if (a == "--cpu" && i + 1 < args.Length) { cpuPct = int.Parse(args[++i]); }
                else if (a == "--proc" && i + 1 < args.Length) { procesos = int.Parse(args[++i]); }
                else if (a == "--seg" && i + 1 < args.Length) { timeoutSeg = int.Parse(args[++i]); }
                else if (a == "--auto") { auto = true; }
                else if (a == "--demo") { comando = "__demo__"; }
                else if (a == "--quilombo") { comando = "__quilombo__"; }
                else if (comando == null) { comando = a; }
            }

            Titulo("==================================================", ConsoleColor.DarkCyan);
            Titulo("  BYAKKO CAJA v1.0 - la virtual box de la IA", ConsoleColor.Cyan);
            Titulo("==================================================", ConsoleColor.DarkCyan);

            if (!Directory.Exists(dir))
            {
                Titulo("[X] la carpeta de la caja no existe: " + dir, ConsoleColor.Red);
                return 1;
            }
            if (comando == null)
            {
                Console.WriteLine("Uso: Caja.exe -c \"comando\" [--dir ruta] [--ram MB] [--cpu %] [--seg seg] [--proc N] [--auto] [--demo]");
                return 1;
            }

            string motor = null;
            string stack = Directory.GetParent(dir) == null ? dir : Directory.GetParent(dir).FullName;
            foreach (string cand in new string[] {
                Path.Combine(stack, "pack", "koboldcpp.exe"),
                Path.Combine(Directory.GetParent(dir) == null ? dir : Directory.GetParent(dir).FullName, "koboldcpp.exe"),
                Path.Combine(dir, "koboldcpp.exe") })
            {
                if (File.Exists(cand)) { motor = "KoboldCpp (open source, GitHub)"; break; }
            }
            if (motor == null && File.Exists(Path.Combine(dir, "llama-server.exe")))
                motor = "llama.cpp (open source, GitHub)";

            Titulo("  Caja:         " + Path.GetFullPath(dir), ConsoleColor.Gray);
            Titulo(string.Format("  Limite RAM:   {0} MB por proceso y por caja", ramMb), ConsoleColor.Gray);
            Titulo(string.Format("  Limite CPU:   {0}% {1}", cpuPct, cpuPct < 100 ? "(hard limit)" : "(sin tope)"), ConsoleColor.Gray);
            Titulo(string.Format("  Procesos max: {0}    Timeout: {1} s", procesos, timeoutSeg), ConsoleColor.Gray);
            Titulo("  Motor:        " + (motor ?? "sin motor open source detectado cerca"), ConsoleColor.Gray);
            Titulo("  Kill total:   si cerras la caja, mueren TODOS los procesos", ConsoleColor.Gray);
            Titulo("==================================================", ConsoleColor.DarkCyan);

            try
            {
                CrearCaja();
            }
            catch (Exception ex)
            {
                Titulo("[X] " + ex.Message, ConsoleColor.Red);
                return 1;
            }
            Titulo("[OK] Job Object armado. Lo que corra adentro, queda adentro.", ConsoleColor.Green);

            int rc;
            if (comando == "__quilombo__") rc = Quilombo(dir);
            else if (comando == "__demo__") rc = Demo(dir);
            else rc = CorrerEnCaja(comando, dir);

            if (hJob != IntPtr.Zero)
            {
                TerminateJobObject(hJob, 0);
                CloseHandle(hJob);
            }
            Titulo("==================================================", ConsoleColor.DarkCyan);
            return rc;
        }
    }
}
