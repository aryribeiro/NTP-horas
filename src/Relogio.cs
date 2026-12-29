using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading.Tasks;

namespace NtpHoras
{
    /// <summary>Relógio do Windows: ler com precisão e acertar.</summary>
    public static class Relogio
    {
        [StructLayout(LayoutKind.Sequential)]
        struct SystemTime { public ushort Ano, Mes, DiaSemana, Dia, Hora, Minuto, Segundo, Milis; }
        [StructLayout(LayoutKind.Sequential)]
        struct Luid { public uint Baixo; public int Alto; }
        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        struct Privilegios { public uint Quantos; public Luid Id; public uint Atributos; }

        [DllImport("kernel32.dll")] static extern void GetSystemTimePreciseAsFileTime(out long hora);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool SetSystemTime(ref SystemTime hora);
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool OpenProcessToken(IntPtr p, uint acesso, out IntPtr token);
        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool LookupPrivilegeValue(string maquina, string nome, out Luid id);
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool AdjustTokenPrivileges(IntPtr token, bool desligarTudo, ref Privilegios novo, int tam, IntPtr antes, IntPtr tamAntes);

        public static DateTime Agora()
        {
            long t;
            GetSystemTimePreciseAsFileTime(out t);
            return DateTime.FromFileTimeUtc(t);
        }

        public static void Somar(TimeSpan diferenca)
        {
            LigarPrivilegio();
            // SetSystemTime só aceita milissegundos inteiros: arredonda em vez de cortar.
            DateTime d = (Agora() + diferenca).AddTicks(TimeSpan.TicksPerMillisecond / 2);
            var s = new SystemTime
            {
                Ano = (ushort)d.Year, Mes = (ushort)d.Month, Dia = (ushort)d.Day, Hora = (ushort)d.Hour,
                Minuto = (ushort)d.Minute, Segundo = (ushort)d.Second, Milis = (ushort)d.Millisecond
            };
            if (!SetSystemTime(ref s)) throw new Win32Exception();
        }

        static void LigarPrivilegio()
        {
            IntPtr token;
            if (!OpenProcessToken(GetCurrentProcess(), 0x28, out token)) throw new Win32Exception();
            try
            {
                var p = new Privilegios { Quantos = 1, Atributos = 2 };
                if (!LookupPrivilegeValue(null, "SeSystemtimePrivilege", out p.Id)) throw new Win32Exception();
                bool ok = AdjustTokenPrivileges(token, false, ref p, 0, IntPtr.Zero, IntPtr.Zero);
                int erro = Marshal.GetLastWin32Error(); // 1300: a chamada "funciona", mas a conta não tem o direito
                if (!ok || erro != 0) throw new Win32Exception(erro);
            }
            finally { CloseHandle(token); }
        }
    }

    /// <summary>Pergunta a hora pela rede. Não abre porta de entrada: só faz perguntas.</summary>
    public static class Rede
    {
        // Servidores públicos e gratuitos, de quatro operadores independentes.
        static readonly string[][] Ntp =
        {
            new[] { "a.st1.ntp.br", "NTP.br" }, new[] { "c.st1.ntp.br", "NTP.br" },
            new[] { "time.cloudflare.com", "Cloudflare" },
            new[] { "time.google.com", "Google" },
            new[] { "time.windows.com", "Microsoft" }
        };
        static readonly string[][] Https =
        {
            new[] { "https://www.cloudflare.com/", "Cloudflare" },
            new[] { "https://www.google.com/", "Google" },
            new[] { "https://www.microsoft.com/", "Microsoft" }
        };

        public static List<Medida> PerguntarNtp(int portaDeSaida, Action<string> aviso)
        {
            return Todos(Ntp, s => UmNtp(s[0], s[1], portaDeSaida), aviso);
        }

        public static List<Medida> PerguntarHttps(TimeSpan suposta, Action<string> aviso)
        {
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)12288; // TLS 1.3; o compilador do Windows nao conhece o nome
            return Todos(Https, s => UmHttps(s[0], s[1], suposta), aviso);
        }

        /// <summary>Para o teste da porta 123, que não pode ser dividida entre perguntas simultâneas.</summary>
        public static List<Medida> PerguntarUmPorVez(int portaDeSaida, Action<string> aviso)
        {
            return Ntp.SelectMany(s => Todos(new[] { s }, x => UmNtp(x[0], x[1], portaDeSaida), aviso)).ToList();
        }

        static List<Medida> Todos(string[][] alvos, Func<string[], Medida> um, Action<string> aviso)
        {
            var tarefas = alvos.Select(s => Task.Factory.StartNew(() =>
            {
                try { return um(s); }
                catch (Exception e) { aviso(s[0] + ": " + e.Message); return null; }
            }, TaskCreationOptions.LongRunning)).ToArray();
            Task.WaitAll(tarefas);
            return tarefas.Select(t => t.Result).Where(m => m != null).ToList();
        }

        static Medida UmNtp(string servidor, string operador, int portaDeSaida)
        {
            IPAddress ip = Dns.GetHostAddresses(servidor).FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork);
            if (ip == null) throw new Exception("nome sem endereço");
            Exception falha = null;
            for (int tentativa = 0; tentativa < 2; tentativa++)
            {
                try
                {
                    using (var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                    {
                        if (portaDeSaida != 0) s.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                        s.Bind(new IPEndPoint(IPAddress.Any, portaDeSaida)); // 0 = porta livre, sorteada pelo Windows
                        s.Connect(ip, 123); // conectado: o Windows descarta pacotes de qualquer outro endereço
                        s.ReceiveTimeout = 3000;
                        var sorte = new byte[8];
                        using (var r = RandomNumberGenerator.Create()) r.GetBytes(sorte);
                        byte[] pergunta = Regras.MontarPergunta(sorte);
                        var caixa = new byte[512];
                        DateTime enviada = Relogio.Agora();
                        var viagem = Stopwatch.StartNew();
                        s.Send(pergunta);
                        int n = s.Receive(caixa);
                        // Cronômetro, e não o relógio: se alguém mexer na hora durante a viagem, a conta não estraga.
                        DateTime recebida = enviada + viagem.Elapsed;
                        byte[] resposta = caixa.Take(n).ToArray();
                        string recusa = Regras.MotivoDaRecusa(pergunta, resposta);
                        if (recusa != null) throw new Exception(recusa);
                        return new Medida(servidor, operador,
                            Regras.Diferenca(enviada, Regras.LerHora(resposta, 32), Regras.LerHora(resposta, 40), recebida));
                    }
                }
                catch (SocketException e)
                {
                    falha = e.SocketErrorCode == SocketError.TimedOut ? new Exception("sem resposta") : (Exception)e;
                }
            }
            throw falha;
        }

        /// <summary>
        /// Com o relógio muito errado, todo certificado parece vencido. Por isso ele é conferido na data suposta, e não na
        /// do PC. Nome trocado ou emissor desconhecido continuam recusados.
        /// </summary>
        static bool CertificadoVale(X509Certificate certificado, X509Chain cadeia, SslPolicyErrors erros, TimeSpan suposta)
        {
            if (certificado == null || (erros & ~SslPolicyErrors.RemoteCertificateChainErrors) != 0) return false;
            using (var c = new X509Chain())
            {
                c.ChainPolicy.VerificationTime = (Relogio.Agora() + suposta).ToLocalTime();
                c.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck; // a lista de revogação também depende da hora
                if (cadeia != null) foreach (X509ChainElement e in cadeia.ChainElements) c.ChainPolicy.ExtraStore.Add(e.Certificate);
                return c.Build(new X509Certificate2(certificado));
            }
        }

        static Medida UmHttps(string endereco, string operador, TimeSpan suposta)
        {
            var p = (HttpWebRequest)WebRequest.Create(endereco);
            p.Method = "HEAD";
            p.AllowAutoRedirect = false;
            p.Timeout = 8000;
            p.UserAgent = "Mozilla/5.0";
            p.KeepAlive = false; // conexão nova, certificado conferido de novo
            p.ServerCertificateValidationCallback = (o, certificado, cadeia, erros) => CertificadoVale(certificado, cadeia, erros, suposta);
            DateTime enviada = Relogio.Agora();
            var viagem = Stopwatch.StartNew();
            HttpWebResponse r;
            try { r = (HttpWebResponse)p.GetResponse(); }
            catch (WebException e) { r = e.Response as HttpWebResponse; if (r == null) throw; }
            using (r)
            {
                TimeSpan ida = viagem.Elapsed;
                DateTime hora = DateTime.ParseExact(r.Headers["Date"], "r", System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal);
                // O cabeçalho corta os milissegundos: em média falta meio segundo.
                return new Medida(endereco, operador, hora.AddMilliseconds(500) - (enviada + TimeSpan.FromTicks(ida.Ticks / 2)));
            }
        }
    }

    /// <summary>Registro em texto, com tamanho limitado. Só o serviço grava aqui; nunca um processo de administrador.</summary>
    public static class Registro
    {
        public static readonly string Pasta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "NTP-Horas", "historico");
        public static readonly string Arquivo = Path.Combine(Pasta, "registro.txt");
        const long Limite = 512 * 1024;
        static readonly object Vez = new object();

        public static void Gravar(string texto)
        {
            lock (Vez)
            {
                try
                {
                    var f = new FileInfo(Arquivo);
                    if (f.Exists && f.Length > Limite)
                    {
                        File.Copy(Arquivo, Arquivo + ".antigo", true);
                        File.WriteAllText(Arquivo, "", Encoding.UTF8);
                    }
                    File.AppendAllText(Arquivo, DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss") + "  " + texto + Environment.NewLine, Encoding.UTF8);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }

    /// <summary>Uma rodada completa: perguntar, decidir e acertar.</summary>
    public sealed class Acertador
    {
        readonly Action<string> diz;
        TimeSpan semConferir;
        public Acertador(Action<string> diz) { this.diz = diz; }

        /// <summary>true = a hora está certa ao final; false = tentar de novo em breve.</summary>
        public bool Rodada()
        {
            var avisos = new List<string>();
            Action<string> anotar = a => { lock (avisos) avisos.Add(a); };
            string fonte = "servidores de hora";
            TimeSpan tolerancia = Regras.Tolerancia;
            TimeSpan? conferida = null;
            List<Medida> medidas = Rede.PerguntarNtp(0, anotar);
            TimeSpan? acordo = Regras.Acordo(medidas, Regras.Concordancia);
            if (!acordo.HasValue)
            {
                fonte = "sites seguros (reserva)";
                tolerancia = Regras.ToleranciaHttps;
                medidas = Rede.PerguntarHttps(TimeSpan.Zero, anotar);
                acordo = conferida = Regras.Acordo(medidas, Regras.ConcordanciaHttps);
            }
            if (!acordo.HasValue)
            {
                diz("Não consegui a hora certa agora; vou tentar de novo. " + string.Join("; ", avisos));
                return false;
            }

            TimeSpan d = acordo.Value;
            string detalhe = Segundos(d) + ", " + medidas.Count + " respostas de " + fonte;
            Decisao decisao = Regras.Decidir(Relogio.Agora(), d, tolerancia, semConferir, conferida);
            if (decisao == Decisao.ConferirAntes)
            {
                conferida = Regras.Acordo(Rede.PerguntarHttps(d, anotar), Regras.ConcordanciaHttps);
                if (!conferida.HasValue)
                {
                    diz("Diferença de " + detalhe + ", mas os sites seguros não confirmaram. Vou tentar de novo. " + string.Join("; ", avisos));
                    return false;
                }
                detalhe += ", confirmada por sites seguros";
                decisao = Regras.Decidir(Relogio.Agora(), d, tolerancia, semConferir, conferida);
            }
            if (decisao == Decisao.NadaAFazer)
            {
                diz("Hora certa (diferença de " + detalhe + ").");
                return true;
            }
            if (decisao == Decisao.Corrigir)
            {
                Relogio.Somar(d);
                semConferir = conferida.HasValue ? TimeSpan.Zero : semConferir + d;
                diz("Hora CORRIGIDA em " + detalhe + ".");
                return true;
            }
            diz("Recusei uma hora suspeita (" + Segundos(d) + (conferida.HasValue ? "; sites seguros dizem " + Segundos(conferida.Value) : "") + ").");
            return false;
        }

        public static string Segundos(TimeSpan t)
        {
            return t.TotalSeconds.ToString("+0.000;-0.000;0.000", System.Globalization.CultureInfo.GetCultureInfo("pt-BR")) + " s";
        }
    }
}
