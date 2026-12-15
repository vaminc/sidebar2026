/*
 * Sidebar 2026 — camada de compatibilidade injetada em todos os documentos
 * (top-level e iframes) antes dos scripts das páginas.
 *
 * Ativa-se apenas para documentos dentro de /gadgets/<id>/.
 * Fornece:
 *   - System.Gadget (Settings.read/write, settingsUI, onSettingsClosed,
 *     onSettingsClosing, openSettings, Flyout, onDock/onUndock...)
 *   - ActiveXObject('MSXML2.DOMDocument.3.0') / Microsoft.XMLDOM (via XHR síncrono)
 *   - Node.prototype.selectNodes / selectSingleNode (subconjunto de XPath)
 */
(function () {
  'use strict';

  var GADGET_RE = /\/gadgets\/([^\/]+)\//;
  var m = GADGET_RE.exec(window.location.pathname || '');
  if (!m) return; /* shell ou página fora da pasta de gadgets */

  var gadgetId = decodeURIComponent(m[1]);
  var prefix = 'sb2026:' + gadgetId + ':';
  var inFrame = (window.parent && window.parent !== window);
  var settingsUIValue = '';

  function postToHost(msg) {
    msg = msg || {};
    if (!msg.source) msg.source = 'sidebar2026';
    if (inFrame) {
      try { window.parent.postMessage(msg, '*'); } catch (e) {}
    } else if (window.chrome && window.chrome.webview) {
      try { window.chrome.webview.postMessage(msg); } catch (e) {}
    }
  }

  function readLocal(key) {
    try { return window.localStorage.getItem(prefix + key); } catch (e) { return null; }
  }
  function writeLocal(key, val) {
    try { window.localStorage.setItem(prefix + key, val); } catch (e) {}
  }

  var gadget = {
    path: '/gadgets/' + gadgetId + '/',
    docked: false,
    Settings: {
      read: function (key) {
        var v = readLocal(key);
        return (v === null) ? null : v;
      },
      write: function (key, value) {
        var s = '' + value;
        writeLocal(key, s);
        postToHost({ type: 'settingChanged', gadgetId: gadgetId, key: key, value: s });
      }
    },
    onSettingsClosed: null,
    onSettingsClosing: null,
    onDock: null,
    onUndock: null,
    onShow: null,
    onHide: null,
    beginTransition: function () {},
    endTransition: function () {},
    openSettings: function () {
      if (!settingsUIValue) return;
      postToHost({ type: 'openSettings', gadgetId: gadgetId, url: settingsUIValue });
    },
    Flyout: {
      show: false,
      file: '',
      onShow: null,
      onHide: null
    }
  };

  /* settingsUI como propriedade reativa: avisa o shell para exibir a engrenagem */
  try {
    Object.defineProperty(gadget, 'settingsUI', {
      get: function () { return settingsUIValue; },
      set: function (v) {
        settingsUIValue = '' + v;
        postToHost({ type: 'settingsUI', gadgetId: gadgetId, url: settingsUIValue });
      }
    });
  } catch (e) {
    gadget.settingsUI = '';
  }

  window.System = window.System || {};
  window.System.Gadget = gadget;

  /* ---------- Transparência de fundo/borda para gadgets ----------
     Valores em % de transparência: 0 = opaco (padrão), 100 = totalmente transparente.
     A função grava as chaves 'transpFundo' e 'transpBorda' em System.Gadget.Settings
     (localStorage sb2026:<gadgetId>:*) e publica variáveis CSS no <html>:
       --sb-bg-alpha     1 = fundo normal/opaco, 0 = fundo invisível
       --sb-border-alpha 0.55 = borda normal, 0 = borda invisível
     Os gadgets usam essas variáveis no .card (com fallback 1 e .55). */
  var TRANSP_BG_KEY = 'transpFundo';
  var TRANSP_BORDER_KEY = 'transpBorda';
  var BORDER_BASE_ALPHA = 0.55;

  function clampTransp(v, def) {
    var n = parseInt(v, 10);
    if (isNaN(n)) n = def;
    if (n < 0) n = 0;
    if (n > 100) n = 100;
    return n;
  }

  function sbGetTransparency() {
    return {
      fundo: clampTransp(readLocal(TRANSP_BG_KEY), 0),
      borda: clampTransp(readLocal(TRANSP_BORDER_KEY), 0)
    };
  }

  function applyTransparencyVars(t) {
    try {
      var root = document.documentElement;
      if (!root) return;
      var bgA = 1 - (t.fundo / 100);
      var bdA = BORDER_BASE_ALPHA * (1 - (t.borda / 100));
      root.style.setProperty('--sb-transp-fundo', t.fundo + '%');
      root.style.setProperty('--sb-transp-borda', t.borda + '%');
      root.style.setProperty('--sb-bg-alpha', String(bgA));
      root.style.setProperty('--sb-border-alpha', String(bdA));
      if (t.fundo > 0 || t.borda > 0) root.classList.add('sb-transparency-on');
      else root.classList.remove('sb-transparency-on');
    } catch (e) {}
    /* transparência real da janela (Form.Opacity) nos gadgets WebView2:
       o fundo translúcido deixa o desktop aparecer atrás do cartão */
    if (inFrame) {
      var winOpacity = 1 - 0.40 * (t.fundo / 100);
      postToHost({ type: 'setWindowOpacity', opacity: winOpacity });
    }
  }

  /* Função compartilhada: window.sbApplyTransparency({ fundo, borda }) ou
     window.sbApplyTransparency(fundo, borda) ou um número (ambos).
     Também aceita { background, border }. Retorna { fundo, borda } já normalizados. */
  function sbApplyTransparency(opts, borda) {
    var cur = sbGetTransparency();
    var f = cur.fundo, b = cur.borda;
    if (typeof opts === 'number') {
      f = opts;
      b = (typeof borda === 'number') ? borda : opts;
    } else if (opts && typeof opts === 'object') {
      if (opts.fundo !== undefined) f = opts.fundo;
      else if (opts.background !== undefined) f = opts.background;
      if (opts.borda !== undefined) b = opts.borda;
      else if (opts.border !== undefined) b = opts.border;
    }
    var t = { fundo: clampTransp(f, 0), borda: clampTransp(b, 0) };
    writeLocal(TRANSP_BG_KEY, String(t.fundo));
    writeLocal(TRANSP_BORDER_KEY, String(t.borda));
    applyTransparencyVars(t);
    return t;
  }

  function applyStoredTransparency() {
    var t = sbGetTransparency();
    applyTransparencyVars(t);
    return t;
  }

  window.sbApplyTransparency = sbApplyTransparency;
  window.sbGetTransparency = sbGetTransparency;
  gadget.applyTransparency = sbApplyTransparency;
  gadget.setTransparency = sbApplyTransparency;
  gadget.getTransparency = sbGetTransparency;
  gadget.applyStoredTransparency = applyStoredTransparency;

  /* botão direito dentro do gadget: encaminha para o shell/host abrir o menu de contexto */
  document.addEventListener('contextmenu', function (ev) {
    ev.preventDefault();
    postToHost({ type: 'contextMenu' });
  });

  /* Eventos vindos do host/shell (settingsClosed etc.) */
  window.addEventListener('message', function (ev) {
    var d = ev.data;
    if (!d || d.source !== 'sidebar2026-host') return;
    if (d.type === 'settingsClosed') {
      var commit = d.closeAction === 'commit';
      var action = commit ? 'commit' : 'cancel';
      if (commit) applyStoredTransparency();
      if (typeof gadget.onSettingsClosed === 'function') {
        try {
          gadget.onSettingsClosed({
            closeAction: action,
            Action: { commit: 'commit', cancel: 'cancel' }
          });
        } catch (e) {}
      }
    } else if (d.type === 'settingsClosing') {
      if (typeof gadget.onSettingsClosing === 'function') {
        try {
          gadget.onSettingsClosing({
            closeAction: d.closeAction,
            Action: { commit: 'commit', cancel: 'cancel' },
            cancel: false
          });
        } catch (e) {}
      }
    } else if (d.type === 'hostEvent' && d.name) {
      var cb = gadget[d.name];
      if (typeof cb === 'function') {
        try { cb(d.arg); } catch (e) {}
      }
    }
  });

  /* ---------- Compatibilidade legada: ActiveXObject / MSXML DOM ---------- */
  if (typeof window.ActiveXObject === 'undefined') {
    function XmlDoc() {
      this.async = false;
      this.validateOnParse = false;
      this.resolveExternals = false;
      this.parseError = { errorCode: 0, reason: '' };
      this._doc = null;
    }
    XmlDoc.prototype.load = function (url) {
      try {
        var xhr = new XMLHttpRequest();
        xhr.open('GET', url, false);
        xhr.send();
        if (xhr.status >= 200 && xhr.status < 300) {
          this._doc = new DOMParser().parseFromString(xhr.responseText, 'text/xml');
          this.parseError = { errorCode: 0, reason: '' };
          return true;
        }
        this.parseError = { errorCode: 1, reason: 'HTTP ' + xhr.status };
        return false;
      } catch (e) {
        this.parseError = { errorCode: 2, reason: '' + e };
        return false;
      }
    };
    XmlDoc.prototype.selectNodes = function (xpath) {
      if (!this._doc) return [];
      try {
        var r = this._doc.evaluate(xpath, this._doc, null, XPathResult.ORDERED_NODE_SNAPSHOT_TYPE, null);
        var arr = [];
        for (var i = 0; i < r.snapshotLength; i++) arr.push(r.snapshotItem(i));
        return arr;
      } catch (e) { return []; }
    };
    XmlDoc.prototype.selectSingleNode = function (xpath) {
      var n = this.selectNodes(xpath);
      return n.length ? n[0] : null;
    };
    XmlDoc.prototype.getAttribute = function (name) {
      return (this._doc && this._doc.documentElement) ? this._doc.documentElement.getAttribute(name) : null;
    };
    window.ActiveXObject = function (progId) {
      var p = ('' + progId).toLowerCase();
      if (p.indexOf('domdocument') >= 0 || p.indexOf('xmldom') >= 0) return new XmlDoc();
      throw new Error('ActiveXObject não suportado no Sidebar 2026: ' + progId);
    };
  }

  if (window.Node && !Node.prototype.selectNodes) {
    Node.prototype.selectNodes = function (xpath) {
      var doc = this.ownerDocument || this;
      try {
        var r = doc.evaluate(xpath, this, null, XPathResult.ORDERED_NODE_SNAPSHOT_TYPE, null);
        var arr = [];
        for (var i = 0; i < r.snapshotLength; i++) arr.push(r.snapshotItem(i));
        return arr;
      } catch (e) { return []; }
    };
    Node.prototype.selectSingleNode = function (xpath) {
      var n = this.selectNodes(xpath);
      return n.length ? n[0] : null;
    };
  }

  /* aplica a transparência salva assim que o documento existir */
  applyStoredTransparency();
  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', applyStoredTransparency);
  }

  postToHost({ type: 'gadgetReady', gadgetId: gadgetId });
})();
