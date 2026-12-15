// До загрузки приложения красим страницу в цвет выбранной темы, чтобы не было белой вспышки.
// Тему потом ведёт Taiga UI (ключ tuiDark); старый выбор из format-theme переносим один раз.
(function () {
  var dark = window.matchMedia('(prefers-color-scheme: dark)').matches;
  try {
    var old = localStorage.getItem('format-theme');
    if (old && localStorage.getItem('tuiDark') === null) {
      localStorage.setItem('tuiDark', String(old === 'dark'));
    }
    localStorage.removeItem('format-theme');
    var saved = localStorage.getItem('tuiDark');
    if (saved !== null) dark = saved === 'true';
  } catch (e) {}
  var root = document.documentElement;
  root.style.colorScheme = dark ? 'dark' : 'light';
  root.style.background = dark ? '#222222' : '#ffffff';
})();
