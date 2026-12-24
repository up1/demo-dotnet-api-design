// สูตรที่ 1: ค่าเฉลี่ย
function getAverageCenter(points) {
  if (points.length === 0) return null;

  const sum = points.reduce(
    (acc, p) => ({ lat: acc.lat + p.lat, lng: acc.lng + p.lng }),
    { lat: 0, lng: 0 }
  );

  return { lat: sum.lat / points.length, lng: sum.lng / points.length };
}

// สูตรที่ 2: คิดตามความโค้งของโลก
function getGeographicCenter(points) {
  if (points.length === 0) return null;

  const toRad = (deg) => (deg * Math.PI) / 180;
  const toDeg = (rad) => (rad * 180) / Math.PI;

  let x = 0;
  let y = 0;
  let z = 0;

  for (const { lat, lng } of points) {
    const phi = toRad(lat);
    const lambda = toRad(lng);
    x += Math.cos(phi) * Math.cos(lambda);
    y += Math.cos(phi) * Math.sin(lambda);
    z += Math.sin(phi);
  }

  x /= points.length;
  y /= points.length;
  z /= points.length;

  return {
    lat: toDeg(Math.atan2(z, Math.hypot(x, y))),
    lng: toDeg(Math.atan2(y, x)),
  };
}

const locations = [
  { lat: 1, lng: 2 },
  { lat: 1, lng: 2 },
  { lat: 1, lng: 2 },
];

console.log(getAverageCenter(locations));    // { lat: 1, lng: 2 }
console.log(getGeographicCenter(locations)); // ประมาณ { lat: 1, lng: 2 } (อาจมีเศษทศนิยมเล็กน้อย)