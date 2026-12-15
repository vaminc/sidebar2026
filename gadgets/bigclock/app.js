/* BigClock 2026 — relógio somente com textos/números (sidebar2026).
 * Fonte (20 padrão do Windows), cores de hora/minutos/segundos,
 * mostrar/ocultar segundos/data/ano. */
(function () {
  'use strict';

  const FONTS = [
    'Segoe UI', 'Arial', 'Arial Black', 'Calibri', 'Cambria',
    'Candara', 'Comic Sans MS', 'Consolas', 'Constantia', 'Corbel',
    'Courier New', 'Georgia', 'Impact', 'Lucida Console', 'Lucida Sans Unicode',
    'Palatino Linotype', 'Tahoma', 'Times New Roman', 'Trebuchet MS', 'Verdana'
  ];
  const LS_PREFIX = 'bigclock.';
  const heights = { withDate: 104, noDate: 76 };

  const state = {
    font: 'Segoe UI',
    showSeconds: true,
    showDate: true,
    showYear: true,
    colorHour: '#f4f8ff',
    colorMin: '#f4f8ff',
    colorSec: '#9fc0ff'
  };

  const $ = (id) => document.getElementById(id);
  const elTime = $('time');
  const elHH = $('hh');
  const elMM = $('mm');
  const elSS = $('ss');
  const elC1 = $('c1');
  const elC2 = $('c2');
  const elDate = $('dateline');

  function sysSettings() {
    try {
      return (window.System && System.Gadget && System.Gadget.Settings) ? System.Gadget.Settings : null;
    } catch (e) { return null; }
  }

  function readSetting(key, def) {
    let v = null;
    const s = sysSettings();
    if (s) {
      try { v = s.read(key); } catch (e) {}
    }
    if (v === null || v === undefined || v === '') {
      try { v = window.localStorage.getItem(LS_PREFIX + key); } catch (e) {}
    }
    return (v === null || v === undefined || v === '') ? def : v;
  }

  function writeSetting(key, value) {
    const s = sysSettings();
    if (s) {
      try { s.write(key, '' + value); } catch (e) {}
    }
    try { window.localStorage.setItem(LS_PREFIX + key, '' + value); } catch (e) {}
  }

  function pad(n) { return (n < 10 ? '0' : '') + n; }

  function normColor(v, def) {
    v = String(v || '');
    return /^#[0-9a-fA-F]{6}$/.test(v) ? v.toLowerCase() : def;
  }

  function applyStyles() {
    const font = FONTS.indexOf(state.font) >= 0 ? state.font : 'Segoe UI';
    const fam = "'" + font.replace(/'/g, '') + "', 'Segoe UI', sans-serif";
    document.body.style.fontFamily = fam;
    elTime.style.fontFamily = fam;

    elHH.style.color = state.colorHour;
    elC1.style.color = state.colorHour;
    elMM.style.color = state.colorMin;
    elC2.style.color = state.colorMin;
    elSS.style.color = state.colorSec;

    elSS.style.display = state.showSeconds ? '' : 'none';
    elC2.style.display = state.showSeconds ? '' : 'none';
  }

  function requestHeight() {
    const needDate = state.showDate || state.showYear;
    const h = needDate ? heights.withDate : heights.noDate;
    try {
      if (window.parent && window.parent !== window) {
        window.parent.postMessage({
          source: 'sidebar2026',
          type: 'setViewSize',
          gadgetId: 'bigclock',
          width: 300,
          height: h
        }, '*');
      }
    } catch (e) {}
  }

  function fit() {
    const maxW = (document.documentElement.clientWidth || 300) - 8;
    if (maxW <= 0) return;
    let size = 68;
    elTime.style.fontSize = size + 'px';
    let guard = 0;
    while (elTime.scrollWidth > maxW && size > 16 && guard < 40) {
      size -= 2;
      elTime.style.fontSize = size + 'px';
      guard++;
    }
  }

  function render() {
    const now = new Date();
    elHH.textContent = pad(now.getHours());
    elMM.textContent = pad(now.getMinutes());
    elSS.textContent = pad(now.getSeconds());

    if (state.showDate || state.showYear) {
      let text = '';
      if (state.showDate) {
        try {
          let d = new Intl.DateTimeFormat('pt-BR', {
            weekday: 'long', day: 'numeric', month: 'long'
          }).format(now);
          text = d.charAt(0).toUpperCase() + d.slice(1);
        } catch (e) {
          text = pad(now.getDate()) + '/' + pad(now.getMonth() + 1);
        }
      }
      if (state.showYear) {
        text += (text ? ' de ' : '') + now.getFullYear();
      }
      elDate.textContent = text;
      elDate.classList.add('visible');
    } else {
      elDate.textContent = '';
      elDate.classList.remove('visible');
    }
    fit();
  }

  function applySettings() {
    let font = readSetting('font', 'Segoe UI');
    if (FONTS.indexOf(font) < 0) font = 'Segoe UI';
    state.font = font;
    state.showSeconds = readSetting('showSeconds', '1') !== '0';
    state.showDate = readSetting('showDate', '1') !== '0';
    state.showYear = readSetting('showYear', '1') !== '0';
    state.colorHour = normColor(readSetting('colorHour', '#f4f8ff'), '#f4f8ff');
    state.colorMin = normColor(readSetting('colorMin', '#f4f8ff'), '#f4f8ff');
    state.colorSec = normColor(readSetting('colorSec', '#9fc0ff'), '#9fc0ff');
    applyStyles();
    requestHeight();
    render();
  }

  function init() {
    if (window.System && System.Gadget) {
      try {
        System.Gadget.settingsUI = 'settings.html';
        System.Gadget.onSettingsClosed = function (ev) {
          if (ev && ev.closeAction && ev.Action && ev.closeAction !== ev.Action.commit) return;
          applySettings();
        };
      } catch (e) {}
    }

    window.addEventListener('resize', function () { fit(); });
    applySettings();
    setInterval(render, 250);
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', init);
  } else {
    init();
  }
})();
