using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Security.AccessControl;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text;
using System.Threading;

[assembly: AssemblyTitle("NTP-Horas: hora certa no Windows")]
[assembly: AssemblyProduct("NTP-Horas (gratuito e de código aberto)")]
[assembly: AssemblyDescription("Mantém a hora do Windows certa. Código aberto em github.com/aryribeiro/NTP-horas")]
[assembly: AssemblyCompany("Ary Ribeiro")]
[assembly: AssemblyCopyright("© 2026 Ary Ribeiro | github.com/aryribeiro | linkedin.com/in/aryribeiro | credly.com/users/aryribeiro")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
[assembly: AssemblyVersion("1.0.2.0")]
[assembly: AssemblyFileVersion("1.0.2.0")]

namespace NtpHoras
{
    public sealed class Servico : ServiceBase
    {
        public const string Nome = "NTP-Horas";
        static readonly TimeSpan Intervalo = TimeSpan.FromMinutes(30);
        static readonly int[] Espera = { 5, 10, 20, 40, 60, 120, 300 }; // segundos entre tentativas enquanto falha
        readonly ManualResetEvent fim = new ManualResetEvent(false);
        readonly AutoResetEvent ja = new AutoResetEvent(false);
        Thread trabalho;

        public Servico()
        {
            ServiceName = Nome;
            CanHandlePowerEvent = true;
            CanShutdown = true;
        }

        protected override void OnStart(string[] args)
        {
            NetworkChange.NetworkAddressChanged += RedeMudou;
            trabalho = new Thread(Trabalhar) { IsBackground = true };
            trabalho.Start();
        }

        protected override void OnStop()
        {
            NetworkChange.NetworkAddressChanged -= RedeMudou;
            fim.Set();
            trabalho.Join(15000);
        }

        protected override void OnShutdown() { OnStop(); }

        // Ligar com "inicialização rápida" é, para o serviço, acordar da hibernação.
        protected override bool OnPowerEvent(PowerBroadcastStatus s)
        {
            if (s == PowerBroadcastStatus.ResumeAutomatic || s == PowerBroadcastStatus.ResumeSuspend) ja.Set();
            return true;
        }

        void RedeMudou(object o, EventArgs e) { ja.Set(); }

        void Trabalhar()
        {
            Registro.Gravar("Serviço iniciado.");
            var acertador = new Acertador(Registro.Gravar);
            int falhas = 0;
            while (true)
            {
                bool certa = false;
                try { certa = acertador.Rodada(); }
                catch (Exception e) { Registro.Gravar("Erro: " + e.Message); }
                falhas = certa ? 0 : falhas + 1;
                TimeSpan pausa = certa ? Intervalo : TimeSpan.FromSeconds(Espera[Math.Min(falhas, Espera.Length) - 1]);
                int quem = WaitHandle.WaitAny(new WaitHandle[] { fim, ja }, pausa);
                if (quem == 0) break;
                // Rede ou energia mudou: um respiro para a conexão firmar, juntando avisos repetidos.
                if (quem == 1)
                {
                    if (fim.WaitOne(5000)) break;
                    ja.Reset();
                }
            }
            Registro.Gravar("Serviço parado.");
        }
    }

    public static class Programa
    {
        static readonly string Destino = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "NTP-Horas");
        static readonly string Instalado = Path.Combine(Destino, "NTP-Horas.exe");
        const string Codigo = "https://github.com/aryribeiro/NTP-horas";
        const string LinkedIn = "https://www.linkedin.com/in/aryribeiro";
        const string Credly = "https://www.credly.com/users/aryribeiro";

        public static int Main(string[] args)
        {
            if (!Environment.UserInteractive) { ServiceBase.Run(new Servico()); return 0; }
            Console.OutputEncoding = Encoding.UTF8;
            Console.Title = "NTP-Horas";
            string pedido = args.Length > 0 ? args[0].TrimStart('/', '-').ToLowerInvariant() : "";
            bool pausar = args.Length == 0 || args.Contains("/pausar");
            int saida;
            try { saida = Atender(pedido == "pausar" ? "" : pedido); }
            catch (Exception e) { Console.WriteLine("\nNão deu certo: " + e.Message); saida = 1; }
            if (pausar && saida != 99)
            {
                Console.WriteLine("\nPressione Enter para fechar.");
                Console.ReadLine();
            }
            return saida == 99 ? 0 : saida;
        }

        static int Atender(string pedido)
        {
            switch (pedido)
            {
                case "": return Menu();
                case "medir": return Medir();
                case "medir-reserva": return MedirReserva();
                case "estado": return Estado();
                case "instalar": return ComoAdministrador(pedido, Instalar);
                case "desinstalar": return ComoAdministrador(pedido, Desinstalar);
                case "testar-porta": return ComoAdministrador(pedido, TestarPorta);
                default:
                    Console.WriteLine("Use: /instalar  /desinstalar  /estado  /medir  /testar-porta");
                    return 2;
            }
        }

        static int Menu()
        {
            Console.WriteLine("NTP-Horas: mantém a hora deste computador sempre certa.\n");
            bool instalado = Achar() != null;
            if (instalado) Estado(); else Apresentar();
            Autor();
            Console.WriteLine(instalado
                ? "\n1 = Reinstalar ou atualizar\n2 = Desinstalar"
                : "\n1 = Instalar");
            Console.WriteLine("3 = Ver o código   4 = LinkedIn   5 = Certificações\nEnter = Sair");
            while (true)
            {
                switch ((Console.ReadLine() ?? "").Trim())
                {
                    case "1": return Atender("instalar");
                    case "2": if (instalado) return Atender("desinstalar"); break;
                    case "3": Abrir(Codigo); break;
                    case "4": Abrir(LinkedIn); break;
                    case "5": Abrir(Credly); break;
                    case "": return 99;
                }
            }
        }

        /// <summary>Diz o que vai acontecer antes de o Windows pedir permissão.</summary>
        static void Apresentar()
        {
            Console.WriteLine("O que ele faz: instala um serviço que confere a hora na internet e acerta o relógio.");
            Console.WriteLine("O que ele não faz: não coleta dados, não mostra anúncios e não recebe conexões de fora.");
            Console.WriteLine("Onde fica: " + Destino);
            Console.WriteLine("Para remover: abra este programa de novo e escolha Desinstalar.");
            Console.WriteLine("Ao instalar, o Windows vai pedir a sua permissão.");
        }

        static void Autor()
        {
            Console.WriteLine("\nCriado por Ary Ribeiro. Gratuito e de código aberto.");
            Console.WriteLine("  Código:        " + Codigo);
            Console.WriteLine("  LinkedIn:      " + LinkedIn);
            Console.WriteLine("  Certificações: " + Credly);
        }

        static void Abrir(string endereco)
        {
            // Como administrador, o navegador abriria com poderes demais.
            if (Administrador()) { Console.WriteLine("Copie o endereço para o navegador: " + endereco); return; }
            try { Process.Start(new ProcessStartInfo(endereco) { UseShellExecute = true }); }
            catch (Win32Exception) { Console.WriteLine("Copie o endereço para o navegador: " + endereco); }
        }

        static bool Administrador()
        {
            return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
        }

        static ServiceController Achar()
        {
            return ServiceController.GetServices().FirstOrDefault(s => s.ServiceName == Servico.Nome);
        }

        static int ComoAdministrador(string pedido, Func<int> acao)
        {
            if (Administrador()) return acao();
            Console.WriteLine("O Windows vai pedir a sua permissão.");
            var p = new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, "/" + pedido + " /pausar") { Verb = "runas", UseShellExecute = true };
            try { Process.Start(p).WaitForExit(); }
            catch (Win32Exception e)
            {
                if (e.NativeErrorCode != 1223) throw;
                Console.WriteLine("Permissão não concedida. Nada foi mudado.");
                return 1;
            }
            return 99;
        }

        static int Instalar()
        {
            string origem = Assembly.GetExecutingAssembly().Location;
            ServiceController s = Achar();
            if (s != null) Parar(s);
            Directory.CreateDirectory(Destino);
            if (!string.Equals(origem, Instalado, StringComparison.OrdinalIgnoreCase)) File.Copy(origem, Instalado, true);
            PrepararRegistro();
            // Conta LocalService: só o necessário para acertar a hora, sem poderes de administrador.
            string dados = "binPath= \"\\\"" + Instalado + "\\\"\" start= auto obj= \"NT AUTHORITY\\LocalService\"";
            Sc((s == null ? "create " : "config ") + Servico.Nome + " " + dados + " DisplayName= \"NTP-Horas (hora certa)\"");
            Sc("description " + Servico.Nome + " \"Mantém a hora do Windows certa, consultando servidores públicos de hora.\"");
            Sc("failure " + Servico.Nome + " reset= 86400 actions= restart/60000/restart/60000/restart/300000");
            Sc("failureflag " + Servico.Nome + " 1");
            Console.WriteLine("Acertando a hora agora...");
            using (var c = new ServiceController(Servico.Nome))
            {
                c.Start();
                c.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(30));
            }
            Thread.Sleep(9000); // tempo de a primeira rodada do serviço terminar
            Estado();
            Console.WriteLine("\nPronto. Ele liga sozinho com o Windows; não precisa abrir de novo.");
            Autor();
            return 0;
        }

        static int Desinstalar()
        {
            ServiceController s = Achar();
            if (s == null) { Console.WriteLine("O NTP-Horas não está instalado."); return 0; }
            Parar(s);
            Sc("delete " + Servico.Nome);
            if (File.Exists(Instalado))
            {
                if (string.Equals(Assembly.GetExecutingAssembly().Location, Instalado, StringComparison.OrdinalIgnoreCase))
                    Console.WriteLine("Você pode apagar a pasta " + Destino + ".");
                else File.Delete(Instalado);
            }
            Console.WriteLine("Desinstalado. O histórico ficou em " + Registro.Pasta + ".");
            return 0;
        }

        static void Parar(ServiceController s)
        {
            if (s.Status != ServiceControllerStatus.Stopped)
            {
                s.Stop();
                s.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(30));
            }
            Thread.Sleep(1000); // o Windows solta o arquivo um instante depois
        }

        /// <summary>Só administradores e o serviço escrevem; os outros leem.</summary>
        static void PrepararRegistro()
        {
            // A pasta-mãe é só de administradores. Se já existe, não refaz: seguir um atalho aqui daria permissão no lugar errado.
            if (Directory.Exists(Registro.Pasta)) return;
            var regras = new DirectorySecurity();
            regras.SetAccessRuleProtection(true, false);
            Action<WellKnownSidType, FileSystemRights> dar = (quem, o) => regras.AddAccessRule(new FileSystemAccessRule(
                new SecurityIdentifier(quem, null), o, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                PropagationFlags.None, AccessControlType.Allow));
            dar(WellKnownSidType.BuiltinAdministratorsSid, FileSystemRights.FullControl);
            dar(WellKnownSidType.LocalSystemSid, FileSystemRights.FullControl);
            dar(WellKnownSidType.LocalServiceSid, FileSystemRights.Modify);
            dar(WellKnownSidType.BuiltinUsersSid, FileSystemRights.ReadAndExecute);
            Directory.CreateDirectory(Registro.Pasta, regras); // nasce já com as permissões
        }

        static string Rodar(string programa, string argumentos, bool exigir)
        {
            var i = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, programa), argumentos)
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
            using (var p = Process.Start(i))
            {
                string texto = p.StandardOutput.ReadToEnd();
                p.WaitForExit();
                if (exigir && p.ExitCode != 0) throw new Exception(programa + " falhou (" + p.ExitCode + "): " + texto.Trim());
                return texto;
            }
        }

        static void Sc(string argumentos) { Rodar("sc.exe", argumentos, true); }

        static int Medir()
        {
            var medidas = Rede.PerguntarNtp(0, a => Console.WriteLine("  " + a));
            foreach (Medida m in medidas) Console.WriteLine("  {0,-22} {1}", m.Servidor, Acertador.Segundos(m.Diferenca));
            TimeSpan? acordo = Regras.Acordo(medidas, Regras.Concordancia);
            if (!acordo.HasValue)
            {
                Console.WriteLine("Servidores de hora sem acordo; usando sites seguros.");
                return MedirReserva();
            }
            return Mostrar(acordo, Regras.Tolerancia);
        }

        static int MedirReserva()
        {
            var medidas = Rede.PerguntarHttps(TimeSpan.Zero, a => Console.WriteLine("  " + a));
            foreach (Medida m in medidas) Console.WriteLine("  {0,-28} {1}", m.Servidor, Acertador.Segundos(m.Diferenca));
            return Mostrar(Regras.Acordo(medidas, Regras.ConcordanciaHttps), Regras.ToleranciaHttps);
        }

        static int Mostrar(TimeSpan? acordo, TimeSpan tolerancia)
        {
            if (!acordo.HasValue) { Console.WriteLine("Não consegui a hora certa agora. Confira a internet."); return 1; }
            TimeSpan d = acordo.Value;
            Console.WriteLine(d.Duration() <= tolerancia + TimeSpan.FromMilliseconds(70)
                ? "Relógio CERTO (diferença de " + Acertador.Segundos(d) + ")."
                : "Relógio " + (d > TimeSpan.Zero ? "ATRASADO" : "ADIANTADO") + " em " + Acertador.Segundos(d.Duration()).TrimStart('+') + ".");
            return 0;
        }

        static int Estado()
        {
            ServiceController s = Achar();
            Console.WriteLine("Serviço: " + (s == null ? "não instalado" : s.Status == ServiceControllerStatus.Running ? "funcionando" : "PARADO"));
            Medir();
            if (File.Exists(Registro.Arquivo))
            {
                Console.WriteLine("\nÚltimos registros:");
                using (var f = new FileStream(Registro.Arquivo, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var l = new StreamReader(f, Encoding.UTF8))
                {
                    string[] linhas = l.ReadToEnd().Split(new[] { Environment.NewLine }, StringSplitOptions.RemoveEmptyEntries);
                    foreach (string linha in linhas.Skip(Math.Max(0, linhas.Length - 5))) Console.WriteLine("  " + linha);
                }
            }
            return 0;
        }

        /// <summary>Prova se a porta 123, a única que o serviço do Windows usa para perguntar, está barrada.</summary>
        static int TestarPorta()
        {
            using (var w = new ServiceController("w32time"))
            {
                bool estava = w.Status == ServiceControllerStatus.Running;
                try
                {
                    if (estava) Parar(w);
                    foreach (int porta in new[] { 0, 123, 0, 123 })
                    {
                        int n = Rede.PerguntarUmPorVez(porta, a => Console.WriteLine("  " + a)).Count;
                        string linha = "Saindo pela porta " + (porta == 0 ? "livre" : "123") + ": " + n + " de 5 responderam.";
                        Console.WriteLine(linha);
                    }
                }
                finally
                {
                    if (estava) { w.Refresh(); w.Start(); }
                }
            }
            return 0;
        }
    }
}
