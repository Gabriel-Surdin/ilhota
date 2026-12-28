# Notas técnicas (ler antes de mexer)

## Estrutura

```
app/Ilhota/        programa (C#, .NET 8, WinForms + WebView2)
  Program.cs       modos do exe (--logon, --guardiao, --devolver, --fechar)
  Barra.cs         esconde/devolve a barra do Windows
  Guardiao.cs      processo vigia: Ilhota fechou/travou → devolve; Ctrl+Alt+Shift+B
  Gerente.cs       uma janela por monitor (mesmo WebView2), barra, tela cheia, ponteiro p/ os olhinhos, monitores mudando
  Janela.cs        janela da ilha (DirectComposition + WebView2), forma clicável, reserva do topo, tela cheia, energia
  Atualizacao.cs   confere o GitHub, baixa, confere SHA-256, instala
  Dados.cs         pastas, log, config
interface/         a cara da ilha (HTML/CSS/JS puro, fontes embutidas) — servida em https://ilhota.app/
instalador/        Inno Setup (por usuário, sem admin)
.github/workflows/ build no Windows; publica pelo main
docs/              notas e notas de versão (docs/versoes/X.Y.Z.md vira o texto da Release)
```

## Versões

- `versao.txt` tem a versão base. Envio para `main` ou `trabalho` gera `X.Y.Z-dev.N` (só artifact).
- Publicação: Actions → "Montar a Ilhota" → Run workflow no `main` com `publicar` marcado, ou uma tag `vX.Y.Z` igual ao versao.txt. O ramo `trabalho` nunca publica. Usa só o `GITHUB_TOKEN` do próprio GitHub.
- A atualização automática lê `api.github.com/repos/Gabriel-Surdin/ilhota/releases/latest`.

## Segurança da barra (crítico)

- Esconde `Shell_TrayWnd` e todas as `Shell_SecondaryTrayWnd` + auto-ocultar (`ABM_SETSTATE`). Estado original em `%APPDATA%\Ilhota\barra-original.txt` (gravado só na 1ª vez).
- Devolve: ao fechar, erro fatal, `SessionEnding`, Guardião (fechou ou não responde a `WM_NULL` por ~8 s), `Ctrl+Alt+Shift+B` (registrado no Guardião, não na Ilhota), `--devolver`, `--fechar`, desinstalador (`--fechar` antes de apagar).
- Explorer reiniciado: mensagem `TaskbarCreated` → refaz a AppBar, a reserva e esconde de novo.
- Mudou algo aqui? Testar a devolução antes de qualquer outra coisa.

## Janela

- WebView2 `CompositionController` + DirectComposition, janela `WS_EX_NOREDIRECTIONBITMAP | WS_EX_TOOLWINDOW`, TopMost. Mouse repassado à página em `WndProc`.
- A página manda `{tipo:'forma', partes:[{x,y,w,h,r}]}` em px físicos; a janela recorta a `Region` (só a ilha recebe clique).
- Reserva do topo por AppBar (`ABM_NEW/QUERYPOS/SETPOS`), a página manda `{tipo:'reserva', px}`.
- Tela cheia (`SHQueryUserNotificationState` 2/3/4): janela some, WebView2 em memória baixa. Único "polling": 1x/s.
- Navegação travada em `https://ilhota.app/`; mensagens de outra origem são ignoradas.
- Ferramentas de desenvolvedor: criar `%APPDATA%\Ilhota\dev.txt`.

## Lições

- Não rodar como administrador. Não instalar driver (PawnIO) só para temperatura.
- Nada de ler pastas de outros apps: usar a API deles.
- Laço periódico não pode rodar em tela cheia nem fazer trabalho pesado na linha da interface.
- Caminhos usados: som (IPolicyConfig), Bluetooth (bthprops/KS), mídia (GSMTC), brilho (DDC/CI), notificações (wpndatabase.db).

## Visual: regras

- Nada com cara de Windows dentro da Ilhota: sem `<input type=color>`, sem `title=` (dica do Windows), sem barra de rolagem padrão, sem menu de contexto. Tudo desenhado por nós (`data-dica`, seletor de cor próprio).
- Mola: `cubic-bezier(.3, 1.12, .4, 1)`, 0,45 s.
- Olhinhos: seguem o ponteiro a até 420 px (Gerente manda a posição a cada 50 ms só quando ele mexe e está na faixa de cima do monitor).
- Ícones: Phosphor (MIT), arquivo `interface/icones.js` gerado de `@phosphor-icons/core` (pesos bold e fill). Nada de ícone desenhado à mão. Ligado/selecionado = preenchido. Para adicionar um ícone: incluir no mapa do script e gerar de novo.

## Música, sites

- Spotify: Web API com OAuth PKCE (Client ID `d1bf157b194c4246811fba0bf1934deb`, redirect `http://127.0.0.1:43219/spotify`). Login abre o navegador; um TcpListener em 127.0.0.1:43219 recebe o código. Refresh token em `%APPDATA%\Ilhota\spotify.dat` protegido com DPAPI. Não há segredo no código.
- Início usa os controles de mídia do Windows (GSMTC) — qualquer player.
- Sites (WhatsApp Web, YouTube Music): `Sites.cs`, uma janela por site (não por monitor), WebView2 WinForms no mesmo ambiente da ilha, dona = janela da ilha. A página manda `{tipo:'site', site, x,y,w,h}` (px físicos relativos à janela). Notificações negadas; microfone e leitura da área de transferência só para o próprio site. Descarrega 10 min depois de escondido, menos se estiver tocando som.
- Região de clique da ilha tem folga de 3 px (sem isso o recorte serrilha a borda desenhada pela composição). Sites usam `Region` com o mesmo raio da ilha (18 px) em vez do canto do Windows 11.
- Tradução da letra: endpoint público do Google Tradutor (`translate.googleapis.com/translate_a/single?client=gtx`), não oficial; se falhar, a letra aparece sem tradução.
- Spotify x YouTube Music: `Gerente.Tique` (1 s) olha quem começou a tocar por último e pausa o outro (GSMTC do Spotify / `IsDocumentPlayingAudio` do site).
- Atualização: estados (`nunca, conferindo, em-dia, baixando, pronta, sem-acesso`), última verificação em `%APPDATA%\Ilhota\atualizacao-ultima.txt`.
- 0.3.4: Spotify virou site (open.spotify.com) na aba Música, como o YouTube Music. Depende do Widevine no WebView2; se não tocar, o código do Spotify pela API (Sistema/Spotify.cs + telas no app.js, desligadas com `if (false)`) volta.

## Janelas e busca (0.4)

- `Sistema/Janelas.cs`: lista como a barra do Windows (visível, sem dona ou WS_EX_APPWINDOW, sem TOOLWINDOW, não "cloaked", com título; apps da Store pelo processo da janela-filha). Atualiza por `SetWinEventHook` (frente, minimizar, criar/destruir/mostrar/esconder, nome) com espera de 150 ms. `UltimaFrente` guarda o último app da frente (clicar na ilha faz a ilha virar a da frente).
- `Sistema/Tecla.cs`: gancho de teclado numa linha própria. Win sozinha → manda a tecla vazia 0xE8 antes de soltar (o Iniciar não abre) e abre a busca. Apps rodando como administrador não deixam o gancho ver a tecla (decisão: sem admin).
- `Sistema/Indice.cs`: apps de `shell:AppsFolder` (inclui Store), ícone por `IShellItemImageFactory` (48 px), numa linha STA; refaz a cada 20 min se pedido. Abre com `explorer.exe shell:AppsFolder\<id>`. Recentes: `%APPDATA%\Microsoft\Windows\Recent\*.lnk`.
- Busca no JS: pontuação (igual, começa, palavra, contém, iniciais) + `config.usos` (mais abertos sobem). Conta: só dígitos e operadores, avaliada com `Function`.

## Notificações (0.5)

- `Sistema/Avisos.cs`: lê `%LOCALAPPDATA%\Microsoft\Windows\Notifications\wpndatabase.db` só leitura com `winsqlite3.dll` (tabelas Notification + NotificationHandler.PrimaryId = AUMID; Payload = XML do toast), numa linha STA a cada 2 s quando o banco ou o -wal mudam. UserNotificationListener não serve (exige pacote).
- Balões: `ShowBanner=0` em `HKCU\...\Notifications\Settings\<AUMID>`; originais em `%APPDATA%\Ilhota\baloes-originais.txt`; `Barra.Devolver()` chama `Avisos.DevolverBaloes()` (sair, travar/Guardião, desligar, --devolver, --fechar).
- Página: `ilhota.avisos(lista)` (histórico, 150) e `ilhota.notificacao(a)` (só na ilha do monitor do ponteiro; não com não perturbe). `config.vistoAte` (número do sino), `config.ocultas` (X), `config.limpoAte` (Limpar tudo), `config.baloes` ('so' | 'windows').

## Bandeja (0.5.9)

- `Sistema/Bandeja.cs`: janela própria da classe `Shell_TrayWnd` numa linha própria, sempre HWND_TOPMOST e com o retângulo da barra do Explorer (Shell_NotifyIcon acha a primeira `Shell_TrayWnd` por z-order). Todo WM_COPYDATA é repassado à barra do Explorer (SendMessageTimeout) e a resposta dele volta ao app; dwData=1 (NOTIFYICONDATA 32 bits, depois de assinatura+comando) é lido para a lista. WM_COMMAND e >= WM_USER: PostMessage ao Explorer. Ao ligar, broadcast de TaskbarCreated (Janela ignora por 5 s).
- `Nativo.BarraDoExplorer()`: a `Shell_TrayWnd` do explorer.exe (Barra.cs usa; o Guardião também).
- Clique: v4 → WM_xBUTTONDOWN/UP + NIN_SELECT ou WM_CONTEXTMENU, wParam = x|y<<16, lParam = msg|id<<16; antigos: wParam = id, lParam = msg. AllowSetForegroundWindow(pid do app).

## Jogos (0.26)

- `Sistema/Jogos.cs`: cliente do app de jogos (Covil) por canal local do Windows. Contrato: `docs/PONTE-ILHOTA.md` em `Gabriel-Surdin/covil-versoes`. Descoberta por `HKCU\Software\Surdin\Jogos`; sem ela, `jgTem` é falso e nada de jogos aparece.
- Só liga sozinho se o Covil já estiver aberto (confere a cada 5 s com `WaitNamedPipe`, sem custo). Só abre o Covil (`--fundo`) quando a pessoa entra na aba ou pede algo.
- Página: funções `jg*` em `app.js`. O resumo refaz a tela só quando algo muda; `jogosBaixando` chega a cada segundo, sem capas, e mexe só nos números. Nome de jogo nunca vai para o log.
- `tests/jogos.cjs` + `tests/jogos.ps1`: abre a Ilhota de verdade ao lado do Covil publicado. Roda no ramo `trabalho`.

## Ajustes (0.30)

- `SECOES` (grupos e páginas), `PARTES` (só a Ilha tem abas) e `SECAO_NOVA` (nomes antigos → novos) em `app.js`; uma função `tela*` por página, chamada por `secaoAjustes`.
- Procurar: a lista é lida das próprias telas (`ajProcurar`), então ajuste novo já entra. Palavras que a pessoa usaria no lugar do nome ficam em `AJ_TAMBEM`.
- Textos: nome curto do que o ajuste faz; explicação só quando o nome não basta; sem primeira pessoa.
- `Sistema/Faxina.cs`: tira do PC o que o Assistente (até a 0.29) deixou. Pode sair quando ninguém mais atualizar de uma versão tão antiga.
