# Sidebar 2026 — Windows Desktop Gadgets moderno

Hospedeiro de gadgets para Windows que substitui o antigo `sidebar.exe` (MSHTML/IE)
por **WebView2 (Chromium atual)**, mantendo uma camada de compatibilidade com a API
`System.Gadget`. Gadgets novos podem usar **JavaScript moderno (ES2020+, `fetch`,
modules, CSS grid/flex, `backdrop-filter`, animações etc.)** e os gadgets antigos
`.gadget` continuam funcionando na maior parte dos casos.

![Sidebar 2026 em execução — AcumWeather, BigClock, Clima TV, Novo Calendário e Relógio & Data sobre o desktop](docs/img/sidebar2026-desktop.png)

```
sidebar2026/
├─ src/
│  ├─ Sidebar2026.cs     host WinForms + WebView2 (C# 5, compilado com csc.exe)
│  └─ app.manifest
├─ ui/
│  ├─ shell.html/css/js  wrapper de UM gadget por janela (também aceita lista sem ?id=)
│  ├─ manager.html/css/js tela de gerenciamento dos gadgets instalados
│  └─ system-shim.js     API System.Gadget + shim ActiveXObject/MSXML injetado nos gadgets
├─ gadgets/
│  ├─ acumweather/       AcumWeather (Mínimo 130×137 / Estendido 228×172) — Open-Meteo
│  ├─ bigclock/          BigClock nativo (alfa real; 20 fontes, cores, mostrar/ocultar)
│  ├─ climatv/           Clima TV 2026 (Open-Meteo, 27 capitais, °C/°F, 4 dias) — 300×232
│  ├─ novo_calendario/   Novo Calendário nativo (data do BigClock sem hora + lista de dias)
│  └─ relogio/           Relógio & Data (Intl) — 300×112
├─ lib/                  DLLs do SDK WebView2 (.NET) + WebView2Loader.dll (x64)
├─ GADGETS.md            guia completo para criar gadgets (API, mensagens, exemplos)
├─ docs/img/             capturas de tela usadas no README
├─ build.ps1             compila e monta dist/
├─ app.ico               ícone do executável/bandeja
└─ dist/                 saída (gerada): sidebar2026.exe + runtime + ui/ + gadgets/
```

## Requisitos

- Windows 10/11 com **WebView2 Runtime** (já vem com o Edge; nesta máquina: 158.x).
- Para compilar: **`csc.exe` do .NET Framework 4.x** em
  `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe` (nativo do Windows).
- Não precisa de .NET SDK, Node, Rust nem Visual Studio.

## Compilar

```powershell
cd sidebar2026
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

Gera `dist\sidebar2026.exe` e copia as DLLs do WebView2, `ui/` e `gadgets/`.
(O `sidebar2026.exe` tem ícone próprio e pode ser fixado/executado direto.)

## Executar

```powershell
.\dist\sidebar2026.exe
```

- Cada gadget vive em **sua própria janela transparente** (região arredondada via
  `Form.Region`; o BigClock é nativo em camada alfa por pixel — veja abaixo): no estado inicial elas ficam empilhadas no canto direito, mas cada
  uma tem **posição independente** — arrastar um gadget move só ele. Fora dos cartões
  o desktop aparece e os cliques atravessam; dentro do cartão o mouse funciona
  normalmente (hover, cliques e arraste).
- **Botões de cada gadget:** cada gadget tem uma barrinha **vertical à direita, fora do
  cartão, com 1 px de distância**, contendo:
  **⠿ mover** (segure e arraste — move somente aquele gadget), **⚙ opções** (abre
  `settings.html` do gadget, quando houver), **↻ recarregar** (recarrega só aquele
  gadget), **— / □ minimizar/maximizar** (aparece só em gadgets com `views` no
  manifesto, como o AcumWeather: alterna Mínimo/Estendido e o ícone muda conforme o
  estado: **—** para Minimizar e **□** para Maximizar, no estilo dos controles de
  janela) e **✕ fechar** (oculta o gadget; não apaga os
  arquivos — reative em **Bandeja → Gadgets**). A barrinha fica **oculta por padrão**;
  o host monitora o cursor (`GetCursorPos`) e a mostra ao passar o mouse sobre o gadget
  ou sobre a área da barra, escondendo ~15 ms após o cursor sair. O vão de 1 px entre o
  cartão e a barra conta como área de hover (dá para atravessar até os botões); a região
  da janela só inclui a barra enquanto ela está visível — fora disso a área é
  transparente e clique-através. No BigClock a barra também fica à direita (1 px); se
  não couber na tela, ela aparece temporariamente à esquerda.
- **Menu de botão direito (sobre qualquer gadget):** Mostrar Sidebar 2026,
  Gerenciar gadgets..., Opções do gadget (se houver), Recarregar gadget, Fechar gadget,
  Sempre no topo, Abrir pasta de gadgets e Sair. Funciona também com o botão direito
  dentro do conteúdo do gadget (o shim encaminha o evento ao host).
- **Tela de gerenciamento:** Bandeja → **Gerenciar gadgets...** (ou botão direito →
  Gerenciar gadgets...). Mostra os gadgets instalados em **cards compactos numa grade
  de 5 por linha, no máximo 4 linhas (20 cards por página)**, com **paginação**
  (‹ Anterior / Próxima › e indicador “Página X de Y · A–B de N”). Cada card traz nome,
  versão/tamanho, status **Ativo/Desativado**, descrição curta e botões compactos
  **Ativar/Desativar**, **⚙ Opções** (quando há `settings.html`) e **↻ Recarregar**;
  a janela tem ainda **Mostrar Sidebar 2026**, “Sempre no topo”, abrir pasta de gadgets
  e fechar. As mudanças aparecem na hora no gerenciador e nas janelas.
- **Sempre no topo começa desativado** (padrão `topMost: false`); ative em
  Bandeja → Sempre no topo, no menu de botão direito ou no gerenciador.
- **Na primeira execução** (sem `host.json`), o **único gadget ativo é o BigClock**;
  AcumWeather, Clima TV, Novo Calendário e Relógio & Data começam desativados e podem
  ser ativados em Bandeja → Gadgets (ou no gerenciador).
- **Bandeja:** ícone com menu Mostrar/ocultar Sidebar (mostra/oculta todas as janelas
  ativas), **Gadgets** (submenu com checkboxes para ativar/desativar cada gadget
  instalado), Sempre no topo, **Mostrar ícone na bandeja** (desmarque para ocultar o
  ícone da bandeja), abrir pasta de gadgets, recarregar e sair. Duplo clique
  mostra/oculta.
- **Sem ícone na bandeja:** para reabrir as janelas ocultas, execute o `sidebar2026.exe`
  novamente (o app é instância única; a segunda execução mostra as janelas e reativa o
  ícone da bandeja).
- **Posições independentes** (`positions` por id), “sempre no topo”, preferência da
  bandeja e a lista de gadgets fechados (`hidden`) ficam em
  `%LOCALAPPDATA%\Sidebar2026\host.json`. O tamanho de cada janela é calculado pelo
  próprio gadget.
- Dados dos gadgets ficam em `%LOCALAPPDATA%\Sidebar2026\WebView2` (localStorage).
- Log de eventos de configurações em `%LOCALAPPDATA%\Sidebar2026\log.txt`.

Para depurar com Chrome DevTools, defina `SIDEBAR2026_REMOTE_DEBUG=9222` antes de
executar e abra `http://127.0.0.1:9222/json`.

## Releases (downloads)

Em https://github.com/vaminc/sidebar2026/releases :

- **sidebar2026.exe** — executável principal (para rodar avulso precisa das DLLs do
  WebView2, da pasta `ui/` e de `gadgets/` ao lado; veja `dist/`).
- **sidebar2026-portable.zip** — pacote portátil completo (`dist/`: exe + DLLs do
  WebView2 + `ui/` + `gadgets/`), pronto para extrair e executar.
- **acumweather.zip**, **bigclock.zip**, **climatv.zip**, **novo_calendario.zip**,
  **relogio.zip** — cada gadget separadamente (extraia e copie a pasta para `gadgets/`
  do Sidebar 2026; recarregue com `↻` ou reinicie o app).

## Instalar / reinstalar

```powershell
cd sidebar2026
powershell -ExecutionPolicy Bypass -File .\install.ps1
```

O `install.ps1`:
1. fecha uma instância em execução;
2. recompila (`build.ps1`) e copia `dist\` para `%LOCALAPPDATA%\Programs\Sidebar2026`
   (instalação por usuário, não precisa de administrador);
3. cria atalho no **Menu Iniciar** e na **Inicialização do Windows** (`Startup`);
4. inicia o `sidebar2026.exe` instalado.

Opções: `-InstallDir <pasta>`, `-SkipBuild`, `-NoStart`, `-NoStartup`.
Os gadgets (`climatv`, `relogio`) vão juntos na pasta `gadgets\` da instalação.
Para adicionar/remover um gadget, copie/remova a pasta em
`%LOCALAPPDATA%\Programs\Sidebar2026\gadgets` e clique em ⟳ no app.

Desinstalar:

```powershell
powershell -ExecutionPolicy Bypass -File .\uninstall.ps1
# apaga também dados/configurações do usuário:
powershell -ExecutionPolicy Bypass -File .\uninstall.ps1 -PurgeData
```

## Como funciona

1. O host WinForms cria um ambiente WebView2 compartilhado e mapeia a pasta `dist/` no
   domínio virtual `https://app.local/` (`ui/shell.html`, `gadgets/<id>/...`).
2. Para cada pasta em `gadgets/` com `gadget.json`, o host cria uma janela transparente
   própria (`GadgetForm`) com seu WebView2 carregando `ui/shell.html?id=<gadgetId>`.
3. O shell em modo janela única pede `getGadget` ao host, recebe o manifesto e
   renderiza só aquele gadget num `<iframe>`, enviando depois a região arredondada do
   cartão (`setContentSize {width,height,regions}`).
4. Antes de qualquer página carregar, o host injeta `ui/system-shim.js` em todos os
   documentos. Em documentos dentro de `/gadgets/<id>/`, o shim cria
   `window.System.Gadget` e a compatibilidade `ActiveXObject`.
5. A comunicação usa `window.chrome.webview.postMessage` (host ↔ shell) e
   `postMessage` (shell ↔ iframe). Arrastar, ocultar, redimensionar e abrir opções
   afetam apenas a janela do gadget que enviou a mensagem.

### Mensagens host ↔ shell (por janela de gadget)

| Mensagem (JS → host) | Efeito |
|---|---|
| `getGadget {id}` | host responde `{type:'gadget', gadget:{...}}` com o manifesto daquele gadget |
| `dragStart` / `dragMove` / `dragEnd` | arraste: o shell envia `screenX/screenY` do ponteiro (`pointermove`, inclusive sobre os iframes) e o host move **somente a janela deste gadget**; ao soltar, salva `positions[id]` |
| `openSettings {gadgetId,url}` | abre a janela de Opções com `settings.html`; ao fechar, o host avisa o gadget (`settingsClosed`) |
| `hideGadget {gadgetId}` | oculta o gadget; reative em Bandeja → Gadgets |
| `setContentSize {width,height,regions}` | (shell → host) redimensiona esta janela e recorta a região arredondada do cartão (transparência + hit-test) |
| `setViewSize {width,height}` | (gadget iframe → shell) pede outro tamanho de exibição; o shell redimensiona o iframe e a janela do host (ex.: AcumWeather Mínimo/Estendido) |
| `toggleView` | (shell → gadget iframe) aciona o botão —/□ da barra de menu do gadget |
| `viewState {compact}` | (gadget iframe → shell) mantém o ícone da barra sincronizado (— Minimizar / □ Maximizar) |

## Formato de um gadget

Cada gadget é uma pasta em `gadgets/` com um `gadget.json`:

```json
{
  "id": "climatv",
  "name": "Clima TV",
  "version": "2.0.0",
  "author": "Clima TV",
  "description": "Clima atual e previsão de 4 dias.",
  "entry": "index.html",
  "settings": "settings.html",
  "width": 300,
  "height": 232
}
```

- `entry` é a página HTML principal, carregada em `https://app.local/gadgets/<pasta>/`.
- `width`/`height` definem o tamanho do iframe (o gadget deve usar esse tamanho).
- `settings` é a página de opções (opcional). O gadget deve definir
  `System.Gadget.settingsUI = 'settings.html'` e pode abrir as opções com
  `System.Gadget.openSettings()` (o Clima TV exibe uma engrenagem ⚙ no próprio cartão).
- O `id` e a pasta devem coincidir (é a pasta na URL que define o namespace de
  armazenamento do shim).

## API disponível para os gadgets

### Moderna (recomendada)

- `fetch`, `Intl`, `localStorage`, ES modules, `async/await`, CSS grid/flex/gradientes,
  `backdrop-filter`, emojis coloridos etc. (Chromium do WebView2).
- `System.Gadget.openSettings()` para abrir as opções pelo próprio gadget.
- **Transparência de fundo/borda** (para qualquer gadget WebView2):
  ```js
  // valores em % de transparência: 0 = opaco (padrão), 100 = invisível
  window.sbApplyTransparency({ fundo: 60, borda: 40 });   // ou (60, 40) ou (60)
  System.Gadget.setTransparency({ fundo: 60, borda: 40 }); // mesma função no shim
  System.Gadget.getTransparency();        // -> { fundo, borda }
  ```
  A função grava `transpFundo` e `transpBorda` em `System.Gadget.Settings`
  (`sb2026:<id>:transpFundo/Borda`), reaplica automaticamente ao carregar o gadget e
  após OK nas Opções (`settingsClosed` com commit), e publica no `<html>` as variáveis
  CSS `--sb-bg-alpha` (1 = fundo normal, 0 = invisível) e `--sb-border-alpha`
  (0,55 = borda normal, 0 = invisível). O `.card` do gadget usa essas variáveis:
  `rgba(..., var(--sb-bg-alpha, 1))` no gradiente e
  `rgba(96,165,250, var(--sb-border-alpha, .55))` na borda, sobre uma base escura
  `#070d18` no `html, body`.
  Além disso, a transparência do **fundo** também envia `setWindowOpacity` ao shell/host,
  que aplica **`Form.Opacity = 1 − 0,40 × fundo/100`** na janela do gadget WebView2
  (fundo 100% → janela 60% opaca): o desktop aparece de verdade atrás do cartão
  (efeito translúcido real, janela em camadas); a transparência da **borda** é só CSS.
  Para alfa por pixel (só os glifos, sem retângulo translúcido) continua valendo o
  BigClock nativo.

### Compatibilidade `System.Gadget`

| Membro | Comportamento no Sidebar 2026 |
|---|---|
| `Settings.read(key)` / `Settings.write(key, value)` | valores string em `localStorage` com prefixo `sb2026:<id>:` |
| `settingsUI` | propriedade reativa; registra a URL para `openSettings()` |
| `onSettingsClosed(event)` | chamado no gadget com `{closeAction, Action:{commit,cancel}}` após OK/Cancelar |
| `onSettingsClosing(event)` | chamado na **página de settings** ao clicar OK/Cancelar do host; grave só quando `event.closeAction === event.Action.commit` |
| `openSettings()` | abre a janela de Opções |
| `setTransparency({fundo,borda})` / `getTransparency()` / `applyTransparency(fundo,borda)` | transparência do fundo/borda (0–100%) via variáveis CSS `--sb-bg-alpha` / `--sb-border-alpha`; persiste `transpFundo`/`transpBorda` |
| `path`, `docked`, `onDock`, `onUndock`, `onShow`, `onHide`, `beginTransition`, `endTransition`, `Flyout` | presentes (stubs; dock/flyout ainda não têm UI nativa) |

### Compatibilidade legada

- `new ActiveXObject('MSXML2.DOMDocument.3.0')` / `Microsoft.XMLDOM`: emula
  `load(url)` com XHR síncrono, `selectNodes`, `selectSingleNode`, `getAttribute`,
  `parseError.errorCode`. `Node.prototype.selectNodes` também está disponível.
  Observação: a origem do host é `https://app.local`; requisições `http://` podem ser
  bloqueadas por *mixed content* no Chromium — prefira `https://` nos gadgets novos.
- Outros ActiveX/COM (WMI, FSO etc.) não são expostos por segurança.

## Criar um gadget novo

> Guia completo com todas as funções, mensagens, `gadget.json`, transparência,
> configurações, `views` e exemplos de código: **[GADGETS.md](GADGETS.md)**.

1. Crie `gadgets/meugadget/` com `gadget.json` (id igual ao nome da pasta) e
   `index.html`.
2. Use o tamanho declarado em `width` × `height` (ex.: 300×232) no `html, body`.
3. Opcional: carregue `System.Gadget.Settings` (com fallback `localStorage`) e crie
   `settings.html` definindo `System.Gadget.onSettingsClosing`.
4. Se usar configurações, faça:
   ```js
   System.Gadget.settingsUI = 'settings.html';
   System.Gadget.onSettingsClosed = function (ev) {
     if (ev.closeAction !== ev.Action.commit) return;
     aplicarConfiguracoes();
     recarregarDados();
   };
   ```
5. Rode `build.ps1` (ou copie a pasta para `dist\gadgets\`) e clique em ⟳ na barra
   (ou reinicie o `sidebar2026.exe`).

### Exemplo mínimo (`gadgets/ola/index.html`)

```html
<!doctype html>
<meta charset="utf-8">
<style>
  body { margin:0; width:300px; height:100px; background:#0b1526; color:#eaf2ff;
         font-family:"Segoe UI",sans-serif; display:grid; place-items:center; }
</style>
<div id="t">Olá, Sidebar 2026!</div>
<script>
  document.getElementById('t').textContent =
    'Olá! Agora: ' + new Date().toLocaleTimeString('pt-BR');
</script>
```

## Gadgets incluídos

### Clima TV 2026 (`gadgets/climatv`) — 300×232

![Clima TV 2026](docs/img/gadget-climatv.png)

- Dados ao vivo da **Open-Meteo** (`fetch` HTTPS, sem chave), previsão de 4 dias.
- **27 capitais** brasileiras (26 estados + DF), `cities.js`.
- Unidade **°C/°F** (clique na temperatura ou em Opções) e atualização 5/10/15/30 min.
- Ícone do tempo atual grande (≈40% da largura) como marca d'água colorida (emoji) e
  previsão com ícones grandes; visual translúcido moderno com cantos arredondados.
- Opções em `settings.html` (engrenagem ⚙ no cartão → `System.Gadget.openSettings()`),
  gravadas via `System.Gadget.Settings` no OK — inclui **Transparência** do fundo e da
  borda (0–100%).
- Fallback offline determinístico se a rede falhar (indicador “demo”).

### AcumWeather (`gadgets/acumweather`) — 228×172 / 130×137

![AcumWeather — modo Estendido](docs/img/gadget-acumweather.png)

- Modelo moderno do antigo AcumWeather, com dois modos alternados pelo botão
  **— / □ da barra de menu do gadget**, pelo botão interno do cartão ou em Opções → Tamanho:
  - **Mínimo (130×137):** só o essencial — cidade, temperatura, ícone, condição e status.
  - **Estendido (228×172):** tudo disponível — cidade, temperatura, ícone, condição,
    máx/mín/sensação, **umidade e vento (km/h + direção)**, previsão de 4 dias, status e marca.
- Dados ao vivo da **Open-Meteo** (`fetch` HTTPS), 27 capitais, °C/°F, atualização
  5/10/15/30 min; fallback demo offline. O gadget envia `setViewSize` ao alternar o
  modo e a janela do host redimensiona mantendo a borda direita.
- Opções incluem **Transparência** do fundo e da borda (0–100%), usando a função
  compartilhada de transparência do shim.

### BigClock (`gadgets/bigclock`) — fonte regular, data à direita do relógio (mês 40,5% menor, ano girado 90°), tamanho 15%–100% (padrão 70%)

![BigClock — transparência real por pixel, com a barra de menu à direita](docs/img/gadget-bigclock.png)

![Opções do BigClock — pré-visualização da fonte, cores, tamanho e transparência](docs/img/bigclock-options.png)

- Relógio grande **somente com textos/números** (sem borda, sem cartão, sem ícones),
  desenhado **nativamente pelo host** numa janela em camadas com **alfa por pixel**
  (`UpdateLayeredWindow`): com **Fundo transparente (alfa)** ligado, só os textos/números
  aparecem sobre o desktop (hit-test apenas nos pixels dos glifos; o resto é
  clique-através). Desmarcando a opção, usa um fundo escuro sólido arredondado.
  (O manifesto traz `"native": "clock"`; o `gadget.json` é o mesmo para o gerenciador.)
- **20 fontes padrão do Windows**: Segoe UI, Arial, Arial Black, Calibri, Cambria,
  Candara, Comic Sans MS, Consolas, Constantia, Corbel, Courier New, Georgia, Impact,
  Lucida Console, Lucida Sans Unicode, Palatino Linotype, Tahoma, Times New Roman,
  Trebuchet MS e Verdana — sempre em peso **regular (sem negrito)**. O tamanho se
  ajusta para caber na largura.
- Cores independentes para **hora**, **minutos** e **segundos** (data em azul-claro),
  escolhidas em Opções com o seletor de cores do Windows.
- **Bloco de data** em 3 colunas, **sem separadores `|`**, alinhado pela **borda
  direita com o relógio** (mesmo com os segundos ocultos): o número do dia (ex.: `14`)
  é **grande, único**, e tanto ele quanto o ano girado 90° anti-horário ocupam
  exatamente a mesma altura das duas linhas (dia da semana + mês atual):
  ```
  14 | Segunda        ->    14  Segunda  ↕2026
  14 | Dezembro             14  Dezembro
  ```
  O **mês é 40,5% menor** que o texto do dia da semana (0,70 × 0,85 = 0,595 do tamanho;
  fonte regular). O `14` e o `2026`
  aparecem uma única vez cada, cobrindo as duas linhas. Com **Data** desmarcada fica só
  o ano girado (à direita do relógio); com **Ano** desmarcado fica `14  Segunda` /
  `14  Dezembro` sem a 3ª coluna; sem Data e sem Ano fica só o relógio.
- Em **Opções** (diálogo nativo), a fonte escolhida no combo é exibida na hora numa
  caixa **“Pré-visualização da fonte”** (`20:58:08  Segunda`) e só é aplicada ao
  relógio ao clicar em **OK** (Cancelar mantém a fonte atual). Também há: cores,
  mostrar/ocultar **Segundos**, **Data**,
  **Ano**, **Tamanho** (slider de **15% a 100%** da referência 100% = **900 px** de
  largura-base para ajuste da fonte; o **padrão inicial é 70%**), **Transparência**
  (slider de **0% a 100%** que aplica alfa global na janela em camadas — 0% opaco,
  100% quase invisível — salvo em `clock.transparency`) e **Fundo transparente
  (alfa)**. A janela em camadas é **justa ao conteúdo desenhado**: margem de apenas
  **1 px** em volta da tinta + sombras (o mesmo vale para a barra de menu, a 1 px à
  direita). O tamanho varia com a fonte e opções — Segoe UI: 70% com data e ano =
  **508×162** (sem segundos = 329×162); 100% = 725×230. A janela é reposicionada se
  ficar fora da tela. As opções ficam em `host.json` → `clock` (`scalePercent`,
  `sizeVersion`).
- **Posições estáveis:** cada dígito do relógio é desenhado numa **célula de largura
  fixa** (largura do maior dígito da fonte + célula fixa do `:`), então a largura total
  não muda quando os segundos/dígitos variam (ex.: `…:08` → `…:11`) e a data/ano não se
  desloca (mesmo em fontes proporcionais). A borda direita usada para alinhar a data é
  fixa (célula do último dígito + maior tinta à direita possível entre 0–9).
- Formato 24h, atualizado 5 vezes por segundo. Arrasta pelos números (ou pelo botão
  ⠿ da barra) e tem o mesmo menu de botão direito dos demais gadgets.
- Se as janelas não couberem empilhadas na vertical, o host distribui os gadgets
  padrão em colunas à esquerda.

### Novo Calendário (`gadgets/novo_calendario`) — nativo, alfa real

![Novo Calendário](docs/img/gadget-novo_calendario.png)

- Usa o **bloco de data do BigClock, sem a hora**: dia grande (`14`), dia da semana
  (`Segunda`), mês 40,5% menor (`Dezembro`) e ano girado 90° (`2026`), em fonte regular
  Segoe UI, escala 70%, mesmas cores e transparência real por pixel (janela em camadas).
- **Lista dos dias da semana** (`Segunda`, `Terça`, `Quarta`, `Quinta`, `Sexta`, `Sábado`,
  `Domingo`) na coluna central: o **dia atual (ativo)** fica em tamanho cheio e em
  destaque (branco); os **dias inativos ficam com 50% da largura** (fonte 50% menor),
  em azul-claro.
- O número do dia (`14`) à esquerda tem **70% da altura** da coluna e fica alinhado a
  **10% do topo**; o mês (`Dezembro`) fica **logo abaixo da data atual**, com a
  **largura dos 2 caracteres** do dia (`14`); o ano girado 90° (`2026`) à direita tem
  **50% da altura** e fica alinhado ao topo com **6 px**.
- **Cores:** dia da semana ativo em branco e **negrito**; dias inativos em **cinza
  escuro** (`#606672`); mês e ano em **cinza mais claro** (`#989EAA`); número do dia no
  azul da data do BigClock.
- Barra de menu à direita (mover, **opções**, recarregar, fechar). Em **Opções**
  (diálogo nativo):
  - **Fonte:** as 20 fontes padrão do Windows, com pré-visualização (aplicada só no OK);
  - **Cores** independentes para **Data** (número do dia), **Dia** (dia da semana ativo)
    e **Mês** (mês e ano) via seletor de cores do Windows — os dias inativos continuam
    em cinza `#606672`;
  - **Mostrar:** ocultar/exibir **Mês** e **Ano** (a janela se ajusta: sem ano a coluna
    rotacionada some; sem mês o texto abaixo da data some);
  - **Zoom de 15% a 100%** (padrão 70%);
  - **Transparência de 0% a 100%** (alfa global na janela em camadas: 0% opaco,
    100% quase invisível).
  Tudo fica salvo em `host.json` → `calendar` (`font`, `scalePercent`, `showMonth`,
  `showYear`, `colorDay`, `colorWeekday`, `colorMonth`, `transparency`); a janela se
  redimensiona na hora e é reposicionada se ficar fora da tela.
- Janela justa ao conteúdo (margem de 1 px): ~277×124 em Segoe UI 70% (dia ativo Segunda).

### Relógio & Data (`gadgets/relogio`) — 300×112

![Relógio & Data](docs/img/gadget-relogio.png)

- Hora local com segundos, data completa em português (`Intl.DateTimeFormat`),
  fuso horário e semana do ano.
- Opções (`settings.html`, engrenagem na barra): **Transparência** do fundo e da borda
  (0–100%), usando a função compartilhada de transparência do shim.

## Limitações / próximos passos

- Modo “atrás das janelas” (z-order abaixo das janelas normais) ainda não implementado;
  a janela hoje é transparente e fica no topo (ou flutuando, conforme posição salva).
- Os cantos arredondados da região de janela são recortados sem anti-aliasing (borda
  dura); dentro dos cartões o mouse funciona e fora deles é clique-através.
- `Flyout` e dock/undock do Sidebar clássico são stubs.
- O gerenciador lista, ativa/desativa, recarrega e abre opções dos gadgets instalados;
  instalar/remover ainda é copiando/removendo a pasta em `gadgets/` e reabrindo o app.
- Gadgets legados que dependem de ActiveX/COM além de XML não funcionam.
- Próximo passo natural: suporte a `gadget.xml`/ZIP `.gadget` (além de `gadget.json`),
  FLYOUT, reordenar gadgets e instalar gadgets por ZIP pela bandeja.
