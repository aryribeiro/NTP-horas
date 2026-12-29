using System;
using System.Collections.Generic;
using NtpHoras;

static class Testes
{
    static int ok, falhas;
    static void Confere(string nome, bool certo)
    {
        if (certo) ok++; else falhas++;
        Console.WriteLine((certo ? "  ok - " : "  FALHOU - ") + nome);
    }
    static TimeSpan Ms(double v) { return TimeSpan.FromTicks((long)(v * TimeSpan.TicksPerMillisecond)); }
    static Medida M(string operador, double ms) { return new Medida("s", operador, Ms(ms)); }
    static TimeSpan? Acordo(params Medida[] m) { return Regras.Acordo(new List<Medida>(m), Regras.Concordancia); }

    static void Escrever(byte[] b, int i, DateTime d)
    {
        long t = (d - new DateTime(1900, 1, 1, 0, 0, 0, DateTimeKind.Utc)).Ticks;
        ulong seg = (ulong)(t / TimeSpan.TicksPerSecond), fra = (ulong)(t % TimeSpan.TicksPerSecond) * 4294967296UL / TimeSpan.TicksPerSecond;
        for (int k = 0; k < 4; k++) { b[i + k] = (byte)(seg >> (24 - 8 * k)); b[i + 4 + k] = (byte)(fra >> (24 - 8 * k)); }
    }

    static byte[] Resposta(byte[] pergunta, DateTime hora)
    {
        var r = new byte[48];
        r[0] = 0x24; r[1] = 1;
        Array.Copy(pergunta, 40, r, 24, 8);
        Escrever(r, 32, hora);
        Escrever(r, 40, hora.AddMilliseconds(1));
        return r;
    }

    static bool Recusa(Action<byte[]> estragar)
    {
        byte[] p = Regras.MontarPergunta(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 });
        byte[] r = Resposta(p, new DateTime(2027, 1, 5, 12, 0, 0, DateTimeKind.Utc));
        estragar(r);
        return Regras.MotivoDaRecusa(p, r) != null;
    }

    static int Main()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var agora = new DateTime(2027, 1, 5, 12, 0, 0, DateTimeKind.Utc);
        var b = new byte[8];
        Escrever(b, 0, agora.AddMilliseconds(250));
        Confere("lê a hora do pacote", (Regras.LerHora(b, 0) - agora.AddMilliseconds(250)).Duration() < Ms(0.01));
        var depois = new DateTime(2036, 3, 1, 0, 0, 0, DateTimeKind.Utc);
        Escrever(b, 0, depois);
        Confere("continua certa depois da virada de 2036", (Regras.LerHora(b, 0) - depois).Duration() < Ms(0.01));
        Confere("a viagem de ida e volta não entra na diferença",
            Regras.Diferenca(agora, agora.AddMilliseconds(73050), agora.AddMilliseconds(73051), agora.AddMilliseconds(101)) == Ms(73000));

        Confere("aceita resposta boa", !Recusa(r => { }));
        Confere("recusa resposta que não é da nossa pergunta", Recusa(r => r[31]++));
        Confere("recusa servidor sem hora certa", Recusa(r => r[0] |= 0xC0));
        Confere("recusa servidor que pede para parar (camada 0)", Recusa(r => r[1] = 0));
        Confere("recusa camada 16", Recusa(r => r[1] = 16));
        Confere("recusa pacote que não é de servidor", Recusa(r => r[0] = 0x23));
        Confere("recusa hora anterior ao programa", Recusa(r => Escrever(r, 32, new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc))));
        Confere("recusa resposta curta", Regras.MotivoDaRecusa(new byte[48], new byte[47]) != null);

        Confere("acordo usa o valor do meio", Acordo(M("A", 100), M("B", 110), M("C", 130)) == Ms(110));
        Confere("um servidor mentiroso é ignorado", Acordo(M("A", 100), M("B", 110), M("C", 9e9), M("D", 120)) == Ms(110));
        Confere("dois contra dois não é acordo", Acordo(M("A", 0), M("B", 0), M("C", 5000), M("D", 5000)) == null);
        Confere("um operador sozinho não decide", Acordo(M("A", 0), M("A", 1)) == null);
        Confere("sem respostas, sem acordo", Acordo() == null);

        Func<double, double, double?, Decisao> decidir = (ms, soma, https) =>
            Regras.Decidir(agora, Ms(ms), Regras.Tolerancia, Ms(soma), https.HasValue ? Ms(https.Value) : (TimeSpan?)null);
        Confere("diferença mínima não mexe no relógio", decidir(-30, 0, null) == Decisao.NadaAFazer);
        Confere("ajuste pequeno corrige direto", decidir(800, 0, null) == Decisao.Corrigir);
        Confere("ajuste pequeno para trás também", decidir(-800, 0, null) == Decisao.Corrigir);
        Confere("73 s exige conferir com site seguro", decidir(73700, 0, null) == Decisao.ConferirAntes);
        Confere("73 s confirmado corrige", decidir(73700, 0, 73100) == Decisao.Corrigir);
        Confere("site seguro discordou: recusa", decidir(73700, 0, 0) == Decisao.Recusar);
        Confere("empurrão aos poucos também exige conferir", decidir(800, 1500, null) == Decisao.ConferirAntes);
        Confere("nunca volta para antes do programa", decidir(-30.0 * 86400000, 0, -30.0 * 86400000) == Decisao.Recusar);
        Confere("bateria da placa morta (ano 2015) é corrigida se confirmada",
            Regras.Decidir(new DateTime(2015, 1, 1, 0, 0, 0, DateTimeKind.Utc), TimeSpan.FromDays(4387), Regras.Tolerancia, TimeSpan.Zero, TimeSpan.FromDays(4387)) == Decisao.Corrigir);

        Console.WriteLine("\n" + ok + " ok, " + falhas + " falhas");
        return falhas == 0 ? 0 : 1;
    }
}
