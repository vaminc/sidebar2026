(function () {
  'use strict';

  var webview = window.chrome && window.chrome.webview;
  var listEl = document.getElementById('list');
  var countEl = document.getElementById('count');
  var pathEl = document.getElementById('path');
  var chkTop = document.getElementById('chkTop');
  var btnPrev = document.getElementById('btnPrev');
  var btnNext = document.getElementById('btnNext');
  var pageInfo = document.getElementById('pageInfo');

  var COLS = 5;
  var ROWS = 4;
  var PER_PAGE = COLS * ROWS; /* 20 cards por página */
  var gadgets = [];
  var page = 0;

  function post(msg) {
    if (webview) {
      try { webview.postMessage(msg); } catch (e) {}
    }
  }

  function esc(s) {
    return ('' + s).replace(/[&<>"']/g, function (c) {
      return { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c];
    });
  }

  function totalPages() {
    return Math.max(1, Math.ceil(gadgets.length / PER_PAGE));
  }

  function updatePager() {
    var tp = totalPages();
    if (page > tp - 1) page = tp - 1;
    if (page < 0) page = 0;
    var from = gadgets.length ? (page * PER_PAGE + 1) : 0;
    var to = Math.min(gadgets.length, (page + 1) * PER_PAGE);
    pageInfo.textContent = 'Página ' + (page + 1) + ' de ' + tp + ' · ' + from + '–' + to + ' de ' + gadgets.length;
    btnPrev.disabled = (page <= 0);
    btnNext.disabled = (page >= tp - 1);
  }

  function renderState(st) {
    gadgets = st.gadgets || [];
    pathEl.textContent = st.gadgetsDir || '';
    chkTop.checked = !!st.topMost;

    var tp = totalPages();
    if (page > tp - 1) page = tp - 1;

    var active = 0;
    for (var i = 0; i < gadgets.length; i++) { if (gadgets[i].active) active++; }
    countEl.textContent = gadgets.length + ' gadget' + (gadgets.length === 1 ? '' : 's') + ' instalado' +
      (gadgets.length === 1 ? '' : 's') + ' · ' + active + ' ativo' + (active === 1 ? '' : 's');

    renderPage();
  }

  function renderPage() {
    listEl.innerHTML = '';
    if (!gadgets.length) {
      var e = document.createElement('div');
      e.className = 'empty';
      e.innerHTML = '<strong>Nenhum gadget instalado</strong>' +
        '<span>Coloque uma pasta com <code>gadget.json</code> em <code>gadgets/</code> e reabra o gerenciador.</span>';
      listEl.appendChild(e);
      updatePager();
      return;
    }

    var start = page * PER_PAGE;
    var slice = gadgets.slice(start, start + PER_PAGE);
    for (var i = 0; i < slice.length; i++) listEl.appendChild(buildCard(slice[i]));
    updatePager();
  }

  function makeBtn(label, cls, title, handler) {
    var b = document.createElement('button');
    b.type = 'button';
    b.className = 'btn' + (cls ? ' ' + cls : '');
    if (title) b.title = title;
    b.setAttribute('aria-label', title || label);
    b.textContent = label;
    b.addEventListener('click', handler);
    return b;
  }

  function buildCard(g) {
    var card = document.createElement('section');
    card.className = 'card' + (g.active ? ' active' : '');

    var top = document.createElement('div');
    top.className = 'card-top';
    var name = document.createElement('span');
    name.className = 'name';
    name.textContent = g.name;
    name.title = g.name;
    var badge = document.createElement('span');
    badge.className = 'badge ' + (g.active ? 'on' : 'off');
    badge.textContent = g.active ? 'Ativo' : 'Desativado';
    top.appendChild(name);
    top.appendChild(badge);

    var subline = document.createElement('div');
    subline.className = 'subline';
    subline.textContent = 'v' + (g.version || '1.0.0') + ' · ' + g.width + '×' + g.height;

    var desc = document.createElement('p');
    desc.className = 'desc';
    desc.textContent = g.description || 'Sem descrição.';
    desc.title = g.description || '';

    var actions = document.createElement('div');
    actions.className = 'card-actions';

    actions.appendChild(makeBtn(
      g.active ? 'Desativar' : 'Ativar',
      (g.active ? 'danger ' : 'primary ') + 'toggle',
      g.active ? 'Desativar gadget' : 'Ativar gadget',
      function () { post({ type: 'managerSetActive', id: g.id, active: !g.active }); }
    ));

    if (g.hasSettings) {
      actions.appendChild(makeBtn('⚙', 'icon gear', 'Opções do gadget', function () {
        post({ type: 'managerOpenSettings', id: g.id });
      }));
    }

    if (g.active) {
      actions.appendChild(makeBtn('↻', 'icon', 'Recarregar gadget', function () {
        post({ type: 'managerReload', id: g.id });
      }));
    }

    card.appendChild(top);
    card.appendChild(subline);
    card.appendChild(desc);
    card.appendChild(actions);
    return card;
  }

  if (webview) {
    webview.addEventListener('message', function (ev) {
      var msg = ev.data;
      if (msg && msg.type === 'managerState') renderState(msg);
    });
  }

  btnPrev.addEventListener('click', function () {
    if (page > 0) { page--; renderPage(); }
  });
  btnNext.addEventListener('click', function () {
    if (page < totalPages() - 1) { page++; renderPage(); }
  });

  document.getElementById('btnShow').addEventListener('click', function () {
    post({ type: 'managerShowAll' });
  });
  document.getElementById('btnFolder').addEventListener('click', function () {
    post({ type: 'managerOpenFolder' });
  });
  document.getElementById('btnClose').addEventListener('click', function () {
    post({ type: 'managerClose' });
  });
  chkTop.addEventListener('change', function () {
    post({ type: 'managerSetTopMost', value: chkTop.checked });
  });

  post({ type: 'managerList' });
})();
