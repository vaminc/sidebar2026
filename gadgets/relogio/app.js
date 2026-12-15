/* Relógio & Data — gadget moderno (Intl, ES6+). */
(function () {
  'use strict';

  const elTime = document.getElementById('time');
  const elDate = document.getElementById('date');
  const elZone = document.getElementById('zone');
  const elWeek = document.getElementById('week');

  function pad(n) { return (n < 10 ? '0' : '') + n; }

  function weekOfYear(d) {
    const date = new Date(Date.UTC(d.getFullYear(), d.getMonth(), d.getDate()));
    const dayNum = date.getUTCDay() || 7;
    date.setUTCDate(date.getUTCDate() + 4 - dayNum);
    const yearStart = new Date(Date.UTC(date.getUTCFullYear(), 0, 1));
    return Math.ceil((((date - yearStart) / 86400000) + 1) / 7);
  }

  let dateFmt = null;
  try {
    dateFmt = new Intl.DateTimeFormat('pt-BR', {
      weekday: 'long', day: 'numeric', month: 'long', year: 'numeric'
    });
  } catch (e) { dateFmt = null; }

  function update() {
    const now = new Date();
    elTime.textContent = pad(now.getHours()) + ':' + pad(now.getMinutes()) + ':' + pad(now.getSeconds());

    let dateText = '';
    try {
      dateText = dateFmt ? dateFmt.format(now) : now.toLocaleDateString('pt-BR');
    } catch (e) {
      dateText = pad(now.getDate()) + '/' + pad(now.getMonth() + 1) + '/' + now.getFullYear();
    }
    elDate.textContent = dateText.charAt(0).toUpperCase() + dateText.slice(1);

    let zone = '';
    try {
      zone = Intl.DateTimeFormat().resolvedOptions().timeZone || '';
    } catch (e) { zone = ''; }
    if (!zone) {
      const off = -now.getTimezoneOffset() / 60;
      zone = 'UTC' + (off >= 0 ? '+' : '') + off;
    }
    elZone.textContent = zone.replace('America/', 'América/').replace('_', ' ');
    elWeek.textContent = 'Semana ' + weekOfYear(now) + ' de ' + now.getFullYear();
  }

  update();
  setInterval(update, 1000);
})();
