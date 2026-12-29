using System;
using System.Collections.Generic;
using System.Linq;

namespace NtpHoras
{
    /// <summary>Medida de um servidor: quanto somar ao relógio do PC para chegar à hora certa.</summary>
    public sealed class Medida
    {
        public readonly string Servidor;
        public readonly string Operador;
        public readonly TimeSpan Diferenca;
        public Medida(string servidor, string operador, TimeSpan diferenca)
        {
            Servidor = servidor;
            Operador = operador;
            Diferenca = diferenca;
        }
    }

    public enum Decisao { NadaAFazer, Corrigir, ConferirAntes, Recusar }

    /// <summary>Decisões puras: sem rede, sem relógio, sem disco.</summary>
    public static class Regras
    {
        public static readonly DateTime DataMinima = new DateTime(2026, 12, 29, 0, 0, 0, DateTimeKind.Utc);
        public static readonly TimeSpan Tolerancia = TimeSpan.FromMilliseconds(30);
        public static readonly TimeSpan ToleranciaHttps = TimeSpan.FromSeconds(2);
        /// <summary>Quanto o relógio pode andar só com NTP, que não tem assinatura, antes de exigir um site seguro.</summary>
        public static readonly TimeSpan LimiteSemConferir = TimeSpan.FromSeconds(2);
        public static readonly TimeSpan Concordancia = TimeSpan.FromMilliseconds(250);
        public static readonly TimeSpan ConcordanciaHttps = TimeSpan.FromSeconds(3);
        public const int OperadoresMinimos = 2;

        static readonly DateTime Era0 = new DateTime(1900, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        const double TicksPorFracao = TimeSpan.TicksPerSecond / 4294967296.0;

        public static byte[] MontarPergunta(byte[] aleatorio)
        {
            if (aleatorio == null || aleatorio.Length != 8) throw new ArgumentException("aleatorio");
            var p = new byte[48];
            p[0] = 0x23; // versão 4, modo cliente
            Array.Copy(aleatorio, 0, p, 40, 8);
            return p;
        }

        /// <summary>Confere a resposta. Devolve null se for boa; senão, o motivo da recusa.</summary>
        public static string MotivoDaRecusa(byte[] pergunta, byte[] resposta)
        {
            if (resposta == null || resposta.Length < 48) return "resposta curta";
            if ((resposta[0] & 7) != 4) return "não é resposta de servidor";
            if (resposta[0] >> 6 == 3) return "servidor sem hora certa";
            if (resposta[1] < 1 || resposta[1] > 15) return "servidor recusou ou está fora de serviço";
            for (int i = 0; i < 8; i++)
                if (resposta[24 + i] != pergunta[40 + i]) return "resposta não corresponde à pergunta";
            if (LerHora(resposta, 32) < DataMinima || LerHora(resposta, 40) < DataMinima) return "hora impossível";
            if (LerHora(resposta, 40) < LerHora(resposta, 32)) return "hora incoerente";
            return null;
        }

        /// <summary>Hora de 64 bits do NTP. O contador de segundos zera em 2036; valor baixo pertence à era seguinte.</summary>
        public static DateTime LerHora(byte[] b, int i)
        {
            ulong seg = ((ulong)b[i] << 24) | ((ulong)b[i + 1] << 16) | ((ulong)b[i + 2] << 8) | b[i + 3];
            ulong fra = ((ulong)b[i + 4] << 24) | ((ulong)b[i + 5] << 16) | ((ulong)b[i + 6] << 8) | b[i + 7];
            if (seg < 0x80000000UL) seg += 0x100000000UL;
            return Era0.AddTicks((long)seg * TimeSpan.TicksPerSecond + (long)(fra * TicksPorFracao));
        }

        /// <summary>Fórmula do NTP: a média das duas diferenças cancela o tempo de viagem.</summary>
        public static TimeSpan Diferenca(DateTime enviada, DateTime chegou, DateTime respondeu, DateTime recebida)
        {
            return TimeSpan.FromTicks(((chegou - enviada).Ticks + (respondeu - recebida).Ticks) / 2);
        }

        /// <summary>
        /// Maior grupo de medidas próximas entre si. Só vale se for mais da metade das respostas E vier de operadores
        /// diferentes: um servidor errado (ou falso) sozinho não muda o relógio. Devolve null se não houver acordo.
        /// </summary>
        public static TimeSpan? Acordo(IList<Medida> medidas, TimeSpan distancia)
        {
            var ordem = medidas.OrderBy(m => m.Diferenca).ToList();
            List<Medida> melhor = new List<Medida>();
            for (int i = 0; i < ordem.Count; i++)
            {
                var grupo = ordem.Skip(i).TakeWhile(m => m.Diferenca - ordem[i].Diferenca <= distancia).ToList();
                if (grupo.Count > melhor.Count) melhor = grupo;
            }
            if (melhor.Count * 2 <= ordem.Count) return null;
            if (melhor.Select(m => m.Operador).Distinct().Count() < OperadoresMinimos) return null;
            int meio = melhor.Count / 2;
            if (melhor.Count % 2 == 1) return melhor[meio].Diferenca;
            return TimeSpan.FromTicks((melhor[meio - 1].Diferenca.Ticks + melhor[meio].Diferenca.Ticks) / 2);
        }

        /// <param name="semConferir">Soma das correções feitas desde a última conferência com sites seguros.</param>
        /// <param name="conferida">Diferença medida nos sites seguros; null se ainda não foi consultada.</param>
        public static Decisao Decidir(DateTime agora, TimeSpan diferenca, TimeSpan tolerancia, TimeSpan semConferir, TimeSpan? conferida)
        {
            if (diferenca.Duration() <= tolerancia) return Decisao.NadaAFazer;
            if (agora + diferenca < DataMinima) return Decisao.Recusar;
            if (conferida.HasValue)
                return (conferida.Value - diferenca).Duration() <= ConcordanciaHttps ? Decisao.Corrigir : Decisao.Recusar;
            return (semConferir + diferenca).Duration() <= LimiteSemConferir ? Decisao.Corrigir : Decisao.ConferirAntes;
        }
    }
}
