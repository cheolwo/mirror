// 홍달 공개판 동 디오라마 읽기(12-05). 게임과 같은 파일: HDIZ(원시 deflate) 안에 HDIO v2 메시.
// 공개 자료로만 구운 것(make_public_dong.py): 건물 국토부 GIS건물통합정보 · 길 표준노드링크 · 경계 admdongkor · 녹지 ESA WorldCover.
// 게임 좌표는 x = 동쪽(m), z = 북쪽(m), 원점 = 동 가운데. three.js에서는 z를 뒤집는다(북쪽 = -z).
import * as THREE from 'https://cdn.jsdelivr.net/npm/three@0.170.0/+esm';

async function inflate(bytes) {
  const ds = new DecompressionStream('deflate-raw');
  const stream = new Blob([bytes]).stream().pipeThrough(ds);
  return new Uint8Array(await new Response(stream).arrayBuffer());
}

export async function loadDong(url) {
  const res = await fetch(url);
  if (!res.ok) throw new Error('디오라마를 받지 못했어요 (' + res.status + ')');
  const buf = new Uint8Array(await res.arrayBuffer());
  if (String.fromCharCode(...buf.subarray(0, 4)) !== 'HDIZ') throw new Error('디오라마 파일 형식이 달라요');
  const rawLen = new DataView(buf.buffer, buf.byteOffset + 8, 4).getInt32(0, true);
  const raw = await inflate(buf.subarray(44));
  if (raw.length !== rawLen) throw new Error('디오라마 파일이 깨졌어요');
  const dv = new DataView(raw.buffer, raw.byteOffset, raw.byteLength);
  if (String.fromCharCode(...raw.subarray(0, 4)) !== 'HDIO' || dv.getInt32(4, true) !== 2) throw new Error('디오라마 판이 달라요');
  let o = 64;
  const buildings = dv.getInt32(56, true);
  const nv = dv.getInt32(o, true); o += 4;
  const pos = new Float32Array(raw.slice(o, o + nv * 12).buffer); o += nv * 12;
  const col = raw.slice(o, o + nv * 4); o += nv * 4;
  o += nv * 16;                                        // uv · uv2(게임 셰이더용) 건너뜀
  const nt = dv.getInt32(o, true); o += 4;
  const tri = new Uint32Array(raw.slice(o, o + nt * 4).buffer); o += nt * 4;
  const ns = dv.getInt32(o, true); o += 4;
  const spos = new Float32Array(raw.slice(o, o + ns * 12).buffer); o += ns * 12;
  const nst = dv.getInt32(o, true); o += 4;
  const stri = new Uint32Array(raw.slice(o, o + nst * 4).buffer);
  for (let i = 2; i < pos.length; i += 3) pos[i] = -pos[i];
  for (let i = 2; i < spos.length; i += 3) spos[i] = -spos[i];

  const group = new THREE.Group();
  const g = new THREE.BufferGeometry();
  g.setAttribute('position', new THREE.BufferAttribute(pos, 3));
  g.setAttribute('color', new THREE.BufferAttribute(col, 4, true));
  g.setIndex(new THREE.BufferAttribute(tri, 1));
  g.computeBoundingBox();
  group.add(new THREE.Mesh(g, new THREE.MeshBasicMaterial({ vertexColors: true, side: THREE.DoubleSide })));
  if (nst > 0) {
    const sg = new THREE.BufferGeometry();
    sg.setAttribute('position', new THREE.BufferAttribute(spos, 3));
    sg.setIndex(new THREE.BufferAttribute(stri, 1));
    group.add(new THREE.Mesh(sg, new THREE.MeshBasicMaterial({ color: 0x000000, transparent: true, opacity: .28, depthWrite: false, side: THREE.DoubleSide })));
  }
  group.userData = { buildings, box: g.boundingBox };
  return group;
}

export function disposeDong(group) {
  group?.traverse(o => { o.geometry?.dispose(); o.material?.dispose(); });
}
