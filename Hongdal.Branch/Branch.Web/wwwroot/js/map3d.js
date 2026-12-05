// 홍달 지역 고르기(12-05): 로고의 □를 누르면 3D 지도 → 시도 → 서울 구 → 「여기서 타고 싶어요」.
// 지도: 통계청 센서스용 행정구역경계(2018, southkorea-maps 단순화본). three.js는 jsdelivr의 +esm 묶음(가져오기 지도 없이).
import * as THREE from 'https://cdn.jsdelivr.net/npm/three@0.170.0/+esm';
import { OrbitControls } from 'https://cdn.jsdelivr.net/npm/three@0.170.0/examples/jsm/controls/OrbitControls.js/+esm';
import { CSS2DRenderer, CSS2DObject } from 'https://cdn.jsdelivr.net/npm/three@0.170.0/examples/jsm/renderers/CSS2DRenderer.js/+esm';
import { loadDong, disposeDong } from './dong.js';

const $ = id => document.getElementById(id);
const esc = s => String(s ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
const SHORT = { '11': '서울', '21': '부산', '22': '대구', '23': '인천', '24': '광주', '25': '대전', '26': '울산', '29': '세종', '31': '경기', '32': '강원', '33': '충북', '34': '충남', '35': '전북', '36': '전남', '37': '경북', '38': '경남', '39': '제주' };
// 넓혀 갈 순서(사용자 12-05): 서울 먼저 → 경기 · 인천 → 부산 · 지방
const PLAN = { '11': ['open', '모집 중'], '31': ['next', '다음 차례'], '23': ['next', '다음 차례'], '21': ['soon', '준비 중'] };
const BANDS = ['100건 아래', '100~200건', '200건 넘게'], TIMES = ['점심', '저녁', '심야', '주말'], CURRENTS = ['배민커넥트', '다른 협력사', '처음 해 봐요'];
const stage = $('map-stage'), panel = $('map-panel'), token = document.querySelector('#map-token input[name="__RequestVerificationToken"]')?.value || '';
let mode = 'rider', level = 'nation', pick = null, data = null, state = { branches: [], mine: [], owner: null }, note = '';
let dongIdx = [], dongSrc = '', dongGroup = null, dongPick = null, lastGu = null, loadSeq = 0;   // 공개판 동 디오라마
// 시간대별 사람 수(서울 생활인구, 행정동 · 시각별 한 달 평균) — 구 지도 색과 동 판 높이로
let people = {}, peopleMeta = null, sdongs = [], market = null, layerOn = false, dongLayer = null, pickDong = null;
const nowK = new Date(Date.now() + 9 * 3600e3); let hour = nowK.getUTCHours(), weekend = [0, 6].includes(nowK.getUTCDay());
const hourLabel = h => h === 0 ? '밤 12시' : h < 6 ? `새벽 ${h}시` : h < 12 ? `오전 ${h}시` : h === 12 ? '낮 12시' : h < 18 ? `오후 ${h - 12}시` : h < 22 ? `저녁 ${h - 12}시` : `밤 ${h - 12}시`;
const fmt = n => n >= 10000 ? (n / 10000).toFixed(n >= 100000 ? 0 : 1) + '만' : Math.round(n).toLocaleString();
const series = code => people[code]?.[weekend ? 'we' : 'wd'] || null;
const peopleAt = code => series(code)?.[hour] || 0;
const guPeople = gu => sdongs.reduce((a, d) => a + (d.gu === gu ? peopleAt(d.code) : 0), 0);

const renderer = new THREE.WebGLRenderer({ antialias: true, alpha: true });
renderer.setPixelRatio(Math.min(devicePixelRatio, 2)); stage.prepend(renderer.domElement);
const labels = new CSS2DRenderer(); labels.domElement.className = 'map-labels'; stage.appendChild(labels.domElement);
const scene = new THREE.Scene(), camera = new THREE.PerspectiveCamera(40, 1, 0.1, 2000); camera.position.set(0, 400, 120);
const controls = new OrbitControls(camera, renderer.domElement);
controls.enableDamping = true; controls.maxPolarAngle = 1.2; controls.minDistance = 4; controls.maxDistance = 700; controls.enabled = false;
scene.add(new THREE.HemisphereLight(0xffffff, 0x8a857c, 2.2));
const sun = new THREE.DirectionalLight(0xffffff, 1.6); sun.position.set(-30, 60, 40); scene.add(sun);
const K = 40, LON0 = 127.8, LAT0 = 36.0, CX = Math.cos(36.5 * Math.PI / 180);
const P = ([lon, lat]) => [(lon - LON0) * CX * K, (lat - LAT0) * K];
const C = { idle: new THREE.Color('#d3d9df'), open: new THREE.Color('#e03a3a'), next: new THREE.Color('#f0928c'), soon: new THREE.Color('#f6cdc9'), branch: new THREE.Color('#e03a3a'), prep: new THREE.Color('#f0928c'), gu: new THREE.Color('#dde2e7') };

const branchOf = gu => state.branches.find(b => b.districts.includes(gu));
const guInfo = gu => { const b = branchOf(gu); if (!b) return null; return { no: b.no, open: b.open, txt: b.open ? `${b.no}호 지사 · 모집 중` : `${b.no}호 지사 · 준비 중` }; };
const ownerCount = (lv, key) => (state.owner?.[lv === 'nation' ? 'byProvince' : 'byDistrict'] || []).find(c => c.key === key)?.count || 0;

function centroid(polys) {
  let best = null, bestA = 0;
  for (const poly of polys) { const r = poly[0].map(P); let a = 0, x = 0, y = 0;
    for (let i = 0, j = r.length - 1; i < r.length; j = i++) { const f = r[j][0] * r[i][1] - r[i][0] * r[j][1]; a += f; x += (r[j][0] + r[i][0]) * f; y += (r[j][1] + r[i][1]) * f; }
    if (Math.abs(a) > bestA) { bestA = Math.abs(a); best = [x / (3 * a), y / (3 * a)]; } }
  return best;
}
function build(region, depth, base, color) {
  const g = new THREE.Group(); g.userData.region = region;
  const mat = new THREE.MeshStandardMaterial({ color, roughness: .75 });
  for (const poly of region.polys) {
    const shape = new THREE.Shape(poly[0].map(p => new THREE.Vector2(...P(p))));
    for (const h of poly.slice(1)) shape.holes.push(new THREE.Path(h.map(p => new THREE.Vector2(...P(p)))));
    const geo = new THREE.ExtrudeGeometry(shape, { depth, bevelEnabled: false });
    const m = new THREE.Mesh(geo, mat); m.rotation.x = -Math.PI / 2; m.position.y = base; m.userData.group = g; g.add(m);
    const edge = new THREE.LineSegments(new THREE.EdgesGeometry(geo, 30), new THREE.LineBasicMaterial({ color: 0xffffff, transparent: true, opacity: .6 }));
    edge.rotation.x = -Math.PI / 2; edge.position.y = base; g.add(edge);
  }
  g.userData.mat = mat; return g;
}
function label(text, sub, at, y, hot) {
  const d = document.createElement('div'); d.className = 'map-lbl' + (hot ? ' hot' : '');
  d.textContent = text; if (sub) { const e = document.createElement('em'); e.textContent = sub; d.appendChild(e); }
  const o = new CSS2DObject(d); o.position.set(at[0], y, -at[1]); return o;
}
const nation = new THREE.Group(), seoul = new THREE.Group(); scene.add(nation, seoul);
const provGroups = [], guGroups = []; let seoulC = null;

function colorFor(lv, region) {
  if (mode === 'owner') { const n = ownerCount(lv, lv === 'nation' ? region.code : region.name); return C.idle.clone().lerp(C.open, Math.min(1, n / (lv === 'nation' ? 30 : 10))); }
  if (lv === 'nation') return C[PLAN[region.code]?.[0]] || C.idle;
  if (layerOn && sdongs.length) { const v = guGroups.map(g => guPeople(g.userData.region.name)), lo = Math.min(...v), hi = Math.max(...v);
    return C.gu.clone().lerp(C.open, hi > lo ? (guPeople(region.name) - lo) / (hi - lo) : 0); }
  const i = guInfo(region.name); return i ? (i.open ? C.branch : C.prep) : C.gu;
}
function paint() {
  for (const g of provGroups) g.userData.mat.color.copy(level === 'nation' ? colorFor('nation', g.userData.region) : C.idle);
  for (const g of guGroups) g.userData.mat.color.copy(colorFor('gu', g.userData.region));
  const key = (c, t) => `<span><i style="background:${c}"></i>${t}</span>`;
  $('map-legend').innerHTML = mode === 'owner' ? key('#d3d9df', '신청 적음') + key('#e03a3a', '신청 많음')
    : level === 'nation' ? key('#e03a3a', '모집 중') + key('#f0928c', '다음 차례') + key('#f6cdc9', '준비 중')
    : layerOn ? key('#dde2e7', '사람 적음') + key('#e03a3a', `많음 · ${weekend ? '주말' : '평일'} ${hourLabel(hour)}`)
    : key('#e03a3a', '지사 있음') + key('#f0928c', '지사 준비 중') + key('#dde2e7', '희망 신청 받는 중');
}
function relabel() {
  for (const g of guGroups) { const i = guInfo(g.userData.region.name), el = g.userData.lbl.element;
    el.className = 'map-lbl' + (i?.open ? ' hot' : ''); el.querySelector('em').textContent = i ? `${i.no}호` : ''; }
}
function setup(d) {
  data = d;
  for (const r of d.provinces) {
    const g = build(r, r.code === '11' ? 2.4 : .8, 0, colorFor('nation', r)); provGroups.push(g); nation.add(g);
    const fix = { '31': [127.45, 37.05], '23': [126.45, 37.42] }[r.code], c = fix ? P(fix) : centroid(r.polys);
    if (c) g.add(label(SHORT[r.code], r.code === '11' ? '모집 중' : '', c, r.code === '11' ? 2.8 : 1.6, r.code === '11'));
  }
  seoulC = centroid(d.provinces.find(p => p.code === '11').polys);
  for (const r of d.seoul) {
    const h = guInfo(r.name) ? .4 : .18, g = build(r, h, .8, colorFor('gu', r)); guGroups.push(g); seoul.add(g);
    const l = label(r.name.replace(/구$/, ''), ' ', centroid(r.polys), .8 + h + .15, false); l.visible = false; g.userData.lbl = l; g.add(l);
  }
  seoul.visible = false; relabel(); resize(); paint(); requestAnimationFrame(render); draw();
}

let fly = null;
function flyTo([pos, target], ms = 1100) { fly = { t0: performance.now(), ms, p0: camera.position.clone(), q0: controls.target.clone(), p1: new THREE.Vector3(...pos), q1: new THREE.Vector3(...target) }; }
function fit(a, b, elev = 58) { // 화면 비율에 맞춰 한 지역이 다 들어오게
  const [ax, ay] = P(a), [bx, by] = P(b), w = bx - ax, d = by - ay, cx = (ax + bx) / 2, cz = -(ay + by) / 2;
  const t = Math.tan(camera.fov * Math.PI / 360), dist = Math.max(d, w / camera.aspect) / (2 * t) * 1.15, e = elev * Math.PI / 180;
  return [[cx, Math.sin(e) * dist, cz + Math.cos(e) * dist], [cx, 0, cz]];
}
function go(lv, region) {
  if (level === 'dong') leaveDong();
  if (lv === 'gu') lastGu = region;
  level = lv; pick = region || null; note = '';
  const inSeoul = lv !== 'nation'; seoul.visible = inSeoul;
  for (const g of provGroups) { const s = g.userData.region.code === '11'; g.visible = !inSeoul || !s; g.userData.mat.transparent = inSeoul; g.userData.mat.opacity = inSeoul ? .45 : 1; g.children.forEach(o => { if (o.isCSS2DObject) o.visible = !inSeoul; }); }
  for (const g of guGroups) { const sel = lv === 'gu' && g.userData.region === region; g.userData.lbl.visible = inSeoul && !sel; g.position.y = sel ? .5 : 0; }
  pickDong = null; if (lv === 'gu') buildDongLayer(region); else dropDongLayer();
  if (lv === 'nation') flyTo(fit([125.0, 33.1], [129.6, 38.6]));
  else if (lv === 'seoul') flyTo(fit([126.76, 37.42], [127.19, 37.70], 60));
  else { // 그 구가 화면에 꽉 차게
    const pts = region.polys.flatMap(pl => pl[0]), xs = pts.map(q => q[0]), ys = pts.map(q => q[1]);
    const [pos, tg] = fit([Math.min(...xs), Math.min(...ys)], [Math.max(...xs), Math.max(...ys)], 55);
    flyTo([[pos[0], pos[1] + 1.3, pos[2]], [tg[0], 1.3, tg[2]]], 800); }
  $('map-hint').hidden = inSeoul; timeBar(); paint(); draw();
}
// ── 구 안의 행정동 판(누르면 그 동의 시간대별 사람 수 · 디오라마) ──
function dropDongLayer() {
  if (!dongLayer) return;
  seoul.remove(dongLayer); dongLayer.traverse(o => { o.geometry?.dispose(); o.material?.dispose(); }); dongLayer = null;
}
function buildDongLayer(gu) {
  dropDongLayer(); dongLayer = new THREE.Group(); dongLayer.userData.items = [];
  const gg = guGroups.find(g => g.userData.region === gu), top = .8 + (guInfo(gu.name) ? .4 : .18) + .5 + .003;
  for (const d of sdongs.filter(x => x.gu === gu.name)) {
    const g = build(d, .06, top, C.gu.clone()); g.userData.dong = d;
    g.children.forEach(o => { if (o.isMesh) o.userData.group = g; });
    const c = centroid(d.polys); const l = label(d.name, '', c, top + .1, false); g.add(l); g.userData.lbl = l; g.userData.top = top;
    dongLayer.add(g); dongLayer.userData.items.push(g);
  }
  if (gg) gg.position.y = .5;
  seoul.add(dongLayer); updateDongLayer();
}
function updateDongLayer() {
  if (!dongLayer) return;
  const items = dongLayer.userData.items, v = items.map(g => peopleAt(g.userData.dong.code)), lo = Math.min(...v), hi = Math.max(...v);
  items.forEach((g, i) => {
    const k = hi > lo ? (v[i] - lo) / (hi - lo) : 0, sel = pickDong?.code === g.userData.dong.code;
    g.userData.mat.color.copy(sel ? new THREE.Color('#0e1726') : layerOn ? C.gu.clone().lerp(C.open, k) : new THREE.Color('#f3f5f7'));
    const sz = layerOn ? 1 + k * 7 : 1;
    g.children.forEach(o => { if (!o.isCSS2DObject) o.scale.z = sz; });
    g.userData.lbl.position.y = g.userData.top + .06 * sz + .08;
    const el = g.userData.lbl.element; el.className = 'map-lbl' + (sel ? ' hot' : '');
    el.firstChild.textContent = g.userData.dong.name; let em = el.querySelector('em'); if (!em) { em = document.createElement('em'); el.appendChild(em); }
    em.textContent = layerOn && series(g.userData.dong.code) ? fmt(v[i]) + '명' : '';
  });
}
function timeBar() {
  const show = data && level !== 'nation' && mode === 'rider' && sdongs.length > 0;
  $('map-time').hidden = !show; if (!show) return;
  $('map-layer').checked = layerOn; $('map-hour').value = hour; $('map-hour-t').textContent = hourLabel(hour);
  $('map-wd').setAttribute('aria-pressed', !weekend); $('map-we').setAttribute('aria-pressed', weekend);
}
function bars(code) {
  const sv = series(code); if (!sv) return '<p class="sub">이 동은 사람 수 자료가 없어요(서울만 있어요).</p>';
  const mx = Math.max(...sv), pk = sv.indexOf(mx), res = people[code].res, n = sv[hour];
  return `<p class="map-now"><b>${weekend ? '주말' : '평일'} ${hourLabel(hour)} · 약 ${fmt(n)}명</b>${res ? ` <span class="sub">주민등록 ${fmt(res)}명의 ${(n / res).toFixed(1)}배</span>` : ''}</p>
    <div class="map-bars" role="img" aria-label="시간대별 사람 수, 가장 많은 때 ${hourLabel(pk)}">${sv.map((x, h) => `<i class="${h === hour ? 'on' : h === pk ? 'pk' : ''}" style="height:${Math.max(4, x / mx * 100).toFixed(0)}%" title="${hourLabel(h)} ${fmt(x)}명"></i>`).join('')}</div>
    <div class="map-bars-x"><span>0시</span><span>6시</span><span>12시</span><span>18시</span><span>23시</span></div>
    <p class="sub">가장 많은 때 ${hourLabel(pk)} · 약 ${fmt(mx)}명. 그 시각 그 동에 머문 사람 수예요(주문 수가 아니에요).</p>`;
}
const peopleSrc = () => peopleMeta ? `<p class="sub small">사람 수: ${esc(peopleMeta.source)} · ${esc(peopleMeta.month)} 한 달 평균 · <a href="${esc(peopleMeta.url)}" target="_blank" rel="noopener noreferrer">원본</a></p>` : '';
function dongCard(d) {
  const dio = dongIdx.find(x => x.code === d.code);
  return `<section class="card"><h2>${esc(d.name)} <span class="sub">${esc(d.gu)}</span></h2>${bars(d.code)}
    ${dio ? `<p><button type="button" class="btn red small" data-dong="${esc(d.code)}">□ 디오라마로 보기</button></p>` : ''}${peopleSrc()}</section>`;
}
function marketCard() {
  if (!market) return '';
  const jo = v => (v / 1e12).toFixed(1) + '조 원';
  return `<section class="card"><h2>${esc(market.title)} <span class="sub">${esc(market.month.replace('-', '년 '))}월</span></h2>
    <div class="map-kpis"><div><b>${jo(market.foodKrw)}</b><span>온라인 음식서비스 거래액 · 1년 전보다 ${market.foodYoY > 0 ? '+' : ''}${market.foodYoY}%</span></div>
    <div><b>${market.foodShare}%</b><span>온라인쇼핑 전체 중 음식서비스</span></div>
    <div><b>${market.foodMobileShare}%</b><span>음식서비스 중 모바일 주문(${esc(market.foodMobileMonth.slice(5))}월)</span></div></div>
    <p class="sub">${esc(market.note)}</p><p class="sub small">출처: <a href="${esc(market.url)}" target="_blank" rel="noopener noreferrer">${esc(market.source)}</a></p></section>`;
}

// ── 동 디오라마(게임에서 구운 공개판) ──
const dongsOf = gu => dongIdx.filter(d => d.gu === gu).sort((a, b) => a.name.localeCompare(b.name, 'ko'));
function fitM(w, d, elev = 52) {
  const t = Math.tan(camera.fov * Math.PI / 360), dist = Math.max(d, w / camera.aspect) / (2 * t) * .9, e = elev * Math.PI / 180;
  return [[0, Math.sin(e) * dist, Math.cos(e) * dist], [0, 0, 0]];
}
async function enterDong(d) {
  const seq = ++loadSeq;
  level = 'dong'; dongPick = d; note = '';
  nation.visible = false; seoul.visible = false; $('map-hint').hidden = true; $('map-legend').hidden = true;
  timeBar(); draw(); stage.scrollIntoView({ behavior: 'smooth', block: 'start' });
  try {
    const grp = await loadDong(`/dong/pdong-${d.code}.bin`);
    if (seq !== loadSeq || level !== 'dong') { disposeDong(grp); return; }
    if (dongGroup) { scene.remove(dongGroup); disposeDong(dongGroup); }
    dongGroup = grp; scene.add(grp); d.buildings = grp.userData.buildings;
    camera.far = 40000; camera.updateProjectionMatrix(); controls.minDistance = 30; controls.maxDistance = 8000;
    flyTo(fitM((d.e - d.w) * 111200 * Math.cos(d.lat * Math.PI / 180), (d.n - d.s) * 111200), 900);
  } catch (err) { if (seq === loadSeq) note = err.message || '디오라마를 열지 못했어요.'; }
  if (seq === loadSeq) draw();
}
function leaveDong() {
  loadSeq++;
  if (dongGroup) { scene.remove(dongGroup); disposeDong(dongGroup); dongGroup = null; }
  nation.visible = true; $('map-legend').hidden = false;
  camera.far = 2000; camera.updateProjectionMatrix(); controls.minDistance = 4; controls.maxDistance = 700;
}
function leaveDongPrep() { for (const g of guGroups) g.userData.lbl.visible = false; }
const dongButtons = (list, cur) => `<div class="map-dongs">${list.map(d => `<button type="button" class="btn small ${d.code === cur ? '' : 'ghost'}" data-dong="${esc(d.code)}">${esc(d.name)}</button>`).join('')}</div>`;
function dongPanel() {
  const d = dongPick, list = dongsOf(d.gu);
  return `<h2 class="map-h">${esc(d.gu)} ${esc(d.name)} <span class="chip">디오라마</span></h2>
    <p class="sub">${dongGroup ? `건물 ${(d.buildings || 0).toLocaleString()}채 · 끌어서 돌리고, 두 손가락으로 키워 보세요.` : '디오라마를 불러오는 중이에요… (약 ' + d.kb.toLocaleString() + ' KB)'}</p>
    <section class="card"><h2>${esc(d.gu)}의 다른 동</h2>${dongButtons(list, d.code)}
    <p><button type="button" class="btn ghost small" data-go="gu">← ${esc(d.gu)} 지도로</button></p></section>
    <section class="card"><h2>시간대별 사람 수</h2>${bars(d.code)}${peopleSrc()}</section>
    <p class="sub small">${esc(dongSrc)}. 건물 높이 · 색 · 길 폭은 보기 좋게 고른 값이에요.</p>`;
}

const ray = new THREE.Raycaster(), ptr = new THREE.Vector2(); let down = null;
renderer.domElement.addEventListener('pointerdown', e => { down = [e.clientX, e.clientY]; });
renderer.domElement.addEventListener('pointerup', e => {
  if (!down || Math.hypot(e.clientX - down[0], e.clientY - down[1]) > 8 || !controls.enabled || level === 'dong') return;
  const r = renderer.domElement.getBoundingClientRect(); ptr.set((e.clientX - r.left) / r.width * 2 - 1, -(e.clientY - r.top) / r.height * 2 + 1);
  ray.setFromCamera(ptr, camera);
  if (level === 'gu' && dongLayer) {
    const dh = ray.intersectObjects(dongLayer.userData.items.flatMap(g => g.children.filter(o => o.isMesh)))[0];
    if (dh) { pickDong = dh.object.userData.group.userData.dong; updateDongLayer(); draw(); panel.scrollIntoView({ behavior: 'smooth', block: 'start' }); return; }
  }
  const pool = (level === 'nation' ? provGroups : guGroups).filter(g => g.visible).flatMap(g => g.children.filter(o => o.isMesh));
  const hit = ray.intersectObjects(pool)[0]; if (!hit) return;
  let region = hit.object.userData.group.userData.region;
  // 서울은 전국 지도에서 작으니 둘레를 눌러도 서울로
  if (level === 'nation' && Math.hypot(hit.point.x - seoulC[0], hit.point.z + seoulC[1]) < 18) region = data.provinces.find(p => p.code === '11');
  if (level === 'nation') { if (region.code === '11') go('seoul'); else { pick = region; note = ''; draw(); } } else go('gu', region);
});
function resize() { const w = stage.clientWidth, h = stage.clientHeight; renderer.setSize(w, h, false); labels.setSize(w, h); camera.aspect = w / h; camera.updateProjectionMatrix(); }
const ro = new ResizeObserver(resize); ro.observe(stage);
function render(now) {
  if (fly) { const k = Math.min(1, (now - fly.t0) / fly.ms), e = k < .5 ? 2 * k * k : 1 - (-2 * k + 2) ** 2 / 2;
    camera.position.lerpVectors(fly.p0, fly.p1, e); controls.target.lerpVectors(fly.q0, fly.q1, e); if (k === 1) fly = null; }
  controls.update(); renderer.render(scene, camera); labels.render(scene, camera); requestAnimationFrame(render);
}

// ── 아래 판 ──
const opts = (name, list, type, checked) => list.map(t => `<label><input type="${type}" name="${name}" value="${esc(t)}" ${checked(t) ? 'checked' : ''}>${esc(t)}</label>`).join('');
function form(prov, gu, title) {
  const old = state.mine.find(m => m.prov === prov && (m.gu || null) === (gu || null));
  return `<form class="card map-wish" data-prov="${esc(prov)}" data-gu="${esc(gu || '')}">
    <h2>${esc(title)}에서 타고 싶어요</h2>
    <fieldset><legend>한 주에 보통 몇 건 타세요?</legend><div class="map-opts">${opts('band', BANDS, 'radio', t => t === (old?.band || '100~200건'))}</div></fieldset>
    <fieldset><legend>주로 타는 때</legend><div class="map-opts">${opts('times', TIMES, 'checkbox', t => (old?.times || '').split(',').includes(t))}</div></fieldset>
    <fieldset><legend>지금은</legend><div class="map-opts">${opts('current', CURRENTS, 'radio', t => t === (old?.current || '배민커넥트'))}</div></fieldset>
    <button class="btn red wide" type="submit">${old ? '희망 신청 바꾸기' : '희망 신청 남기기'}</button>
    <p class="sub">이름 · 전화번호는 받지 않아요. 지사가 열리면 놀러오는 방에서 먼저 알려 드려요.</p></form>`;
}
const placeName = m => m.gu ? `서울 ${m.gu}` : (SHORT[m.prov] || m.prov);
const mineList = () => state.mine.length ? `<section class="card"><h2>내가 남긴 희망 지역</h2><ul class="map-mine">${state.mine.map(m =>
  `<li><span><b>${esc(placeName(m))}</b> · ${esc(m.band)}${m.times ? ' · ' + esc(m.times.replaceAll(',', ' ')) : ''}</span><button type="button" class="link-red" data-del="${m.id}">취소</button></li>`).join('')}</ul></section>` : '';
function riderPanel() {
  if (level === 'nation') {
    if (pick) return `<h2 class="map-h">${esc(pick.name)} <span class="chip">${esc(PLAN[pick.code]?.[1] || '준비 중')}</span></h2>
      <p class="sub">아직 지사가 없어요. 이 지역에서 타고 싶은 분이 모이면 지사장을 찾아 열어요. 신청이 많을수록 빨리 열려요. <a href="/boss?prov=${esc(pick.code)}">이 지역 지사장 신청 ›</a></p>
      <div class="map-grid">${form(pick.code, null, pick.name)}<div>${mineList()}</div></div>`;
    return `<h2 class="map-h">어디서 타고 싶으세요?</h2><p class="sub">지금은 서울에서 먼저 모집해요. 서울을 누르면 구까지 들어가요. 다른 지역도 눌러서 희망 신청을 남길 수 있어요.</p>
      <p><button type="button" class="btn red" data-go="seoul">서울로 들어가기</button></p>${mineList()}${marketCard()}`;
  }
  if (level === 'seoul') return `<h2 class="map-h">서울 · 구를 골라 주세요</h2><p class="sub">${layerOn ? `색이 진할수록 ${weekend ? '주말' : '평일'} ${hourLabel(hour)}에 사람이 많은 구예요. 시간을 옮겨 가며 보세요.` : '빨간 곳은 지사가 있는 곳, 연한 빨강은 지사를 준비하는 곳이에요. 나머지 구도 희망 신청을 받아요. 「시간대별 사람 수」를 켜면 시각마다 사람이 몰리는 곳이 보여요.'}</p>${mineList()}${peopleSrc()}`;
  const i = guInfo(pick.name);
  const about = i?.open
    ? `<section class="card"><h2>${i.no}호 지사 미션</h2><p class="sub">주 100건을 넘기면 건마다 +1,000원, 200건까지(최대 10만 원). 조건은 건수 하나뿐이에요. 출근 체크 · 제재는 없어요.</p><a class="btn ghost small" href="/b/${i.no}">지사 소개 보기</a></section>`
    : i ? `<section class="card"><h2>${i.no}호 지사를 준비하고 있어요</h2><p class="sub">여기서 타면서 지사를 맡아 보고 싶은 분은 놀러오는 방에서 대표에게 말 걸어 주세요. 홍달이 지사 웹 · 정산 도구를 같이 드려요.</p><a class="btn small" href="/boss?gu=${encodeURIComponent(pick.name)}">△ 지사장 신청하기</a></section>`
    : `<section class="card"><h2>아직 지사가 없어요</h2><p class="sub">희망 신청이 모이면 지사장을 찾아 이 동네에도 지사를 열어요. 직접 지사를 맡아 보고 싶다면 신청해 주세요.</p><a class="btn small ghost" href="/boss?gu=${encodeURIComponent(pick.name)}">△ 지사장 신청하기</a></section>`;
  const dl = dongsOf(pick.name);
  const dioCard = dl.length ? `<section class="card"><h2>□ 동 디오라마</h2><p class="sub">게임에서 구운 동네 모형이에요. 동을 누르면 3D로 열려요.</p>${dongButtons(dl)}</section>` : '';
  const hint = pickDong ? '' : `<p class="sub">지도에서 동을 누르면 그 동의 시간대별 사람 수가 나와요.</p>`;
  return `<h2 class="map-h">${esc(pick.name)} <span class="chip ${i?.open ? 'hot' : ''}">${esc(i?.txt || '희망 신청 받는 중')}</span></h2>
    ${hint}${pickDong ? dongCard(pickDong) : ''}${dioCard}<div class="map-grid">${form('11', pick.name, pick.name)}<div>${about}${mineList()}</div></div>`;
}
function ownerPanel() {
  const o = state.owner; if (!o) return '';
  const prov = o.byProvince.slice(0, 8), max = Math.max(1, ...prov.map(p => p.count));
  return `<h2 class="map-h">대표 · 지사장 한눈에 <span class="chip">희망 신청 ${o.total}건</span></h2>
  <p class="sub">지도 색은 희망 신청 수예요. 수락률 · 칸 채움은 배민 자료가 들어오면 여기에 더해요.</p>
  <section class="card"><h2>지사</h2><table class="tbl map-stack"><thead><tr><th>지사</th><th>상태</th><th>지사장</th><th class="num">기사님</th><th class="num">이번 주 건수</th><th class="num">희망 신청</th></tr></thead><tbody>
  ${o.branches.map(b => `<tr><td data-l="지사"><b>${b.no}호 ${esc(b.name)}</b> <span class="sub">${esc(b.districts.join(' · '))}</span></td><td data-l="상태">${b.open ? '운영' : '준비 중'} · ${esc(b.grade)}</td><td data-l="지사장">${esc(b.manager || '찾는 중')}</td><td class="num" data-l="기사님">${b.riders}명</td><td class="num" data-l="이번 주 건수">${b.weekDeliveries.toLocaleString()}건</td><td class="num" data-l="희망 신청">${b.wishes}건</td></tr>`).join('')}
  </tbody></table></section>
  <div class="map-grid"><section class="card"><h2>시도별 희망 신청</h2>${prov.length ? prov.map(p => `<div class="map-row"><span>${esc(SHORT[p.key] || p.key)}</span><i style="width:${(p.count / max * 100).toFixed(0)}%"></i><b>${p.count}</b></div>`).join('') : '<p class="sub">아직 없어요.</p>'}</section>
  <section class="card"><h2>주 건수 구간</h2>${o.byBand.length ? o.byBand.map(p => `<div class="map-row"><span>${esc(p.key)}</span><i style="width:${(p.count / Math.max(1, o.total) * 100).toFixed(0)}%"></i><b>${p.count}</b></div>`).join('') : '<p class="sub">아직 없어요.</p>'}</section></div>`;
}
function draw() {
  const parts = [`<button type="button" data-go="nation">전국</button>`];
  if (level !== 'nation') parts.push(`<span>›</span><button type="button" data-go="seoul">서울</button>`);
  if (level === 'gu') parts.push(`<span>›</span><span>${esc(pick.name)}</span>`);
  if (level === 'dong') parts.push(`<span>›</span><button type="button" data-go="gu">${esc(dongPick.gu.replace(/구$/, ''))}</button><span>›</span><span>${esc(dongPick.name)}</span>`);
  $('map-crumb').innerHTML = controls.enabled ? parts.join('') : '';
  $('map-modes').hidden = !state.owner;
  panel.innerHTML = (note ? `<p class="chip ok map-note">${esc(note)}</p>` : '') + (!data ? '<p class="sub">지도를 불러오는 중이에요…</p>' : level === 'dong' ? dongPanel() : mode === 'owner' ? ownerPanel() : riderPanel());
}
async function post(url, body) {
  body.append('__RequestVerificationToken', token);
  const r = await fetch(url, { method: 'POST', body, credentials: 'same-origin' });
  if (!r.ok) throw new Error(r.status);
  const j = await r.json(); state = j.state; return j.error;
}
panel.addEventListener('submit', async e => {
  e.preventDefault(); const f = e.target.closest('form.map-wish'); if (!f) return;
  const fd = new FormData(f); fd.append('prov', f.dataset.prov); fd.append('gu', f.dataset.gu);
  try { const err = await post('/map/wish', fd); note = err || `${f.dataset.gu ? '서울 ' + f.dataset.gu : SHORT[f.dataset.prov]} 희망 신청을 남겼어요.`; }
  catch { note = '남기지 못했어요. 잠시 뒤 다시 눌러 주세요.'; }
  relabel(); paint(); draw();
});
document.addEventListener('click', async e => {
  const dn = e.target.closest('[data-dong]'); if (dn && dn.closest('#map-panel')) { const d = dongIdx.find(x => x.code === dn.dataset.dong); if (d) { if (level !== 'dong') leaveDongPrep(); enterDong(d); } return; }
  const g = e.target.closest('[data-go]'); if (g && (g.closest('#map-crumb') || g.closest('#map-panel'))) { if (g.dataset.go === 'gu') go('gu', lastGu); else go(g.dataset.go); return; }
  const d = e.target.closest('[data-del]'); if (d) { const fd = new FormData(); fd.append('id', d.dataset.del); try { await post('/map/wish/remove', fd); note = '취소했어요.'; } catch { note = '취소하지 못했어요.'; } paint(); draw(); }
});
function setMode(m) { mode = m; $('map-rider').setAttribute('aria-pressed', m === 'rider'); $('map-owner').setAttribute('aria-pressed', m === 'owner'); timeBar(); paint(); draw(); }
$('map-rider').onclick = () => setMode('rider'); $('map-owner').onclick = () => setMode('owner');
const retime = () => { $('map-hour-t').textContent = hourLabel(hour); timeBar(); paint(); updateDongLayer(); draw(); };
$('map-layer').onchange = e => { layerOn = e.target.checked; retime(); };
$('map-hour').oninput = e => { hour = +e.target.value; retime(); };
$('map-wd').onclick = () => { weekend = false; retime(); }; $('map-we').onclick = () => { weekend = true; retime(); };
function open() { $('map-gate').classList.add('gone'); controls.enabled = true; go('nation'); }
$('map-sq').addEventListener('click', open); $('map-sq').addEventListener('keydown', e => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); open(); } });

draw();
const soft = (u, empty) => fetch(u).then(r => r.ok ? r.json() : empty).catch(() => empty);
Promise.all([fetch('/data/regions.json').then(r => r.json()), fetch('/map/state', { credentials: 'same-origin' }).then(r => r.json()), soft('/data/dongs.json', { dongs: [] }),
  soft('/map/people', { dongs: [] }), soft('/data/seoul-dongs.json', { dongs: [] }), soft('/data/market.json', null)])
  .then(([d, s, dg, pp, sd, mk]) => {
    state = s; dongIdx = dg.dongs || []; dongSrc = dg.source || ''; market = mk;
    for (const x of pp.dongs || []) people[x.c] = x; peopleMeta = pp.month ? pp : null; sdongs = sd.dongs || [];
    setup(d); if (location.hash === '#open') open();
  })
  .catch(() => { panel.innerHTML = '<p class="sub">지도를 불러오지 못했어요. 새로고침해 주세요.</p>'; });
