// =====================================================================
// LLMPACK LAUNCHER - el launcher portable del pack, estilo pinokio
// pero sin fallos: una sola ventana, un clic, un poder.
//
// Dos pisos:
//   PODERES   - cada boton abre su propia consola y corre el comando
//               (chat, serve, warden, deportivo, vram, hyperos, ...).
//   SERVICIOS - al estilo de una capa de servicios de sistema: cada
//               servicio arranca, queda VIVO dentro del launcher con
//               su log en el panel, y se apaga con el mismo boton.
//               SERVIDOR (llama-server 8080), WARDEN (bot autonomo)
//               y DINAMO (vramlib --vigilia, logger de la RTX 8 GB).
//   WARLOCK   - el hechicero: invoca y vigila TODOS los servicios de
//               una sola vez. Un clic y el pack completo despierta.
//
// Reglas del pack, sin excepciones:
//   - C# 5 estricto: se compila con el csc.exe de fabrica.
//   - Cero dependencias: solo .NET Framework que ya trae Windows.
//   - Solo loopback, sin secretos, sin telemetria, sin internet.
//   - Si bin\llm.cmd no esta, avisa con claridad y no explota.
// =====================================================================
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace LlmPack
{
    public class LauncherForm : Form
    {
        private const string VERSION = "1.31.4";

        private TextBox registro;
        private Label pie;
        private Dictionary<string, Process> servicios;
        private Dictionary<string, string> ordenes;
        private Dictionary<string, Button> botones;
        private string llmRuta;
        private string raiz;

        public LauncherForm()
        {
            servicios = new Dictionary<string, Process>();
            botones = new Dictionary<string, Button>();
            llmRuta = EncontrarLlm();
            if (llmRuta != null)
            {
                raiz = Path.GetDirectoryName(llmRuta);
            }

            Text = "LLMPACK LAUNCHER " + VERSION;
            Size = new Size(820, 620);
            MinimumSize = new Size(700, 520);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Consolas", 9.0f);
            BackColor = Color.FromArgb(24, 24, 32);

            Label cabecera = new Label();
            cabecera.Text = "LLMPACK LAUNCHER - un clic, un poder (loopback, cero dependencias)";
            cabecera.ForeColor = Color.FromArgb(232, 200, 114);
            cabecera.Dock = DockStyle.Top;
            cabecera.Height = 26;
            cabecera.TextAlign = ContentAlignment.MiddleLeft;
            cabecera.Padding = new Padding(10, 5, 0, 0);
            Controls.Add(cabecera);

            GroupBox poderes = new GroupBox();
            poderes.Text = " PODERES (cada uno abre su propia consola) ";
            poderes.ForeColor = Color.FromArgb(230, 230, 240);
            poderes.Height = 132;
            poderes.Dock = DockStyle.Top;
            poderes.Padding = new Padding(8);

            FlowLayoutPanel fp = new FlowLayoutPanel();
            fp.Dock = DockStyle.Fill;
            fp.AutoScroll = true;
            fp.BackColor = Color.FromArgb(24, 24, 32);
            string[][] lista = Poderes();
            for (int i = 0; i < lista.Length; i++)
            {
                string titulo = lista[i][0];
                string args = lista[i][1];
                Button b = BotonPlano(titulo);
                b.Click += delegate { LanzarPoder(titulo, args); };
                fp.Controls.Add(b);
            }
            poderes.Controls.Add(fp);

            GroupBox serviciosBox = new GroupBox();
            serviciosBox.Text = " SERVICIOS (vivos aca, con log y STOP) - WARLOCK los invoca a todos ";
            serviciosBox.ForeColor = Color.FromArgb(230, 230, 240);
            serviciosBox.Height = 96;
            serviciosBox.Dock = DockStyle.Top;

            FlowLayoutPanel fs = new FlowLayoutPanel();
            fs.Dock = DockStyle.Fill;
            fs.BackColor = Color.FromArgb(24, 24, 32);

            Button warlock = BotonPlano("WARLOCK: invocar todos");
            warlock.Width = 180;
            warlock.BackColor = Color.FromArgb(60, 34, 84);
            warlock.ForeColor = Color.FromArgb(232, 200, 114);
            warlock.Click += delegate { Warlock(); };
            fs.Controls.Add(warlock);

            string[][] svcs = Servicios();
            for (int i = 0; i < svcs.Length; i++)
            {
                string nombre = svcs[i][0];
                string args = svcs[i][1];
                Button b = BotonPlano(nombre + ": ARRANCAR");
                b.Width = 170;
                b.Click += delegate { AlternarServicio(nombre, args); };
                botones[nombre] = b;
                fs.Controls.Add(b);
            }
            serviciosBox.Controls.Add(fs);

            registro = new TextBox();
            registro.Multiline = true;
            registro.ReadOnly = true;
            registro.ScrollBars = ScrollBars.Vertical;
            registro.WordWrap = false;
            registro.DetectUrls = false;
            registro.ShortcutsEnabled = true;
            registro.BackColor = Color.FromArgb(14, 14, 20);
            registro.ForeColor = Color.FromArgb(200, 220, 200);
            registro.Font = new Font("Consolas", 8.5f);
            registro.Dock = DockStyle.Fill;

            pie = new Label();
            pie.Dock = DockStyle.Bottom;
            pie.Height = 24;
            pie.TextAlign = ContentAlignment.MiddleLeft;
            pie.Padding = new Padding(10, 4, 0, 0);
            pie.ForeColor = Color.FromArgb(140, 200, 140);
            pie.Text = EstadoPie();

            Controls.Add(registro);
            Controls.Add(pie);
            Controls.Add(serviciosBox);
            Controls.Add(poderes);

            Anotar("LLMPack Launcher " + VERSION + " listo.");
            if (llmRuta == null)
            {
                Anotar("AVISO: no encuentro bin\\llm.cmd cerca del exe.");
                Anotar("Dejame el Launcher.exe en la carpeta del pack (o en launcher-cs\\) y listo.");
            }
            else
            {
                Anotar("Motor hallado: " + llmRuta);
            }
            FormClosing += new FormClosingEventHandler(AlCerrar);
        }

        private Button BotonPlano(string texto)
        {
            Button b = new Button();
            b.Text = texto;
            b.Width = 150;
            b.Height = 28;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderColor = Color.FromArgb(70, 70, 96);
            b.BackColor = Color.FromArgb(40, 40, 56);
            b.ForeColor = Color.FromArgb(230, 230, 240);
            b.TextAlign = ContentAlignment.MiddleLeft;
            b.Padding = new Padding(6, 0, 0, 0);
            return b;
        }

        private string[][] Poderes()
        {
            string[][] lista = new string[][]
            {
                new string[] { "CHAT con memoria", "--mem" },
                new string[] { "CHAT turbo", "--mem --turbo" },
                new string[] { "MODELS", "models" },
                new string[] { "PULL modelo", "pull" },
                new string[] { "SERVIDOR 8080", "serve" },
                new string[] { "KOBOLD 5001", "run kobold" },
                new string[] { "WARDEN", "warden" },
                new string[] { "MOTOR DEPORTIVO", "deportivo" },
                new string[] { "CONSOLA VRAM", "vram" },
                new string[] { "HYPER OS", "hyperos" },
                new string[] { "CONSEJO 9 voces", "consejo" },
                new string[] { "PODERES FANDOM", "poderes" },
                new string[] { "ESTUDIO IMAGEN", "imagen" },
                new string[] { "ESTUDIO VIDEO", "video" },
                new string[] { "MEMORIA EIDETICA", "estudio" },
                new string[] { "ORACULO STAFF", "oraculo" },
                new string[] { "DATA MASTER", "master" },
                new string[] { "FORMATO .NIN", "nin" },
                new string[] { "AI: desguace", "ai" },
                new string[] { "RED 5D", "red5d" },
                new string[] { "DOCTOR", "doctor" },
                new string[] { "CPU TOTAL", "cpu" },
            };
            return lista;
        }

        private string[][] Servicios()
        {
            string[][] lista = new string[][]
            {
                new string[] { "SERVIDOR", "serve" },
                new string[] { "WARDEN", "warden" },
                new string[] { "DINAMO", "#dinamo" },
            };
            return lista;
        }

        private void LanzarPoder(string titulo, string args)
        {
            if (llmRuta == null)
            {
                MessageBox.Show("No encuentro bin\\llm.cmd cerca del exe. " +
                    "Dejame el Launcher.exe dentro de la carpeta del pack.",
                    "LLMPack", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = "cmd.exe";
                psi.Arguments = "/c title LLMPack - " + titulo + " && chcp 65001 >nul && \"" +
                    llmRuta + "\" " + args + " & pause";
                psi.UseShellExecute = false;
                psi.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";
                Process.Start(psi);
                Anotar("[poder] " + titulo + " lanzado en su propia consola.");
            }
            catch (Exception ex)
            {
                Anotar("[poder] fallo al lanzar " + titulo + ": " + ex.Message);
            }
        }

        private void Warlock()
        {
            Anotar("[warlock] El hechicero abre el circulo: invoca todos los servicios...");
            string[][] svcs = Servicios();
            int vivos = 0;
            for (int i = 0; i < svcs.Length; i++)
            {
                string nombre = svcs[i][0];
                if (EstaVivo(nombre))
                {
                    Anotar("[warlock] " + nombre + " ya estaba vivo; lo respeta.");
                }
                else
                {
                    EncenderServicio(nombre, svcs[i][1]);
                    vivos = vivos + 1;
                }
            }
            Anotar("[warlock] Circulo cerrado: " + vivos + " servicio(s) nuevos, " +
                CantidadVivos() + " vivos en total.");
            pie.Text = EstadoPie();
        }

        private void AlternarServicio(string nombre, string args)
        {
            if (EstaVivo(nombre))
            {
                ApagarServicio(nombre);
            }
            else
            {
                EncenderServicio(nombre, args);
            }
            pie.Text = EstadoPie();
        }

        private bool EstaVivo(string nombre)
        {
            Process p;
            if (servicios.TryGetValue(nombre, out p))
            {
                return p != null && !p.HasExited;
            }
            return false;
        }

        private int CantidadVivos()
        {
            int n = 0;
            string[] claves = new string[servicios.Keys.Count];
            servicios.Keys.CopyTo(claves, 0);
            for (int i = 0; i < claves.Length; i++)
            {
                if (EstaVivo(claves[i])) { n = n + 1; }
            }
            return n;
        }

        private string ListaVivos()
        {
            StringBuilder sb = new StringBuilder();
            string[] claves = new string[servicios.Keys.Count];
            servicios.Keys.CopyTo(claves, 0);
            for (int i = 0; i < claves.Length; i++)
            {
                if (EstaVivo(claves[i]))
                {
                    if (sb.Length > 0) { sb.Append(", "); }
                    sb.Append(claves[i]);
                }
            }
            return sb.ToString();
        }

        private string EstadoPie()
        {
            int n = CantidadVivos();
            if (n == 0)
            {
                return "Servicios: ninguno vivo (WARLOCK los invoca a todos)";
            }
            return "Servicios vivos (" + n.ToString() + "): " + ListaVivos();
        }

        private void EncenderServicio(string nombre, string args)
        {
            if (llmRuta == null)
            {
                Anotar("[" + nombre + "] sin bin\\llm.cmd no hay servicio: revisa la carpeta.");
                return;
            }
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = "cmd.exe";
                psi.Arguments = "/c chcp 65001 >nul && \"" + llmRuta + "\" " + args;
                if (args == "#dinamo")
                {
                    psi.Arguments = "/c chcp 65001 >nul && python \"" +
                        Path.Combine(raiz, "bin", "vramlib.py") + "\" --vigilia 10";
                }
                psi.WorkingDirectory = raiz;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.StandardOutputEncoding = new UTF8Encoding(false);
                psi.StandardErrorEncoding = new UTF8Encoding(false);
                psi.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";

                Process p = new Process();
                p.StartInfo = psi;
                p.EnableRaisingEvents = true;
                string etiqueta = nombre;
                p.OutputDataReceived += delegate(object s, DataReceivedEventArgs e)
                {
                    if (e.Data != null) { Anotar("[" + etiqueta + "] " + e.Data); }
                };
                p.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e)
                {
                    if (e.Data != null) { Anotar("[" + etiqueta + "][err] " + e.Data); }
                };
                p.Exited += delegate(object s, EventArgs e)
                {
                    BotonServicio(etiqueta, false);
                    Anotar("[" + etiqueta + "] servicio apagado.");
                    try { pie.BeginInvoke((MethodInvoker)delegate { pie.Text = EstadoPie(); }); }
                    catch (ObjectDisposedException) { }
                    catch (InvalidOperationException) { }
                };
                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                servicios[nombre] = p;
                BotonServicio(nombre, true);
                Anotar("[" + nombre + "] servicio VIVO (clic de nuevo para pararlo).");
            }
            catch (Exception ex)
            {
                Anotar("[" + nombre + "] fallo al arrancar: " + ex.Message);
            }
        }

        private void ApagarServicio(string nombre)
        {
            Process p;
            if (!servicios.TryGetValue(nombre, out p) || p == null)
            {
                return;
            }
            try
            {
                if (!p.HasExited)
                {
                    Process.Start(new ProcessStartInfo("taskkill",
                        "/T /F /PID " + p.Id.ToString())
                    {
                        CreateNoWindow = true,
                        UseShellExecute = false
                    });
                }
            }
            catch (Exception ex)
            {
                Anotar("[" + nombre + "] fallo al parar: " + ex.Message);
            }
            servicios.Remove(nombre);
            BotonServicio(nombre, false);
            Anotar("[" + nombre + "] STOP enviado.");
        }

        private void BotonServicio(string nombre, bool vivo)
        {
            Button b;
            if (!botones.TryGetValue(nombre, out b) || b == null)
            {
                return;
            }
            try
            {
                b.BeginInvoke((MethodInvoker)delegate
                {
                    if (vivo)
                    {
                        b.Text = nombre + ": VIVO (STOP)";
                        b.BackColor = Color.FromArgb(34, 70, 40);
                    }
                    else
                    {
                        b.Text = nombre + ": ARRANCAR";
                        b.BackColor = Color.FromArgb(40, 40, 56);
                    }
                });
            }
            catch (ObjectDisposedException) { }
            catch (InvalidOperationException) { }
        }

        private void Anotar(string linea)
        {
            if (registro == null || registro.IsDisposed)
            {
                return;
            }
            try
            {
                registro.BeginInvoke((MethodInvoker)delegate
                {
                    if (registro.TextLength > 200000)
                    {
                        registro.Clear();
                    }
                    registro.AppendText("[" + DateTime.Now.ToString("HH:mm:ss") + "] "
                        + linea + Environment.NewLine);
                });
            }
            catch (ObjectDisposedException) { }
            catch (InvalidOperationException) { }
        }

        private string EncontrarLlm()
        {
            try
            {
                string dir = AppDomain.CurrentDomain.BaseDirectory;
                for (int i = 0; i < 6; i++)
                {
                    string candidato = Path.Combine(dir, "bin", "llm.cmd");
                    if (File.Exists(candidato))
                    {
                        return candidato;
                    }
                    DirectoryInfo padre = Directory.GetParent(dir);
                    if (padre == null) { break; }
                    dir = padre.FullName;
                }
            }
            catch (Exception)
            {
                return null;
            }
            return null;
        }

        private void AlCerrar(object sender, FormClosingEventArgs e)
        {
            string[] claves = new string[servicios.Keys.Count];
            servicios.Keys.CopyTo(claves, 0);
            for (int i = 0; i < claves.Length; i++)
            {
                Process p;
                if (servicios.TryGetValue(claves[i], out p) && p != null && !p.HasExited)
                {
                    try
                    {
                        Process.Start(new ProcessStartInfo("taskkill",
                            "/T /F /PID " + p.Id.ToString())
                        {
                            CreateNoWindow = true,
                            UseShellExecute = false
                        });
                    }
                    catch (Exception) { }
                }
            }
        }
    }

    internal static class Programa
    {
        [STAThread]
        private static void Main()
        {
            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new LauncherForm());
            }
            catch (Exception ex)
            {
                MessageBox.Show("Fallo del launcher: " + ex.Message,
                    "LLMPack", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
