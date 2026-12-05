// 홍달 서비스 워커 — 앱처럼 설치되게 하는 최소한. 돈 · 개인정보가 든 화면은 캐시하지 않는다.
const C = 'hongdal-v2'; // 12-05: 새 원방각 아이콘으로 바꾸며 올림
const STATIC = ['/app.css', '/icon-192.png', '/icon-512.png', '/offline.html'];
self.addEventListener('install', e => { e.waitUntil(caches.open(C).then(c => c.addAll(STATIC))); self.skipWaiting(); });
self.addEventListener('activate', e => { e.waitUntil(caches.keys().then(ks => Promise.all(ks.filter(k => k !== C).map(k => caches.delete(k))))); self.clients.claim(); });
self.addEventListener('fetch', e => {
  const r = e.request;
  if (r.method !== 'GET') return;
  const url = new URL(r.url);
  if (url.origin !== location.origin) return;
  if (r.mode === 'navigate') { e.respondWith(fetch(r).catch(() => caches.match('/offline.html'))); return; }
  if (STATIC.includes(url.pathname)) e.respondWith(caches.match(r).then(hit => hit || fetch(r)));
});
