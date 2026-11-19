<div align="center">

# ClubLive

Libera câmera, transmissão e lives dos amigos no Discord usando a VPN do Windscribe só pelo tempo necessário.

<a href="https://github.com/devcabo/clublive/releases/latest/download/ClubLive-amigos.zip">
  <img src="https://img.shields.io/badge/Baixar%20ClubLive-Windows-5865F2?style=for-the-badge&logo=discord&logoColor=white" alt="Baixar ClubLive" height="48">
</a>

<sub>Extraia o .zip e leia o <code>COMO-USAR.txt</code> · Precisa do <a href="https://windscribe.com/download">Windscribe</a> (grátis)</sub>

</div>

Não modifica o Discord: lê a tela dele pela acessibilidade do Windows (UI Automation).

## Como funciona
O Discord decide se você está no Brasil **quando a sessão começa** (ao abrir ou recarregar).
Então o app liga a VPN só durante a abertura do Discord (~20 s) e desliga logo depois.
Câmera, transmissão e lives dos amigos continuam liberadas a sessão inteira, sem VPN e sem lag.

Requisito: no Windscribe, **Split Tunneling desligado** (ou com o Discord passando pela VPN).

## Como usar
1. Abra o `ClubLive.exe`. Se o Discord estiver fechado, ele abre o Discord já liberado.
2. Se o Discord bloquear de novo (aviso "disabled in your region"), o app libera sozinho:
   VPN liga, Ctrl+R no Discord, VPN desliga e ele sai e volta na call para refazer a conexão.
3. Clicar num botão bloqueado (câmera, tela, amigo AO VIVO) libera e já abre o que você clicou.
4. Menu do ícone: liberar agora, abrir câmera, transmitir, entrar na live de alguém e opções.
   Marque "Iniciar com o Windows" para ficar sempre ativo.

Ícone azul = liberado · vermelho = bloqueado · amarelo = liberando · verde = VPN ligada.

**Amigos:** o bloqueio é de cada pessoa. Para assistir sua live, cada amigo no Brasil precisa
liberar o próprio Discord (pode usar este mesmo app com o Windscribe).
## Pastas
```
ClubLive.exe          o app
build.bat               recompila o app
assets/                 ícone
config/settings.ini     opções (criado ao abrir)
logs/                   registro de tudo o que o app fez, por dia
src/
  Program.cs            início do app
  app.manifest
  Backend/              lógica
    VpnService.cs         liga/desliga Windscribe (windscribe-cli)
    DiscordUi.cs          lê/clica no Discord (call, membros, botões)
    UnlockController.cs   libera o Discord (VPN só na abertura) e abre câmera / live
    ClickWatcher.cs       percebe o clique nos botões do Discord
    Settings.cs, Logger.cs, Native.cs
  Frontend/             interface
    TrayApp.cs            ícone da bandeja e menu
    TrayIcons.cs, Theme.cs, DarkMenuRenderer.cs
tools/
  build.ps1             compila com o C# que já vem no Windows
  make-icon.ps1         gera o ícone
```
