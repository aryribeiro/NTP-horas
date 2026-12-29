# NTP-Horas: hora certa permanente neste PC (e após formatar)

Ordem do dono (29/12/2026): corrigir de forma permanente o relógio que não sincroniza, ou criar um .exe seguro que
sincronize em paralelo com servidores gratuitos; reutilizável se o PC for formatado.

## Fatos medidos
- PC 73,7 s atrasado. Serviço do Windows ativo, servidores configurados, mas "nenhum dado de hora disponível".
- `a.st1.ntp.br`, Cloudflare, Google e Microsoft respondem 100% por portas de saída livres (qualquer, 124, 1023).
- Documentação da Microsoft: o cliente do Windows só usa a porta 123 como ORIGEM; `/stripchart` usa porta livre.
- Porta 123 de origem barrada = hipótese forte. Prova só como administrador (`/testar-porta`).
- Também há falha de nome (DNS) logo ao ligar: a rede ainda não subiu.

## Requisitos
1. Um único .exe, sem nada a instalar antes (usa o .NET 4.8 do Windows 11). Dois cliques instalam.
2. Serviço automático, conta `LocalService` (menor privilégio com direito de acertar a hora). Não abre porta, não toca no W32Time.
3. Maioria entre operadores diferentes; resposta conferida (número aleatório devolvido, modo, camada, servidor sincronizado).
4. Correção acima de 2 s (somando as anteriores) só com confirmação de sites seguros. Nunca antes da data de criação do programa.
5. Sem NTP: reserva pela data HTTPS (precisão de ~1 s), só se a diferença passar de 2 s.
6. Acerta ao ligar, ao acordar, quando a rede volta e a cada 30 min; insiste enquanto falhar.
7. Registro legível em `C:\Program Files\NTP-Horas\historico`, com tamanho limitado. Falha nunca é calada.
8. Desinstalar volta tudo ao que era.
9. (1.0.2) Transparência: autor, GitHub, LinkedIn e Credly nas propriedades do arquivo e na janela; explicar antes de
   instalar; ícone próprio. O navegador nunca abre a partir da janela de administrador.

## Prova
- [x] testes da lógica (24)  - [x] medição sem administrador  - [x] instalado: 73,7 s viraram 0,006  - [x] porta 123 (1 de 5; livre 5 de 5)  - [x] após desligar e ligar (7 s)
