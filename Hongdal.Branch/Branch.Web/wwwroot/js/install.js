// 홍달 앱 설치(12-15): 홈 화면에 아이콘을 두고 앱처럼 여는 PWA 설치 안내.
// 안드로이드 크롬은 설치 버튼, 아이폰은 「공유 → 홈 화면에 추가」 안내, 이미 앱으로 열렸으면 그 사실만 보인다.
(function () {
  var deferred = null;
  function show(id, on) { var el = document.getElementById(id); if (el) el.style.display = on ? '' : 'none'; }
  function standalone() { return window.matchMedia('(display-mode: standalone)').matches || window.navigator.standalone === true; }
  function ios() { return /iphone|ipad|ipod/i.test(navigator.userAgent); }
  function render() {
    if (!document.getElementById('app-install')) return;
    var done = standalone();
    show('hd-installed', done);
    show('hd-install', !done && !!deferred);
    show('hd-install-ios', !done && !deferred && ios());
    show('hd-install-other', !done && !deferred && !ios());
    var b = document.getElementById('hd-install');
    if (b && !b.dataset.bound) {
      b.dataset.bound = '1';
      b.addEventListener('click', function () {
        if (!deferred) return;
        deferred.prompt();
        deferred.userChoice.finally(function () { deferred = null; render(); });
      });
    }
  }
  window.addEventListener('beforeinstallprompt', function (e) { e.preventDefault(); deferred = e; render(); });
  window.addEventListener('appinstalled', function () { deferred = null; render(); });
  document.addEventListener('DOMContentLoaded', render);
  if (window.Blazor && Blazor.addEventListener) Blazor.addEventListener('enhancedload', render);
  else document.addEventListener('DOMContentLoaded', function () { if (window.Blazor && Blazor.addEventListener) Blazor.addEventListener('enhancedload', render); });
  render();
})();
