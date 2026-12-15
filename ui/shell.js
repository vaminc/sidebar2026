(function () {
  'use strict';

  var webview = window.chrome && window.chrome.webview;
  var listEl = document.getElementById('gadgetList');

  /* Janela dedicada a um único gadget: shell.html?id=<gadgetId>. */
  var SINGLE_ID = '';
  try { SINGLE_ID = new URLSearchParams(window.location.search).get('id') || ''; } catch (e) { SINGLE_ID = ''; }

  var gadgets = [];
  var frames = {};
  var settingsUrls = {};
  var gearButtons = {};
  var viewButtons = {};

  function dpr() { return window.devicePixelRatio || 1; }

  function post(msg) {
    if (webview) {
      try { webview.postMessage(msg); } catch (e) {}
    }
  }

  function findGadget(id) {
    for (var i = 0; i < gadgets.length; i++) {
      if (gadgets[i].id === id) return gadgets[i];
    }
    return null;
  }

  function openSettings(g) {
    if (!g) return;
    var url = settingsUrls[g.id] || (g.hasSettings ? g.base + 'settings.html' : '');
    if (!url) return;
    post({ type: 'openSettings', gadgetId: g.id, url: url });
  }

  function reloadGadget(id) {
    var f = frames[id];
    if (!f) return;
    try { f.contentWindow.location.reload(); } catch (e) { try { f.src = f.src; } catch (e2) {} }
  }

  function closeGadget(id) {
    post({ type: 'hideGadget', gadgetId: id });
  }

  /* pede ao gadget para alternar Mínimo <-> Estendido (botão na barra de menu) */
  function toggleGadgetView(id) {
    var f = frames[id];
    if (f && f.contentWindow) {
      try { f.contentWindow.postMessage({ source: 'sidebar2026-host', type: 'toggleView' }, '*'); } catch (e) {}
    }
  }

  function setViewButton(id, compact) {
    var b = viewButtons[id];
    if (!b) return;
    b.innerHTML = viewSvg(compact);
    b.title = compact ? 'Maximizar (Estendido)' : 'Minimizar (Mínimo)';
    b.setAttribute('aria-label', b.title);
  }

  /* ícones amigáveis: — (minimizar) e □ (maximizar/expandir), estilo controles de janela */
  function viewSvg(compact) {
    if (compact) {
      return '<svg viewBox="0 0 16 16" width="13" height="13" aria-hidden="true">' +
        '<rect x="3.2" y="3.2" width="9.6" height="9.6" rx="1.6" fill="none" stroke="currentColor" stroke-width="1.7"/>' +
        '</svg>';
    }
    return '<svg viewBox="0 0 16 16" width="13" height="13" aria-hidden="true">' +
      '<path d="M3.2 8h9.6" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round"/>' +
      '</svg>';
  }

  function makeToolButton(cls, title, text, handler) {
    var b = document.createElement('button');
    b.type = 'button';
    b.className = 'tool-btn ' + cls;
    b.title = title;
    b.setAttribute('aria-label', title);
    b.textContent = text;
    b.addEventListener('click', function (ev) {
      ev.preventDefault();
      ev.stopPropagation();
      handler();
    });
    return b;
  }

  /* ---------- mover a janela: pointer capture + mensagens ao host ---------- */
  function startDragSession(handle, ev) {
    if (ev.button !== 0 && ev.pointerType === 'mouse') return;
    ev.preventDefault();
    ev.stopPropagation();

    var session = { pointerId: ev.pointerId, ended: false };
    var bindings = [];

    function add(target, type, fn) {
      try { target.addEventListener(type, fn, true); bindings.push([target, type, fn]); } catch (e) {}
    }

    function move(e) {
      if (session.ended) return;
      if (e.pointerId !== undefined && session.pointerId !== undefined && e.pointerId !== session.pointerId) return;
      post({
        type: 'dragMove',
        screenX: Math.round(e.screenX * dpr()),
        screenY: Math.round(e.screenY * dpr())
      });
    }

    function end(e) {
      if (session.ended) return;
      if (e && e.pointerId !== undefined && session.pointerId !== undefined && e.pointerId !== session.pointerId) return;
      session.ended = true;
      for (var i = 0; i < bindings.length; i++) {
        try { bindings[i][0].removeEventListener(bindings[i][1], bindings[i][2], true); } catch (e2) {}
      }
      try {
        if (handle.hasPointerCapture && handle.hasPointerCapture(session.pointerId)) {
          handle.releasePointerCapture(session.pointerId);
        }
      } catch (e3) {}
      post({ type: 'dragEnd' });
    }

    /* além da janela do shell, escuta os iframes dos gadgets (o ponteiro pode
       ficar sobre o iframe enquanto a janela acompanha o cursor) */
    var wins = [window];
    var frames = document.querySelectorAll('iframe.gadget-frame');
    for (var i = 0; i < frames.length; i++) {
      try { if (frames[i].contentWindow) wins.push(frames[i].contentWindow); } catch (e4) {}
    }
    for (var j = 0; j < wins.length; j++) {
      var w = wins[j];
      add(w, 'pointermove', move);
      add(w, 'pointerup', end);
      add(w, 'pointercancel', end);
      add(w, 'mouseup', end);
    }

    try { handle.setPointerCapture(ev.pointerId); } catch (e5) {}
    post({
      type: 'dragStart',
      screenX: Math.round(ev.screenX * dpr()),
      screenY: Math.round(ev.screenY * dpr())
    });
  }

  function buildSlot(g) {
    var slot = document.createElement('section');
    slot.className = 'gadget-slot';
    slot.dataset.id = g.id;

    var frame = document.createElement('iframe');
    frame.className = 'gadget-frame';
    frame.setAttribute('title', g.name || g.id);
    frame.setAttribute('width', g.width || 300);
    frame.setAttribute('height', g.height || 220);
    frame.style.width = (g.width || 300) + 'px';
    frame.style.height = (g.height || 220) + 'px';
    frame.src = g.base + (g.entry || 'index.html');

    /* barra de controles do gadget (aparece no hover, dentro do cartão) */
    var tools = document.createElement('div');
    tools.className = 'slot-tools';

    var btnMove = makeToolButton('btn-move', 'Segure e arraste para mover a janela', '⠿', function () {});
    btnMove.addEventListener('pointerdown', function (ev) {
      startDragSession(btnMove, ev);
    });

    var btnSettings = makeToolButton('btn-settings', 'Opções do gadget', '⚙', function () {
      openSettings(g);
    });
    btnSettings.style.display = g.hasSettings ? '' : 'none';

    var btnReload = makeToolButton('btn-reload', 'Recarregar gadget', '↻', function () {
      reloadGadget(g.id);
    });

    var btnView = makeToolButton('btn-view', 'Minimizar (Mínimo)', '', function () {
      toggleGadgetView(g.id);
    });
    btnView.innerHTML = viewSvg(false);
    btnView.style.display = g.hasViews ? '' : 'none';

    var btnClose = makeToolButton('btn-close', 'Fechar gadget (reativar em Bandeja → Gadgets)', '✕', function () {
      closeGadget(g.id);
    });

    tools.appendChild(btnMove);
    tools.appendChild(btnSettings);
    tools.appendChild(btnReload);
    tools.appendChild(btnView);
    tools.appendChild(btnClose);

    frames[g.id] = frame;
    gearButtons[g.id] = btnSettings;
    viewButtons[g.id] = btnView;

    slot.appendChild(frame);
    slot.appendChild(tools);
    return slot;
  }

  /* Mede cada gadget e envia o tamanho da janela + a região arredondada de cada cartão.
     O host recorta a janela nessas regiões: fora delas o desktop aparece e o mouse
     atravessa; dentro dos cartões o WebView2 recebe hover/cliques normalmente. */
  function reportLayout() {
    var regions = [];
    var maxRight = 0;
    var maxBottom = 0;

    function addRect(rect, radius) {
      if (!rect) return;
      var x = Math.round(rect.left);
      var y = Math.round(rect.top);
      var w = Math.round(rect.width);
      var h = Math.round(rect.height);
      if (w <= 0 || h <= 0) return;
      regions.push({ x: x, y: y, w: w, h: h, r: radius });
      if (x + w > maxRight) maxRight = x + w;
      if (y + h > maxBottom) maxBottom = y + h;
    }

    var slots = listEl.querySelectorAll('.gadget-slot');
    if (slots.length) {
      for (var i = 0; i < slots.length; i++) {
        var slot = slots[i];
        addRect(slot.getBoundingClientRect(), 16);
        var tools = slot.querySelector('.slot-tools');
        if (tools) addRect(tools.getBoundingClientRect(), 9);
      }
    } else {
      var e = listEl.querySelector('.empty');
      if (e) addRect(e.getBoundingClientRect(), 14);
    }

    var width = (maxRight > 0) ? (maxRight + 8) : 316;
    var height = (maxBottom > 0) ? (maxBottom + 8) : 140;

    post({
      type: 'setContentSize',
      width: Math.max(120, Math.round(width)),
      height: Math.max(80, Math.round(height)),
      regions: regions
    });
  }

  function render(list) {
    gadgets = list || [];
    frames = {};
    settingsUrls = {};
    gearButtons = {};
    viewButtons = {};
    listEl.innerHTML = '';

    if (!gadgets.length) {
      var empty = document.createElement('div');
      empty.className = 'empty';
      empty.innerHTML = '<strong>Nenhum gadget ativo</strong>' +
        '<span>Ative em <code>Bandeja → Gadgets</code> ou coloque uma pasta com <code>gadget.json</code> em <code>gadgets/</code>.</span>';
      listEl.appendChild(empty);
      reportLayout();
      return;
    }

    gadgets.forEach(function (g) { listEl.appendChild(buildSlot(g)); });
    reportLayout();
  }

  /* ---------- mensagens do host ---------- */
  if (webview) {
    webview.addEventListener('message', function (ev) {
      var msg = ev.data;
      if (!msg || !msg.type) return;

      if (msg.type === 'gadgets') {
        render(msg.gadgets);
      } else if (msg.type === 'gadget' && msg.gadget) {
        render([msg.gadget]);
      } else if (msg.type === 'reloadGadgets') {
        reloadAll();
      } else if (msg.type === 'settingsClosed') {
        relaySettingsClosed(msg.gadgetId, msg.closeAction);
      } else if (msg.type === 'setToolsVisible') {
        var ts = document.querySelectorAll('.slot-tools');
        for (var k = 0; k < ts.length; k++) ts[k].classList.toggle('visible', !!msg.visible);
      }
    });
  }

  function relaySettingsClosed(gadgetId, closeAction) {
    var f = frames[gadgetId];
    if (f && f.contentWindow) {
      try {
        f.contentWindow.postMessage({
          source: 'sidebar2026-host',
          type: 'settingsClosed',
          gadgetId: gadgetId,
          closeAction: closeAction
        }, '*');
      } catch (e) {}
    }
  }

  /* ---------- mensagens dos gadgets (iframes) ---------- */
  window.addEventListener('message', function (ev) {
    var d = ev.data;
    if (!d || d.source !== 'sidebar2026') return;

    if (d.type === 'settingsUI') {
      var g = findGadget(d.gadgetId);
      if (g && d.url) {
        settingsUrls[g.id] = /^(https?:|\/)/.test(d.url) ? d.url : g.base + d.url;
        if (gearButtons[g.id]) gearButtons[g.id].style.display = '';
      }
    } else if (d.type === 'openSettings') {
      var g2 = findGadget(d.gadgetId);
      if (!g2) return;
      var url = settingsUrls[g2.id];
      if (!url && d.url) url = /^(https?:|\/)/.test(d.url) ? d.url : g2.base + d.url;
      if (!url && g2.hasSettings) url = g2.base + 'settings.html';
      if (url) post({ type: 'openSettings', gadgetId: g2.id, url: url });
    } else if (d.type === 'contextMenu') {
      post({ type: 'contextMenu' });
    } else if (d.type === 'setViewSize') {
      /* gadget pediu outro tamanho (ex.: AcumWeather Mínimo 130x137 / Estendido 228x172) */
      var vw = parseInt(d.width, 10);
      var vh = parseInt(d.height, 10);
      if (!vw || !vh) return;
      vw = Math.max(80, Math.min(800, vw));
      vh = Math.max(60, Math.min(800, vh));
      var slots = listEl.querySelectorAll('.gadget-slot');
      for (var si = 0; si < slots.length; si++) {
        var fr = slots[si].querySelector('iframe.gadget-frame');
        if (fr) {
          fr.style.width = vw + 'px';
          fr.style.height = vh + 'px';
          fr.setAttribute('width', vw);
          fr.setAttribute('height', vh);
        }
      }
      reportLayout();
    } else if (d.type === 'setWindowOpacity') {
      /* transparência real da janela do gadget (Form.Opacity no host) */
      var op = parseFloat(d.opacity);
      if (!isNaN(op)) post({ type: 'setWindowOpacity', opacity: Math.max(0.2, Math.min(1, op)) });
    } else if (d.type === 'viewState') {
      /* gadget informou se está compacto (Mínimo) ou expandido (Estendido) */
      var gv = d.gadgetId ? findGadget(d.gadgetId) : null;
      if (gv) {
        setViewButton(gv.id, !!d.compact);
      } else {
        Object.keys(viewButtons).forEach(function (id) { setViewButton(id, !!d.compact); });
      }
    }
  });

  /* botão direito no cartão/barra abre o menu de contexto do host */
  window.addEventListener('contextmenu', function (ev) {
    ev.preventDefault();
    post({ type: 'contextMenu' });
  });

  function reloadAll() {
    Object.keys(frames).forEach(function (id) {
      var f = frames[id];
      try { f.contentWindow.location.reload(); } catch (e) { try { f.src = f.src; } catch (e2) {} }
    });
  }

  /* ---------- início ---------- */
  if (SINGLE_ID) post({ type: 'getGadget', id: SINGLE_ID });
  else post({ type: 'listGadgets' });
})();
