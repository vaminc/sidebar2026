/* AcumWeather 2026 — gadget moderno (ES2020+, fetch/Open-Meteo, System.Gadget).
 * Modos: Mínimo (130x137, só o essencial) e Estendido (228x172, tudo disponível). */
(function () {
  'use strict';

  const CITIES = window.CLIMA_CITIES || [];
  const WEEKDAYS = ['Dom', 'Seg', 'Ter', 'Qua', 'Qui', 'Sex', 'Sáb'];
  const LS_PREFIX = 'acumweather.';
  const SIZE_COMPACT = { w: 130, h: 137 };
  const SIZE_EXPANDED = { w: 228, h: 172 };

  function cityIndexByName(name) {
    for (let i = 0; i < CITIES.length; i++) {
      if (CITIES[i].name === name) return i;
    }
    return 0;
  }
  const DEFAULT_CITY = cityIndexByName('São Paulo');

  const state = {
    cityIndex: DEFAULT_CITY,
    unit: 'C',
    refreshMin: 10,
    compact: false,
    data: null,
    live: false,
    loading: false,
    timer: null
  };

  const $ = (id) => document.getElementById(id);
  const elCityName = $('cityName');
  const elBgIcon = $('bgIcon');
  const elTemp = $('temp');
  const elCond = $('cond');
  const elRange = $('range');
  const elDetails = $('details');
  const elDays = $('days');
  const elDot = $('dot');
  const elUpdated = $('updated');
  const elToggle = $('btnToggle');

  /* ---------- configurações (System.Gadget.Settings + fallback) ---------- */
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

  /* ---------- clima: códigos WMO -> ícone/descrição ---------- */
  function weatherInfo(code) {
    code = Number(code);
    if (code === 0) return { icon: '☀️', label: 'Céu limpo' };
    if (code === 1) return { icon: '🌤️', label: 'Quase limpo' };
    if (code === 2) return { icon: '⛅', label: 'Parcialmente nublado' };
    if (code === 3) return { icon: '☁️', label: 'Nublado' };
    if (code === 45 || code === 48) return { icon: '🌫️', label: 'Neblina' };
    if (code >= 51 && code <= 57) return { icon: '🌦️', label: 'Garoa' };
    if (code >= 61 && code <= 67) return { icon: '🌧️', label: 'Chuva' };
    if (code >= 71 && code <= 77) return { icon: '🌨️', label: 'Neve' };
    if (code >= 80 && code <= 82) return { icon: '🌦️', label: 'Pancadas de chuva' };
    if (code === 85 || code === 86) return { icon: '🌨️', label: 'Neve' };
    if (code >= 95) return { icon: '⛈️', label: 'Tempestade' };
    return { icon: '🌥️', label: 'Nublado' };
  }

  function windDir(deg) {
    const dirs = ['N', 'NE', 'L', 'SE', 'S', 'SO', 'O', 'NO'];
    const d = Number(deg);
    if (!isFinite(d)) return '';
    return dirs[Math.round((((d % 360) + 360) % 360) / 45) % 8];
  }

  function tempNum(c) {
    if (typeof c !== 'number' || !isFinite(c)) return '--';
    return state.unit === 'F' ? Math.round(c * 9 / 5 + 32) : Math.round(c);
  }
  function tempText(c) { return tempNum(c) + '°'; }

  function parseDate(s) {
    const p = ('' + s).split('-');
    return new Date(parseInt(p[0], 10), parseInt(p[1], 10) - 1, parseInt(p[2], 10));
  }

  function viewSvg(compact) {
    if (compact) {
      return '<svg viewBox="0 0 16 16" width="11" height="11" aria-hidden="true">' +
        '<rect x="3.2" y="3.2" width="9.6" height="9.6" rx="1.6" fill="none" stroke="currentColor" stroke-width="1.8"/>' +
        '</svg>';
    }
    return '<svg viewBox="0 0 16 16" width="11" height="11" aria-hidden="true">' +
      '<path d="M3.2 8h9.6" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"/>' +
      '</svg>';
  }

  /* ---------- modo Mínimo / Estendido ---------- */
  function applyMode() {
    document.body.className = state.compact ? 'compact' : 'expanded';
    if (elToggle) {
      elToggle.innerHTML = viewSvg(state.compact);
      elToggle.title = state.compact ? 'Maximizar (Estendido)' : 'Minimizar (Mínimo)';
      elToggle.setAttribute('aria-label', elToggle.title);
    }
    const sz = state.compact ? SIZE_COMPACT : SIZE_EXPANDED;
    try {
      if (window.parent && window.parent !== window) {
        window.parent.postMessage({
          source: 'sidebar2026',
          type: 'setViewSize',
          gadgetId: 'acumweather',
          width: sz.w,
          height: sz.h
        }, '*');
        window.parent.postMessage({
          source: 'sidebar2026',
          type: 'viewState',
          gadgetId: 'acumweather',
          compact: !!state.compact
        }, '*');
      }
    } catch (e) {}
  }

  function toggleView() {
    state.compact = !state.compact;
    writeSetting('size', state.compact ? 'compact' : 'expanded');
    applyMode();
  }

  /* ---------- renderização ---------- */
  function render() {
    const d = state.data;
    const city = CITIES[state.cityIndex];
    if (city) elCityName.textContent = city.name;
    if (!d) return;

    elTemp.textContent = tempNum(d.tempC) + '°';
    elBgIcon.textContent = d.icon;
    elCond.textContent = d.text;
    elRange.textContent = 'máx ' + tempText(d.hiC) + ' · mín ' + tempText(d.loC) + ' · sensação ' + tempText(d.feelsC);

    const parts = [];
    if (d.humidity !== null && d.humidity !== undefined && d.humidity !== '') parts.push('umidade ' + d.humidity + '%');
    if (d.wind) parts.push('vento ' + d.wind);
    elDetails.textContent = parts.length ? parts.join(' · ') : '';

    let html = '';
    d.days.forEach(function (day, i) {
      const label = i === 0 ? 'Hoje' : WEEKDAYS[day.date.getDay()];
      html += '<div class="day">' +
        '<div class="dow">' + label + '</div>' +
        '<div class="dicon" aria-hidden="true">' + day.icon + '</div>' +
        '<div class="dt">' + tempNum(day.maxC) + '° <span>' + tempNum(day.minC) + '°</span></div>' +
        '</div>';
    });
    elDays.innerHTML = html;
    updateStatus();
  }

  function updateStatus() {
    const d = state.data;
    let timeText = '';
    try {
      const opts = { hour: '2-digit', minute: '2-digit' };
      if (d && d.timezone) opts.timeZone = d.timezone;
      timeText = new Intl.DateTimeFormat('pt-BR', opts).format(new Date());
    } catch (e) {
      const n = new Date();
      timeText = ('0' + n.getHours()).slice(-2) + ':' + ('0' + n.getMinutes()).slice(-2);
    }
    elUpdated.textContent = (state.live ? 'ao vivo' : 'demo') + ' · ' + timeText;
    elDot.className = 'dot ' + (state.live ? 'live' : 'demo');
  }

  /* ---------- dados ao vivo (Open-Meteo) ---------- */
  function applyLive(json, city) {
    const cur = json.current || {};
    const daily = json.daily || {};
    const info = weatherInfo(cur.weather_code);
    const days = [];
    const n = Math.min(4, (daily.time || []).length);
    for (let i = 0; i < n; i++) {
      const di = weatherInfo(daily.weather_code[i]);
      days.push({
        date: parseDate(daily.time[i]),
        icon: di.icon,
        maxC: daily.temperature_2m_max[i],
        minC: daily.temperature_2m_min[i]
      });
    }
    const speed = (typeof cur.wind_speed_10m === 'number') ? Math.round(cur.wind_speed_10m) : cur.wind_speed_10m;
    const wdir = windDir(cur.wind_direction_10m);
    state.data = {
      tempC: cur.temperature_2m,
      feelsC: cur.apparent_temperature,
      icon: info.icon,
      text: info.label,
      hiC: days[0] ? days[0].maxC : null,
      loC: days[0] ? days[0].minC : null,
      humidity: (cur.relative_humidity_2m !== undefined && cur.relative_humidity_2m !== null) ? Math.round(cur.relative_humidity_2m) : null,
      wind: (speed !== undefined && speed !== null && speed !== '') ? (speed + ' km/h' + (wdir ? ' ' + wdir : '')) : '',
      days: days,
      timezone: json.timezone || undefined
    };
    state.live = true;
    render();
  }

  /* ---------- fallback offline determinístico ---------- */
  function applyDemo(city) {
    const now = new Date();
    const key = city.name + '|' + now.getFullYear() + '-' + now.getMonth() + '-' + now.getDate();
    let seed = 5381;
    for (let i = 0; i < key.length; i++) seed = ((seed * 33) ^ key.charCodeAt(i)) >>> 0;
    function rnd() {
      seed = (seed * 9301 + 49297) % 233280;
      return seed / 233280;
    }
    const h = now.getHours();
    const base = 26 - Math.abs(city.lat - 16) * 0.35;
    const t = base + 5 * Math.sin(((h - 9) / 24) * Math.PI * 2) + (rnd() - 0.5) * 2;
    const code = [0, 1, 2, 3, 2, 1, 0, 3][Math.floor(rnd() * 8)];
    const info = weatherInfo(code);
    const days = [];
    const demoCodes = [2, 3, 1, 0, 80, 61, 95];
    for (let i = 0; i < 4; i++) {
      const di = weatherInfo(demoCodes[Math.floor(rnd() * demoCodes.length)]);
      days.push({
        date: new Date(now.getFullYear(), now.getMonth(), now.getDate() + i),
        icon: di.icon,
        maxC: base + 4 + rnd() * 3,
        minC: base - 5 - rnd() * 3
      });
    }
    const dirs = ['N', 'NE', 'L', 'SE', 'S', 'SO', 'O', 'NO'];
    state.data = {
      tempC: t,
      feelsC: t + 1.5,
      icon: info.icon,
      text: info.label,
      hiC: days[0].maxC,
      loC: days[0].minC,
      humidity: Math.round(55 + rnd() * 30),
      wind: Math.round(4 + rnd() * 12) + ' km/h ' + dirs[Math.floor(rnd() * 8)],
      days: days,
      timezone: undefined
    };
    state.live = false;
    render();
  }

  async function load() {
    if (state.loading) return;
    const city = CITIES[state.cityIndex];
    if (!city) return;
    state.loading = true;

    const url = 'https://api.open-meteo.com/v1/forecast' +
      '?latitude=' + encodeURIComponent(city.lat) +
      '&longitude=' + encodeURIComponent(city.lon) +
      '&current=temperature_2m,relative_humidity_2m,apparent_temperature,is_day,weather_code,wind_speed_10m,wind_direction_10m' +
      '&daily=weather_code,temperature_2m_max,temperature_2m_min' +
      '&timezone=auto&forecast_days=4';

    try {
      const res = await fetch(url, { cache: 'no-store' });
      if (!res.ok) throw new Error('HTTP ' + res.status);
      const json = await res.json();
      applyLive(json, city);
    } catch (err) {
      applyDemo(city);
    } finally {
      state.loading = false;
    }
  }

  /* ---------- configurações ---------- */
  function applySettings() {
    const savedCity = parseInt(readSetting('city', String(DEFAULT_CITY)), 10);
    state.cityIndex = (!isNaN(savedCity) && savedCity >= 0 && savedCity < CITIES.length) ? savedCity : DEFAULT_CITY;
    state.unit = readSetting('unit', 'C') === 'F' ? 'F' : 'C';
    const r = parseInt(readSetting('refresh', '10'), 10);
    state.refreshMin = (!isNaN(r) && r >= 1) ? r : 10;
    state.compact = readSetting('size', 'expanded') === 'compact';
    applyMode();
    resetTimer();
    if (state.data) render();
  }

  function resetTimer() {
    if (state.timer) clearInterval(state.timer);
    state.timer = setInterval(load, Math.max(1, state.refreshMin) * 60000);
  }

  function init() {
    if (window.System && System.Gadget) {
      try {
        System.Gadget.settingsUI = 'settings.html';
        System.Gadget.onSettingsClosed = function (ev) {
          if (ev && ev.closeAction && ev.Action && ev.closeAction !== ev.Action.commit) return;
          applySettings();
          load();
        };
      } catch (e) {}
    }

    const city = CITIES[state.cityIndex];
    if (city) elCityName.textContent = city.name;

    applySettings();
    load();

    elTemp.addEventListener('click', function () {
      state.unit = state.unit === 'C' ? 'F' : 'C';
      writeSetting('unit', state.unit);
      if (state.data) render();
    });

    elToggle.addEventListener('click', function () {
      toggleView();
    });

    /* botão minimizar/maximizar na barra de menu do host */
    window.addEventListener('message', function (ev) {
      var d = ev.data;
      if (!d || d.source !== 'sidebar2026-host') return;
      if (d.type === 'toggleView') toggleView();
    });

    document.addEventListener('visibilitychange', function () {
      if (!document.hidden) load();
    });
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', init);
  } else {
    init();
  }
})();
