<p align="center"><img width="806" height="674" alt="NTP-horas" src="https://github.com/user-attachments/assets/20936f78-cb11-49af-aa74-f55841390892" /></p>

# NTP-Horas: o relógio do Windows sempre certo

Programa gratuito que acerta a hora do Windows 11 quando a sincronização normal não funciona. Você instala uma vez e ele
trabalha sozinho desde que o computador liga.

**[Baixar o NTP-Horas.exe](https://github.com/aryribeiro/NTP-horas/releases/latest/download/NTP-Horas.exe)**

No computador em que ele nasceu, o relógio estava 73,7 segundos atrasado. Depois da instalação, a diferença caiu para
0,006 segundo.

## Ele serve para você?

Provavelmente sim, se o relógio atrasa ou adianta, a internet funciona e o botão "Sincronizar agora" do Windows não resolve.

Para conferir, abra o **Prompt de Comando** e rode:

```
w32tm /query /source
w32tm /stripchart /computer:time.cloudflare.com /samples:3 /dataonly
```

O sinal do defeito são os dois resultados juntos:

1. O primeiro comando responde `Local CMOS Clock`: o Windows não está usando nenhum servidor de hora.
2. O segundo mostra números como `+73.7s`: o servidor de hora responde, e o número é o erro do seu relógio.

Se o segundo comando também der erro, o bloqueio é outro. O programa ainda pode ajudar, com precisão de cerca de 1
segundo, porque também sabe consultar a hora de sites seguros.

## Como instalar

1. Baixe o [NTP-Horas.exe](https://github.com/aryribeiro/NTP-horas/releases/latest/download/NTP-Horas.exe).
2. Dê dois cliques nele. O Windows pode mostrar um aviso; veja a próxima seção.
3. A janela explica o que o programa faz e onde ele fica. Digite **1** e pressione Enter para instalar, ou só Enter para sair.
4. Clique em **Sim** quando o Windows pedir permissão. Ela é necessária para instalar o serviço que acerta a hora.
5. Espere a mensagem "Pronto" e pressione Enter.

Não é preciso abrir o programa de novo nem deixar janela aberta. Guarde o arquivo: se um dia você formatar o
computador, basta repetir estes passos.

## O Windows avisou que o programa não é reconhecido

É esperado. **O NTP-Horas não tem assinatura digital paga e não vai ter.** O certificado custa dinheiro, e este é um
projeto gratuito. Por isso, o Windows não reconhece o autor do arquivo.

- **Aviso de que o Windows protegeu o computador:** você pode escolher executar assim mesmo.
- **Controle de Aplicativo Inteligente ligado:** ele pode bloquear o programa, e a Microsoft
  [não permite liberar um aplicativo só](https://support.microsoft.com/pt-br/topic/o-que-%C3%A9-o-controle-de-aplicativo-inteligente-285ea03d-fa88-4d56-882e-6698afdb7003).
  Nesse caso, avalie se vale a pena desligar essa proteção, que cobre o computador inteiro.

Para ver quem fez o programa, clique nele com o botão direito e abra **Propriedades** e depois **Detalhes**. Meu nome e
meus perfis públicos estão lá e também na janela do programa. Esses dados informam o autor, mas não substituem uma
assinatura digital: a conferência do arquivo é a do código SHA256, abaixo.

Não precisa confiar só na minha palavra: o código está todo aqui, e você pode [gerar o seu próprio arquivo](#gerar-o-exe-você-mesmo).
Para conferir se o arquivo baixado é o original, compare o código SHA256 da página de
[versões](https://github.com/aryribeiro/NTP-horas/releases/latest) com o resultado deste comando no PowerShell:

```
Get-FileHash .\NTP-Horas.exe
```

## Por que o relógio não sincroniza

Para perguntar a hora, o serviço do Windows usa sempre a porta 123 do seu computador. É uma limitação
[documentada pela Microsoft](https://learn.microsoft.com/en-us/windows-server/networking/windows-time-service/windows-time-service-tools-and-settings).
Se algo no caminho barra as respostas para essa porta, o Windows nunca recebe a hora.

Medição feita em 29/12/2026, no mesmo computador, em duas rodadas com o mesmo resultado:

| Porta usada para perguntar | Servidores que responderam |
|---|---|
| 123, a do Windows | 1 de 5 |
| Uma porta livre, a do NTP-Horas | 5 de 5 |

**Quem bloqueia?** Aparentemente, a operadora. A minha conexão é da Vivo, e foi nela que o problema apareceu. Não tenho
confirmação da empresa, e um roteador também pode causar o mesmo efeito. Se acontece com você, em qualquer operadora,
conte em [Issues](https://github.com/aryribeiro/NTP-horas/issues): isso ajuda a descobrir a origem.

## Como ele trabalha

- Confere a hora ao ligar, ao acordar, quando a internet volta e a cada 30 minutos. Se falhar, tenta de novo.
- Consulta servidores públicos e gratuitos do NTP.br, da Cloudflare, do Google e da Microsoft.
- Só mexe no relógio se a maioria das respostas concordar. Um servidor errado, sozinho, não muda a sua hora.
- Correção que passe de 2 segundos, mesmo somada aos poucos, só vale se sites seguros (HTTPS) confirmarem a hora.
  Isso protege contra respostas falsas, porque a consulta comum de hora não tem assinatura.
- Funciona com uma conta limitada do Windows, não recebe conexões de fora e não altera o serviço de hora original.
- Não coleta dados. O histórico fica só no seu computador, em `C:\Program Files\NTP-Horas\historico\registro.txt`.

## Conferir, atualizar ou desinstalar

Dê dois cliques no `NTP-Horas.exe` de novo. Ele mostra se o serviço está funcionando, a diferença do relógio e os
últimos registros. Na mesma janela, digite **1** para reinstalar ou atualizar e **2** para desinstalar.

## Requisitos

Windows 11 de 64 bits. Foi testado no Windows 11 Pro 26H2. Não há nada mais para instalar.

## Gerar o .exe você mesmo

O compilador já vem no Windows:

1. Clique em **Code** e depois em **Download ZIP**, aqui no GitHub, e extraia a pasta.
2. Dê dois cliques em `compilar.cmd`. Ele roda os testes e cria o `NTP-Horas.exe` na mesma pasta.

O código SHA256 do seu arquivo será diferente do publicado, porque cada compilação grava dados próprios.

| Comando | O que faz |
|---|---|
| `NTP-Horas.exe /medir` | Mostra o erro do relógio, sem mudar nada |
| `NTP-Horas.exe /medir-reserva` | O mesmo, usando os sites seguros |
| `NTP-Horas.exe /estado` | Mostra o serviço, a medição e os últimos registros |
| `NTP-Horas.exe /testar-porta` | Compara a porta 123 com uma porta livre. Pede permissão e para o serviço de hora do Windows por cerca de 1 minuto |
| `NTP-Horas.exe /instalar` | Instala ou atualiza |
| `NTP-Horas.exe /desinstalar` | Remove |

## Licença e autor

Código aberto sob a licença [MIT](LICENSE), sem garantia. Você pode usar, adaptar e distribuir, mantendo o aviso de
autoria. O modelo de citação está em [NOTICE.md](NOTICE.md).

Projeto independente, sem vínculo com Microsoft, Vivo, NTP.br, Cloudflare ou Google.

Criado por **Ary Ribeiro** · [LinkedIn](https://www.linkedin.com/in/aryribeiro) · [GitHub](https://github.com/aryribeiro) · [Certificações no Credly](https://www.credly.com/users/aryribeiro)
