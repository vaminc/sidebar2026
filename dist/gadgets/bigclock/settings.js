/* BigClock 2026 — página de opções (recebe System.Gadget do Sidebar 2026). */
(function () {
  'use strict';

  const FONTS = [
    'Segoe UI', 'Arial', 'Arial Black', 'Calibri', 'Cambria',
    'Candara', 'Comic Sans MS', 'Consolas', 'Constantia', 'Corbel',
    'Courier New', 'Georgia', 'Impact', 'Lucida Console', 'Lucida Sans Unicode',
    'Palatino Linotype', 'Tahoma', 'Times New Roman', 'Trebuchet MS', 'Verdana'
  ];
  const LS_PREFIX = 'bigclock.';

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

  function normColor(v, def) {
    v = String(v || '');
    return /^#[0-9a-fA-F]{6}$/.test(v) ? v.toLowerCase() : def;
  }

  function init() {
    const sel = document.getElementById('font');
    FONTS.forEach(function (name) {
      const o = document.createElement('option');
      o.value = name;
      o.textContent = name;
      sel.appendChild(o);
    });
    let savedFont = readSetting('font', 'Segoe UI');
    if (FONTS.indexOf(savedFont) < 0) savedFont = 'Segoe UI';
    sel.value = savedFont;

    const colorHour = document.getElementById('colorHour');
    const colorMin = document.getElementById('colorMin');
    const colorSec = document.getElementById('colorSec');
    colorHour.value = normColor(readSetting('colorHour', '#f4f8ff'), '#f4f8ff');
    colorMin.value = normColor(readSetting('colorMin', '#f4f8ff'), '#f4f8ff');
    colorSec.value = normColor(readSetting('colorSec', '#9fc0ff'), '#9fc0ff');

    const showSeconds = document.getElementById('showSeconds');
    const showDate = document.getElementById('showDate');
    const showYear = document.getElementById('showYear');
    showSeconds.checked = readSetting('showSeconds', '1') !== '0';
    showDate.checked = readSetting('showDate', '1') !== '0';
    showYear.checked = readSetting('showYear', '1') !== '0';

    function persist() {
      writeSetting('font', sel.value);
      writeSetting('colorHour', colorHour.value);
      writeSetting('colorMin', colorMin.value);
      writeSetting('colorSec', colorSec.value);
      writeSetting('showSeconds', showSeconds.checked ? '1' : '0');
      writeSetting('showDate', showDate.checked ? '1' : '0');
      writeSetting('showYear', showYear.checked ? '1' : '0');
    }

    if (window.System && System.Gadget) {
      System.Gadget.onSettingsClosing = function (ev) {
        const commit = ev && (ev.closeAction === 'commit' ||
          (ev.Action && ev.closeAction === ev.Action.commit));
        if (!commit) return;
        persist();
      };
    } else {
      const btn = document.getElementById('btnSave');
      if (btn) {
        btn.style.display = 'inline-block';
        btn.addEventListener('click', function () {
          persist();
          btn.textContent = 'Salvo!';
        });
      }
    }
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', init);
  } else {
    init();
  }
})();
