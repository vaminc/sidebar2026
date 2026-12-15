# Sidebar 2026 — Guia para criar gadgets (`GADGETS.md`)

Este guia reúne **tudo o que um gadget precisa** para funcionar no Sidebar 2026:
estrutura de arquivos, `gadget.json`, ciclo de vida, API `System.Gadget`, funções de
transparência, mensagens com o shell/host, configurações, modos Mínimo/Estendido e
exemplos completos. Os gadgets incluídos (`gadgets/acumweather`, `gadgets/climatv`,
`gadgets/relogio`) são exemplos reais que podem ser copiados como base.

---

## 1. Como o gadget roda

- Cada gadget é uma pasta em `gadgets/<id>/` com um `gadget.json`.
- O host cria **uma janela WebView2 própria por gadget** carregando
  `https://app.local/ui/shell.html?id=<id>`, que coloca o gadget num `<iframe>`
  com origem `https://app.local/gadgets/<id>/`.
- O host injeta `ui/system-shim.js` **antes de qualquer script** em todos os
  documentos. Dentro de `/gadgets/<id>/`, o shim cria `window.System.Gadget`,
  `window.sbApplyTransparency` etc.
- A janela do gadget tem uma **barra de menu vertical à direita** do cartão
  (1 px de vão), oculta por padrão e exibida no hover: `⠿` mover, `⚙` opções,
  `↻` recarregar, `—/□` Mínimo/Estendido (se houver `views` no manifesto) e `✕` fechar.
- O gadget **não precisa** implementar arraste, fechar, opções nativas nem a barra;
  isso é do host/shell. O gadget só cuida do próprio HTML/CSS/JS.

---

## 2. Estrutura mínima

```
gadgets/meugadget/
├─ gadget.json        obrigatório
├─ index.html         página principal (entry)
├─ style.css          opcional
├─ app.js             opcional
├─ settings.html      opcional (configurações)
├─ settings.css       opcional
└─ settings.js        opcional
```

O `id` do manifesto **deve ser igual ao nome da pasta** (é a pasta na URL que define
o namespace de armazenamento do shim: `sb2026:<id>:`).

---

## 3. `gadget.json`

```json
{
  "id": "meugadget",
  "name": "Meu Gadget",
  "version": "1.0.0",
  "author": "Seu Nome",
  "description": "Descrição curta exibida no gerenciador.",
  "entry": "index.html",
  "settings": "settings.html",
  "width": 300,
  "height": 160
}
```

| Campo | Obrigatório | Descrição |
|---|---|---|
| `id` | sim | Mesmo nome da pasta; usado no `?id=` e no prefixo de `localStorage`. |
| `name` | sim | Nome exibido no gerenciador, bandeja e título da janela. |
| `version`, `author`, `description` | recomendado | Metadados do gerenciador. |
| `entry` | não (padrão `index.html`) | Página HTML principal do gadget. |
| `settings` | não | Página de opções (se o arquivo existir, a engrenagem ⚙ aparece). |
| `width`, `height` | sim | Tamanho do iframe/cartão em pixels (o gadget deve usar o mesmo tamanho no CSS). |
| `views` | não | Modos alternáveis pelo botão `—/□` da barra (veja seção 8). |
| `native` | não | `"clock"` = BigClock nativo em janela em camadas; `"calendar"` = Novo Calendário nativo (casos especiais desenhados pelo host, com alfa por pixel). |

### `views` (Mínimo / Estendido)

```json
"views": {
  "compact":  { "width": 130, "height": 137 },
  "expanded": { "width": 228, "height": 172 }
}
```

Quando `views` existe, o shell mostra o botão `—/□` na barra. O host/shell cuida do
ícone; o gadget precisa responder à mensagem `toggleView` e avisar o novo tamanho
(veja seção 8).

### Transparência e janela

- Para um gadget WebView2 normal, a janela é recortada pela **união de regiões
  arredondadas** (`Form.Region`): cartão (raio 16) + barra (raio 9). O que fica fora
  do cartão é transparente e clique-através.
- Use `html, body { background: #070d18; }` como base escura sob o cartão (evita o
  branco padrão do WebView2) e `rgba(...)` no `.card` para a transparência de fundo.
- O cartão ocupa exatamente `width × height`; a janela do host tem
  `width + 45` por `height + 16` (8 px de padding em volta + 1 px de vão + 28 px da
  barra à direita).

---

## 4. API `System.Gadget` (fornecida pelo shim)

Disponível em qualquer documento dentro de `/gadgets/<id>/` (gadget e `settings.html`).

| Membro | Descrição |
|---|---|
| `System.Gadget.Settings.read(key)` | Lê string de `localStorage` com prefixo `sb2026:<id>:`. Retorna `null` se não existir. |
| `System.Gadget.Settings.write(key, value)` | Grava `'' + value` em `localStorage` (`sb2026:<id>:<key>`) e avisa o host (`settingChanged`). |
| `System.Gadget.settingsUI = 'settings.html'` | Propriedade reativa: registra a URL das opções e mostra a engrenagem na barra. |
| `System.Gadget.openSettings()` | Abre a janela de Opções do gadget (`settingsUI`). |
| `System.Gadget.onSettingsClosing(ev)` | Definido **na página de settings**. O host chama ao clicar OK/Cancelar: `ev.closeAction` é `'commit'` ou `'cancel'`; `ev.Action = {commit:'commit', cancel:'cancel'}`. Grave só quando `ev.closeAction === ev.Action.commit`. |
| `System.Gadget.onSettingsClosed(ev)` | Definido **no gadget**. Chamado quando as Opções fecham, com `{closeAction, Action:{commit,cancel}}`. Use para reler configurações e atualizar a UI. |
| `System.Gadget.setTransparency({fundo, borda})` | Aplica transparência (0–100%) e persiste `transpFundo`/`transpBorda`. Também aceita `setTransparency(fundo, borda)` ou um número. |
| `System.Gadget.applyTransparency(fundo, borda)` | Mesma coisa que `setTransparency`. |
| `System.Gadget.getTransparency()` | Retorna `{fundo, borda}` (0–100%). |
| `System.Gadget.applyStoredTransparency()` | Reaplica os valores salvos (chamado automaticamente ao carregar e após OK). |
| `System.Gadget.path` | `/gadgets/<id>/`. |
| `System.Gadget.docked`, `onDock`, `onUndock`, `onShow`, `onHide`, `beginTransition`, `endTransition`, `Flyout` | Presentes como stubs de compatibilidade (dock/flyout sem UI nativa). |

### Funções globais do shim

```js
// % de transparência: 0 = opaco (padrão), 100 = invisível/transparente
window.sbApplyTransparency({ fundo: 60, borda: 40 });
window.sbApplyTransparency(60, 40);      // equivalente
window.sbApplyTransparency(60);          // mesmo valor para fundo e borda
window.sbGetTransparency();              // -> { fundo: 60, borda: 40 }
```

### Compatibilidade legada

- `new ActiveXObject('MSXML2.DOMDocument.3.0')` / `Microsoft.XMLDOM`: `load(url)`
  (XHR síncrono), `selectNodes`, `selectSingleNode`, `getAttribute`,
  `parseError.errorCode`. `Node.prototype.selectNodes` também existe.
- Outros ActiveX/COM (WMI, FSO etc.) não são expostos.
- A origem é `https://app.local`: requisições `http://` podem ser bloqueadas por
  *mixed content* — use `https://` (ex.: Open-Meteo).
- `System.Gadget.Settings` usa `localStorage`; faça fallback para `localStorage`
  próprio quando o gadget for aberto fora do host.

---

## 5. Transparência de fundo e borda (WebView2)

A transparência é controlada por variáveis CSS publicadas no `<html>`:

| Variável CSS | Significado |
|---|---|
| `--sb-bg-alpha` | `1` = fundo normal/opaco; `0` = fundo invisível. |
| `--sb-border-alpha` | `0.55` = borda normal; `0` = borda invisível. |
| `--sb-transp-fundo` / `--sb-transp-borda` | Valores em `%` (0–100) para exibição. |

O CSS do cartão deve usar as variáveis com fallback:

```css
html, body {
  margin: 0;
  width: 300px;
  height: 160px;
  background: #070d18;              /* base escura sob o cartão */
  overflow: hidden;
}

.card {
  width: 100%;
  height: 100%;
  border-radius: 16px;
  border: 1px solid rgba(96, 165, 250, var(--sb-border-alpha, .55));
  background: linear-gradient(
    160deg,
    rgba(15, 30, 54, var(--sb-bg-alpha, 1)) 0%,
    rgba(10, 20, 37, var(--sb-bg-alpha, 1)) 55%,
    rgba(7, 13, 24, var(--sb-bg-alpha, 1)) 100%
  );
}
```

O que acontece ao chamar `setTransparency` / salvar em Opções:

1. `transpFundo` e `transpBorda` são gravados em `System.Gadget.Settings`.
2. As variáveis CSS acima são atualizadas imediatamente.
3. O shim envia `setWindowOpacity` ao shell/host; o host aplica
   **`Form.Opacity = 1 − 0,40 × fundo/100`** na janela WebView2 (fundo 100% →
   janela 60% opaca), então o **desktop aparece de verdade atrás do cartão**
   (janela em camadas). A transparência da **borda** é só CSS.
4. Ao recarregar o gadget ou após **OK** nas Opções (`settingsClosed` commit), o
   shim reaplica os valores salvos automaticamente.

> Para alfa por pixel (só os glifos sobre o desktop, sem retângulo translúcido) o
> recurso existe apenas no gadget nativo **BigClock** (`"native": "clock"`), que é
> desenhado pelo host com `UpdateLayeredWindow`.

---

## 6. Mensagens entre gadget, shell e host

O gadget (iframe) fala com o shell via `window.parent.postMessage(msg, '*')` usando
`msg.source = 'sidebar2026'`. O shim já expõe `System.Gadget` para o mais comum.

### Gadget → shell/host

| Mensagem (`source:'sidebar2026'`) | Efeito |
|---|---|
| `{type:'setViewSize', width, height}` | Pede outro tamanho de exibição (ex.: Mínimo 130×137 ↔ Estendido 228×172). O shell redimensiona o iframe e a janela do host. Limites: largura 80–800, altura 60–800. |
| `{type:'viewState', gadgetId, compact:true/false}` | Sincroniza o ícone `—`/`□` da barra com o estado Mínimo/Estendido. |
| `{type:'openSettings', gadgetId, url?}` | Abre a janela de Opções (o shim já envia ao chamar `System.Gadget.openSettings()`). |
| `{type:'settingsUI', gadgetId, url}` | Interno do shim ao definir `System.Gadget.settingsUI`. |
| `{type:'contextMenu'}` | Abre o menu de contexto do host (o shim envia no botão direito). |
| `{type:'settingChanged', gadgetId, key, value}` | Aviso interno do shim em `Settings.write` (o host ignora; a gravação é via `localStorage`). |
| `{type:'setWindowOpacity', opacity}` | Interno da transparência (o shell repassa ao host). |

### Shell/host → gadget

Mensagens chegam com `ev.data.source === 'sidebar2026-host'`:

| Mensagem | Quando / o que fazer |
|---|---|
| `{type:'toggleView'}` | Usuário clicou `—`/`□` na barra de menu. Alterne compacto/estendido, chame `setViewSize` e envie `viewState`. |
| `{type:'settingsClosed', gadgetId, closeAction:'commit'\|'cancel'}` | Opções fecharam. O shim chama `System.Gadget.onSettingsClosed(ev)` e, se `commit`, reaplica a transparência salva. |
| `{type:'settingsClosing', closeAction}` | Compatibilidade; o shim também repassa para `onSettingsClosing` na página de settings. |

### Interno shell ↔ host (não usado diretamente pelo gadget)

`getGadget`, `dragStart/dragMove/dragEnd`, `hideGadget`, `setContentSize`
(regiões arredondadas do cartão + barra), `gadget` (manifesto).

---

## 7. Configurações (`settings.html` + `settings.js`)

O host abre `settings.html` numa janela WebView2 com o shim injetado e os botões
nativos **OK** / **Cancelar** (o OK chama `onSettingsClosing` com `closeAction:'commit'`).
O gadget é avisado depois via `onSettingsClosed`.

### `settings.html` (exemplo)

```html
<!doctype html>
<html lang="pt-BR">
<head>
  <meta charset="utf-8">
  <title>Meu Gadget — Opções</title>
  <link rel="stylesheet" href="settings.css">
</head>
<body>
  <h1>Meu Gadget</h1>
  <div class="row">
    <label class="lbl" for="cidade">Cidade</label>
    <select id="cidade"></select>
  </div>
  <div class="row">
    <span class="lbl">Transparência (0% opaco — 100% transparente)</span>
    <div class="transp-grid">
      <label class="transp-item" for="transpFundo">
        <span>Fundo <b id="transpFundoVal">0%</b></span>
        <input type="range" id="transpFundo" min="0" max="100" step="5" value="0">
      </label>
      <label class="transp-item" for="transpBorda">
        <span>Borda <b id="transpBordaVal">0%</b></span>
        <input type="range" id="transpBorda" min="0" max="100" step="5" value="0">
      </label>
    </div>
  </div>
  <button id="btnSave" type="button">Salvar</button>
  <script src="settings.js"></script>
</body>
</html>
```

### `settings.js` (padrão com fallback e commit)

```js
(function () {
  'use strict';
  const PREFIX = 'meugadget.'; // fallback fora do host

  function sysSettings() {
    try { return (window.System && System.Gadget && System.Gadget.Settings) ? System.Gadget.Settings : null; }
    catch (e) { return null; }
  }
  function readSetting(key, def) {
    let v = null;
    const s = sysSettings();
    if (s) { try { v = s.read(key); } catch (e) {} }
    if (v === null || v === undefined || v === '') {
      try { v = window.localStorage.getItem(PREFIX + key); } catch (e) {}
    }
    return (v === null || v === undefined || v === '') ? def : v;
  }
  function writeSetting(key, value) {
    const s = sysSettings();
    if (s) { try { s.write(key, '' + value); } catch (e) {} }
    try { window.localStorage.setItem(PREFIX + key, '' + value); } catch (e) {}
  }
  function clampPct(v) { const n = parseInt(v, 10); return isNaN(n) ? 0 : Math.max(0, Math.min(100, n)); }

  function persist() {
    const tf = document.getElementById('transpFundo');
    const tb = document.getElementById('transpBorda');
    writeSetting('transpFundo', clampPct(tf ? tf.value : 0));
    writeSetting('transpBorda', clampPct(tb ? tb.value : 0));
    // ... grave aqui as demais configurações (cidade, unidade etc.)
  }

  function init() {
    const tf = document.getElementById('transpFundo');
    const tb = document.getElementById('transpBorda');
    const vf = document.getElementById('transpFundoVal');
    const vb = document.getElementById('transpBordaVal');
    function sync(el, out) { if (out) out.textContent = el.value + '%'; }
    if (tf) { tf.value = String(clampPct(readSetting('transpFundo', '0'))); tf.addEventListener('input', () => sync(tf, vf)); sync(tf, vf); }
    if (tb) { tb.value = String(clampPct(readSetting('transpBorda', '0'))); tb.addEventListener('input', () => sync(tb, vb)); sync(tb, vb); }

    if (window.System && System.Gadget) {
      System.Gadget.onSettingsClosing = function (ev) {
        const commit = ev && (ev.closeAction === 'commit' || (ev.Action && ev.closeAction === ev.Action.commit));
        if (!commit) return;            // Cancelar não grava nada
        persist();
      };
    } else {
      const btn = document.getElementById('btnSave'); // modo standalone no navegador
      if (btn) { btn.style.display = 'inline-block'; btn.addEventListener('click', () => { persist(); btn.textContent = 'Salvo!'; }); }
    }
  }

  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init);
  else init();
})();
```

No gadget (`app.js`), ao usar configurações:

```js
System.Gadget.settingsUI = 'settings.html';
System.Gadget.onSettingsClosed = function (ev) {
  if (ev.closeAction !== ev.Action.commit) return;
  aplicarConfiguracoes();   // reler via System.Gadget.Settings.read(...)
  recarregarDados();
};
```

> A transparência já é reaplicada automaticamente pelo shim no `settingsClosed`
> commit — desde que as chaves sejam `transpFundo` e `transpBorda`.

---

## 8. Modos Mínimo / Estendido (`views`)

`gadget.json`:

```json
{
  "id": "meugadget",
  "name": "Meu Gadget",
  "width": 228,
  "height": 172,
  "views": {
    "compact":  { "width": 130, "height": 137 },
    "expanded": { "width": 228, "height": 172 }
  }
}
```

No `app.js`:

```js
const SIZES = {
  compact:  { width: 130, height: 137 },
  expanded: { width: 228, height: 172 }
};
let compact = false;

function applyView() {
  const sz = compact ? SIZES.compact : SIZES.expanded;
  document.documentElement.classList.toggle('compact', compact);
  parent.postMessage({ source: 'sidebar2026', type: 'setViewSize', width: sz.width, height: sz.height }, '*');
  parent.postMessage({ source: 'sidebar2026', type: 'viewState', gadgetId: 'meugadget', compact: compact }, '*');
}

function toggleView() { compact = !compact; applyView(); }

window.addEventListener('message', function (ev) {
  const d = ev.data;
  if (d && d.source === 'sidebar2026-host' && d.type === 'toggleView') toggleView();
});

// ao iniciar (após ler a configuração 'size', por exemplo)
applyView();
```

O CSS deve se adaptar ao modo (ex.: `html.compact .detalhes { display: none; }`) e usar
`width: 100%; height: 100%;` no `html, body` para acompanhar o novo tamanho.

---

## 9. Exemplo completo mínimo (`gadgets/ola`)

**`gadgets/ola/gadget.json`**

```json
{
  "id": "ola",
  "name": "Olá",
  "version": "1.0.0",
  "author": "Você",
  "description": "Exemplo mínimo de gadget.",
  "entry": "index.html",
  "width": 300,
  "height": 110
}
```

**`gadgets/ola/index.html`**

```html
<!doctype html>
<html lang="pt-BR">
<head>
  <meta charset="utf-8">
  <title>Olá</title>
  <style>
    * { box-sizing: border-box; }
    html, body {
      margin: 0; padding: 0; width: 100%; height: 100%;
      background: #070d18; overflow: hidden;              /* base escura */
      font-family: "Segoe UI", system-ui, sans-serif;
    }
    .card {
      width: 100%; height: 100%; padding: 14px; border-radius: 16px;
      border: 1px solid rgba(96, 165, 250, var(--sb-border-alpha, .55));
      background: linear-gradient(160deg,
        rgba(15, 30, 54, var(--sb-bg-alpha, 1)) 0%,
        rgba(10, 20, 37, var(--sb-bg-alpha, 1)) 55%,
        rgba(7, 13, 24, var(--sb-bg-alpha, 1)) 100%);
      color: #eaf2ff; display: flex; flex-direction: column; justify-content: center;
    }
    #hora { font-size: 28px; font-weight: 600; color: #f4f8ff; }
    #data { font-size: 12px; color: #9fc0ff; margin-top: 4px; }
  </style>
</head>
<body>
  <div class="card">
    <div id="hora">--:--:--</div>
    <div id="data">—</div>
  </div>
  <script>
    function tick() {
      const d = new Date();
      document.getElementById('hora').textContent = d.toLocaleTimeString('pt-BR');
      document.getElementById('data').textContent = d.toLocaleDateString('pt-BR', {
        weekday: 'long', day: 'numeric', month: 'long', year: 'numeric'
      });
    }
    tick();
    setInterval(tick, 1000);
  </script>
</body>
</html>
```

Para testar:

```powershell
cd sidebar2026
powershell -ExecutionPolicy Bypass -File .\build.ps1
.\dist\sidebar2026.exe
```

O gadget aparece automaticamente na bandeja/gerenciador; use `↻` na barra para
recarregar após editar os arquivos (ou reinicie o app).

---

## 10. Depuração e localStorage

- **DevTools/Chrome:** defina `SIDEBAR2026_REMOTE_DEBUG=9222` antes de executar o
  `sidebar2026.exe` e abra `http://127.0.0.1:9222/json`. Cada janela de gadget
  aparece como `https://app.local/ui/shell.html?id=<id>`; o gadget é o
  `iframe.gadget-frame` (mesma origem).
- **Dados do gadget:** `localStorage` com prefixo `sb2026:<id>:<chave>` (o shim e o
  `Settings` usam esse namespace). A origem é `https://app.local`.
- **Configurações do host:** `%LOCALAPPDATA%\Sidebar2026\host.json`; log em
  `%LOCALAPPDATA%\Sidebar2026\log.txt`.
- **Console do gadget:** erros de JS aparecem no DevTools do WebView2 da janela do
  gadget; exceções do host vão para o `log.txt`.
- O botão direito dentro do gadget abre o menu de contexto do host (o shim já
  intercepta `contextmenu`).

---

## 11. Checklist para um gadget novo

- [ ] Pasta `gadgets/<id>/` com `gadget.json` e `id` igual à pasta.
- [ ] `width`/`height` do manifesto iguais ao tamanho do `html, body`.
- [ ] `html, body` com base escura `#070d18` (ou transparente sobre ela) e `overflow: hidden`.
- [ ] Cartão com `border-radius: 16px` e, se quiser transparência ajustável, usar as
      variáveis `--sb-bg-alpha` / `--sb-border-alpha`.
- [ ] Se usar opções: `settings.html` + `System.Gadget.settingsUI = 'settings.html'`,
      gravar no `onSettingsClosing` **somente** se `closeAction === commit`, e reler no
      `onSettingsClosed`.
- [ ] Se usar transparência ajustável: sliders gravando `transpFundo` / `transpBorda`
      (0–100%) e as variáveis CSS no `.card`.
- [ ] Se usar `views`: tratar `toggleView`, chamar `setViewSize` e `viewState`.
- [ ] Rede somente via `https://` (ex.: Open-Meteo); nunca `http://`.
- [ ] Rodar `build.ps1`, recarregar com `↻` e testar hover/arraste/opções.
