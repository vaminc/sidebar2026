/* AcumWeather 2026 — página de opções (recebe System.Gadget do Sidebar 2026). */
(function () {
  'use strict';

  const CITIES = window.CLIMA_CITIES || [];
  const LS_PREFIX = 'acumweather.';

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

  function defaultCityIndex() {
    for (let i = 0; i < CITIES.length; i++) {
      if (CITIES[i].name === 'São Paulo') return i;
    }
    return 0;
  }

  function persist(sel, ref) {
    writeSetting('city', '' + sel.selectedIndex);
    const unit = document.querySelector('input[name="unit"]:checked');
    writeSetting('unit', unit ? unit.value : 'C');
    writeSetting('refresh', ref.value);
    const size = document.querySelector('input[name="size"]:checked');
    writeSetting('size', size ? size.value : 'expanded');
    persistTransparency();
  }

  function clampPct(v) {
    const n = parseInt(v, 10);
    if (isNaN(n)) return 0;
    return Math.max(0, Math.min(100, n));
  }

  function initTransparency() {
    const tf = document.getElementById('transpFundo');
    const tb = document.getElementById('transpBorda');
    const vf = document.getElementById('transpFundoVal');
    const vb = document.getElementById('transpBordaVal');
    function sync(el, out) { if (out) out.textContent = el.value + '%'; }
    if (tf) {
      tf.value = String(clampPct(readSetting('transpFundo', '0')));
      tf.addEventListener('input', function () { sync(tf, vf); });
      sync(tf, vf);
    }
    if (tb) {
      tb.value = String(clampPct(readSetting('transpBorda', '0')));
      tb.addEventListener('input', function () { sync(tb, vb); });
      sync(tb, vb);
    }
  }

  function persistTransparency() {
    const tf = document.getElementById('transpFundo');
    const tb = document.getElementById('transpBorda');
    writeSetting('transpFundo', String(tf ? clampPct(tf.value) : 0));
    writeSetting('transpBorda', String(tb ? clampPct(tb.value) : 0));
  }

  function init() {
    const sel = document.getElementById('city');
    const ref = document.getElementById('refresh');

    CITIES.forEach(function (c, i) {
      const o = document.createElement('option');
      o.value = String(i);
      o.textContent = c.name + ' — ' + c.uf;
      sel.appendChild(o);
    });

    const savedCity = parseInt(readSetting('city', String(defaultCityIndex())), 10);
    if (!isNaN(savedCity) && savedCity >= 0 && savedCity < CITIES.length) sel.selectedIndex = savedCity;

    const unit = readSetting('unit', 'C') === 'F' ? 'F' : 'C';
    document.querySelectorAll('input[name="unit"]').forEach(function (r) {
      r.checked = (r.value === unit);
    });

    const savedRefresh = parseInt(readSetting('refresh', '10'), 10);
    for (let i = 0; i < ref.options.length; i++) {
      if (parseInt(ref.options[i].value, 10) === savedRefresh) ref.selectedIndex = i;
    }

    const size = readSetting('size', 'expanded') === 'compact' ? 'compact' : 'expanded';
    document.querySelectorAll('input[name="size"]').forEach(function (r) {
      r.checked = (r.value === size);
    });

    initTransparency();

    if (window.System && System.Gadget) {
      System.Gadget.onSettingsClosing = function (ev) {
        const commit = ev && (ev.closeAction === 'commit' ||
          (ev.Action && ev.closeAction === ev.Action.commit));
        if (!commit) return;
        persist(sel, ref);
      };
    } else {
      /* Modo standalone (aberto direto no navegador, sem host) */
      const btn = document.getElementById('btnSave');
      if (btn) {
        btn.style.display = 'inline-block';
        btn.addEventListener('click', function () {
          persist(sel, ref);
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
