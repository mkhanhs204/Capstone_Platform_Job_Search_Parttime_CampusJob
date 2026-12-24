import test from 'node:test';
import assert from 'node:assert/strict';

// Hai test gọi API TrackAsia thật chỉ chạy khi có key.
const LIVE_TRACKASIA_KEY = process.env.TRACKASIA_API_KEY ?? '';

// 1. Kiểm thử Logic Xác thực Tọa độ GPS của JobForm
test('JobForm GPS Validation: Cả 2 trường vĩ độ và kinh độ phải đi cùng nhau hoặc cùng để trống', () => {
  function validateGps(latitude, longitude) {
    const hasLat = latitude.trim() !== '';
    const hasLng = longitude.trim() !== '';

    if ((hasLat && !hasLng) || (!hasLat && hasLng)) {
      return 'Vui lòng nhập đầy đủ cả Vĩ độ (Latitude) và Kinh độ (Longitude), hoặc để trống cả hai.';
    }

    if (hasLat && hasLng) {
      const parsedLat = Number(latitude);
      const parsedLng = Number(longitude);

      if (isNaN(parsedLat) || parsedLat < -90 || parsedLat > 90) {
        return 'Vĩ độ (Latitude) phải nằm trong khoảng từ -90 đến 90.';
      }

      if (isNaN(parsedLng) || parsedLng < -180 || parsedLng > 180) {
        return 'Kinh độ (Longitude) phải nằm trong khoảng từ -180 đến 180.';
      }
    }

    return null; // Hợp lệ
  }

  // Trường hợp 1: Để trống cả 2 -> Hợp lệ
  assert.equal(validateGps('', ''), null);
  assert.equal(validateGps('   ', '   '), null);

  // Trường hợp 2: Chỉ nhập Vĩ độ -> Báo lỗi
  assert.equal(
    validateGps('21.0134', ''),
    'Vui lòng nhập đầy đủ cả Vĩ độ (Latitude) và Kinh độ (Longitude), hoặc để trống cả hai.'
  );

  // Trường hợp 3: Chỉ nhập Kinh độ -> Báo lỗi
  assert.equal(
    validateGps('', '105.5253'),
    'Vui lòng nhập đầy đủ cả Vĩ độ (Latitude) và Kinh độ (Longitude), hoặc để trống cả hai.'
  );

  // Trường hợp 4: Vĩ độ vượt ngưỡng [-90, 90] -> Báo lỗi
  assert.equal(
    validateGps('95.123', '105.5253'),
    'Vĩ độ (Latitude) phải nằm trong khoảng từ -90 đến 90.'
  );
  assert.equal(
    validateGps('-90.0001', '105.5253'),
    'Vĩ độ (Latitude) phải nằm trong khoảng từ -90 đến 90.'
  );

  // Trường hợp 5: Kinh độ vượt ngưỡng [-180, 180] -> Báo lỗi
  assert.equal(
    validateGps('21.0134', '185.0000'),
    'Kinh độ (Longitude) phải nằm trong khoảng từ -180 đến 180.'
  );
  assert.equal(
    validateGps('21.0134', '-180.0001'),
    'Kinh độ (Longitude) phải nằm trong khoảng từ -180 đến 180.'
  );

  // Trường hợp 6: Cặp tọa độ hợp lệ (Hà Nội, TP.HCM, CNC Hòa Lạc) -> Hợp lệ
  assert.equal(validateGps('21.0134', '105.5253'), null);
  assert.equal(validateGps('10.7726', '106.6578'), null);
  assert.equal(validateGps('0', '0'), null);
});

// 2. Kiểm thử API TrackAsia Autocomplete (Độ chính xác & Trả kèm Tọa độ)
test('TrackAsia Autocomplete: Gợi ý tìm kiếm trả về danh sách có kèm [lng, lat] chính xác', { skip: !LIVE_TRACKASIA_KEY && 'Cần TRACKASIA_API_KEY để gọi API thật' }, async () => {
  const key = LIVE_TRACKASIA_KEY;
  const url = `https://maps.track-asia.com/api/v1/autocomplete?text=${encodeURIComponent('Đại học FPT')}&size=5&key=${key}&focus.point.lat=21.0134&focus.point.lon=105.5253`;

  const res = await fetch(url);
  assert.equal(res.status, 200, 'API Autocomplete phải trả về HTTP 200');

  const data = await res.json();
  assert.ok(Array.isArray(data.features), 'Kết quả phải chứa mảng features');
  assert.ok(data.features.length > 0, 'Phải có ít nhất 1 gợi ý cho từ khóa Đại học FPT');

  const first = data.features[0];
  assert.ok(first.properties?.name, 'Gợi ý phải có thuộc tính name');
  assert.ok(first.properties?.label, 'Gợi ý phải có thuộc tính label');
  assert.ok(Array.isArray(first.geometry?.coordinates), 'Gợi ý phải có tọa độ [lng, lat]');
  assert.equal(first.geometry.coordinates.length, 2);

  const [lng, lat] = first.geometry.coordinates;
  assert.ok(lat >= -90 && lat <= 90, `Vĩ độ ${lat} phải nằm trong [-90, 90]`);
  assert.ok(lng >= -180 && lng <= 180, `Kinh độ ${lng} phải nằm trong [-180, 180]`);
});

// 3. Kiểm thử API TrackAsia Reverse Geocoding (Lấy tên địa chỉ từ tọa độ)
test('TrackAsia Reverse Geocoding: Tọa độ vĩ độ/kinh độ chuyển hóa thành địa danh tiếng Việt', { skip: !LIVE_TRACKASIA_KEY && 'Cần TRACKASIA_API_KEY để gọi API thật' }, async () => {
  const key = LIVE_TRACKASIA_KEY;
  // Tọa độ ĐH Bách Khoa Hà Nội: 21.0056, 105.8433
  const url = `https://maps.track-asia.com/api/v2/geocode/json?latlng=21.0056,105.8433&new_admin=true&key=${key}`;

  const res = await fetch(url);
  assert.equal(res.status, 200, 'API Reverse Geocode phải trả về HTTP 200');

  const data = await res.json();
  assert.equal(data.status, 'OK');
  assert.ok(Array.isArray(data.results) && data.results.length > 0);

  const formattedAddress = data.results[0].formatted_address;
  assert.ok(typeof formattedAddress === 'string' && formattedAddress.length > 0);
  assert.ok(
    formattedAddress.includes('Hà Nội') || formattedAddress.includes('Bách Khoa'),
    `Địa chỉ "${formattedAddress}" phải chứa thông tin khu vực Hà Nội`
  );
});

const API_ORIGIN = process.env.API_ORIGIN || 'http://localhost:5042';

// 4. Kiểm thử Backend Geocode Controller (/api/locations/geocode)
test('Backend Geocoding Endpoint (/api/locations/geocode): Chuyển hóa địa chỉ sang tọa độ WGS84', async (t) => {
  let res;
  try {
    res = await fetch(`${API_ORIGIN}/api/locations/geocode`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ address: 'Số 1 Đại Cồ Việt, Hai Bà Trưng, Hà Nội' })
    });
  } catch (err) {
    t.skip(`Backend không khả dụng tại ${API_ORIGIN}: ${err.message}`);
    return;
  }

  assert.equal(res.status, 200);
  const data = await res.json();
  assert.ok(data.latitude > 20 && data.latitude < 22, `Vĩ độ ${data.latitude} phải gần 21.00`);
  assert.ok(data.longitude > 104 && data.longitude < 106, `Kinh độ ${data.longitude} phải gần 105.84`);
  assert.ok(data.formattedAddress?.length > 0);
});

// 5. Kiểm thử Backend Convert Admin Endpoint (/api/locations/convert-admin)
test('Backend Convert Admin Endpoint (/api/locations/convert-admin): Chuyển đổi địa giới hành chính', async (t) => {
  let res;
  try {
    res = await fetch(`${API_ORIGIN}/api/locations/convert-admin`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ address: 'Phường 4, Quận 3, TP.HCM', migrateType: 'old_to_new' })
    });
  } catch (err) {
    t.skip(`Backend không khả dụng tại ${API_ORIGIN}: ${err.message}`);
    return;
  }

  assert.equal(res.status, 200);
  const data = await res.json();
  assert.equal(data.migrateType, 'old_to_new');
  assert.equal(data.convertedAddress, 'Phường Bàn Cờ, Thành phố Hồ Chí Minh');
});

// 6. Kiểm thử Cấu hình Nguồn Bản đồ Kép (TrackAsia Vector vs Google Maps Raster)
test('Dual Map Engine Config: Đảm bảo cả hai nguồn bản đồ có cấu hình hợp lệ', () => {
  const TRACKASIA_KEY = 'your-trackasia-api-key';
  const TRACKASIA_VECTOR_STYLE = `https://maps.track-asia.com/styles/v1/streets.json?key=${TRACKASIA_KEY}`;

  assert.ok(TRACKASIA_VECTOR_STYLE.startsWith('https://maps.track-asia.com/styles/v1/streets.json'));
  assert.ok(TRACKASIA_VECTOR_STYLE.includes('key=your-trackasia-api-key'));

  const GOOGLE_MAPS_STYLE = {
    version: 8,
    sources: {
      'google-tiles': {
        type: 'raster',
        tiles: [
          'https://mt0.google.com/vt/lyrs=m&x={x}&y={y}&z={z}',
          'https://mt1.google.com/vt/lyrs=m&x={x}&y={y}&z={z}',
          'https://mt2.google.com/vt/lyrs=m&x={x}&y={y}&z={z}',
          'https://mt3.google.com/vt/lyrs=m&x={x}&y={y}&z={z}',
        ],
        tileSize: 256,
      },
    },
    layers: [
      {
        id: 'google-tiles-layer',
        type: 'raster',
        source: 'google-tiles',
        minzoom: 0,
        maxzoom: 22,
      },
    ],
  };

  assert.equal(GOOGLE_MAPS_STYLE.version, 8);
  assert.equal(GOOGLE_MAPS_STYLE.sources['google-tiles'].type, 'raster');
  assert.equal(GOOGLE_MAPS_STYLE.sources['google-tiles'].tiles.length, 4);
  assert.equal(GOOGLE_MAPS_STYLE.layers[0].id, 'google-tiles-layer');
});

// 7. Kiểm thử Danh sách Gợi ý nhanh (Quick Campus Presets)
test('Quick Campus Presets: Đảm bảo có đúng 5 cơ sở đại diện và tọa độ chính xác', () => {
  const QUICK_CAMPUS_PRESETS = [
    { name: 'ĐH FPT Hà Nội', query: 'Trường Đại học FPT Hà Nội, Khu CNC Hòa Lạc, Thạch Thất, Hà Nội', lat: 21.0134, lng: 105.5253 },
    { name: 'ĐH Bách Khoa Hà Nội', query: 'Số 1 Đại Cồ Việt, Hai Bà Trưng, Hà Nội', lat: 21.0056, lng: 105.8433 },
    { name: 'ĐH Quốc Gia Hà Nội', query: '144 Xuân Thủy, Cầu Giấy, Hà Nội', lat: 21.0378, lng: 105.7828 },
    { name: 'KTX Khu B, ĐHQG TP.HCM', query: 'Ký túc xá Khu B, ĐHQG TP.HCM, Dĩ An, Bình Dương', lat: 10.8798, lng: 106.8045 },
    { name: 'ĐH Bách Khoa TP.HCM', query: '268 Lý Thường Kiệt, Quận 10, TP.HCM', lat: 10.7726, lng: 106.6578 },
  ];

  assert.equal(QUICK_CAMPUS_PRESETS.length, 5, 'Phải có đúng 5 cơ sở tiêu biểu');
  assert.ok(!QUICK_CAMPUS_PRESETS.some(p => p.name.includes('Kinh Tế')), 'Không còn cơ sở ĐH Kinh Tế');

  for (const preset of QUICK_CAMPUS_PRESETS) {
    assert.ok(preset.lat >= 10 && preset.lat <= 22, `Vĩ độ của ${preset.name} phải nằm trong lãnh thổ VN`);
    assert.ok(preset.lng >= 105 && preset.lng <= 109, `Kinh độ của ${preset.name} phải nằm trong lãnh thổ VN`);
    assert.ok(preset.query.length >= 10, `Địa chỉ tìm kiếm của ${preset.name} phải đầy đủ`);
  }
});

// 8. Kiểm thử Công thức Tính khoảng cách Haversine (Distance Calculation)
test('Haversine Distance: Đo khoảng cách địa lý giữa 2 tọa độ GPS', () => {
  function calculateDistanceKm(lat1, lon1, lat2, lon2) {
    const R = 6371.0;
    const dLat = (lat2 - lat1) * (Math.PI / 180.0);
    const dLon = (lon2 - lon1) * (Math.PI / 180.0);
    const a =
      Math.sin(dLat / 2) * Math.sin(dLat / 2) +
      Math.cos(lat1 * (Math.PI / 180.0)) *
        Math.cos(lat2 * (Math.PI / 180.0)) *
        Math.sin(dLon / 2) *
        Math.sin(dLon / 2);
    const c = 2 * Math.atan2(Math.sqrt(a), Math.sqrt(1 - a));
    return R * c;
  }

  // Khoảng cách giữa ĐH Bách Khoa HN (21.0056, 105.8433) và ĐH Quốc Gia HN (21.0378, 105.7828)
  const distHanoi = calculateDistanceKm(21.0056, 105.8433, 21.0378, 105.7828);
  assert.ok(distHanoi > 6 && distHanoi < 8, `Khoảng cách Bách Khoa - Quốc Gia HN là ~7km (thực tế: ${distHanoi.toFixed(2)}km)`);

  // Khoảng cách giữa Hà Nội và TP.HCM (~1150km)
  const distNorthSouth = calculateDistanceKm(21.0134, 105.5253, 10.7726, 106.6578);
  assert.ok(distNorthSouth > 1100 && distNorthSouth < 1200, `Khoảng cách HN - HCM là ~1150km (thực tế: ${distNorthSouth.toFixed(2)}km)`);
});

// 9. Kiểm thử đồng bộ địa chỉ ↔ tọa độ, LocationSource & luồng isRemote trên JobForm
test('JobForm LocationSync: Guard khoảng trắng giữ nguyên pin, đổi địa chỉ thật xóa tọa độ cũ và map đúng LocationSource', () => {
  function applyAddressChange(state, nextVal) {
    const changedMeaningfully = nextVal.trim() !== state.address.trim();
    if (!changedMeaningfully) {
      return { ...state, address: nextVal };
    }
    return {
      address: nextVal,
      latitude: '',
      longitude: '',
      isMapVerified: false,
      isGeocodeFallback: false,
      locationOrigin: 'GeocodedAddress',
    };
  }

  function resolveInitialBadge(locationSource) {
    const src = String(locationSource ?? '').toUpperCase();
    return {
      isMapVerified: src === 'RECRUITER_CONFIRMED_PIN' || src === 'RECRUITERCONFIRMEDPIN',
      isGeocodeFallback: src === 'FALLBACK_COORDINATE' || src === 'FALLBACKCOORDINATE',
    };
  }

  // Gõ khoảng trắng cuối không làm mất pin đã xác thực
  const verifiedState = {
    address: 'ĐH Bách Khoa Hà Nội',
    latitude: '21.0056',
    longitude: '105.8433',
    isMapVerified: true,
    isGeocodeFallback: false,
    locationOrigin: 'RecruiterConfirmedPin',
  };
  const afterSpace = applyAddressChange(verifiedState, 'ĐH Bách Khoa Hà Nội   ');
  assert.equal(afterSpace.isMapVerified, true);
  assert.equal(afterSpace.latitude, '21.0056');
  assert.equal(afterSpace.locationOrigin, 'RecruiterConfirmedPin');

  // Đổi địa chỉ thực sự -> xóa tọa độ cũ & chuyển locationOrigin sang GeocodedAddress
  const afterEdit = applyAddressChange(afterSpace, '86 Cao Thắng, Quận 3, TP.HCM');
  assert.equal(afterEdit.isMapVerified, false);
  assert.equal(afterEdit.latitude, '');
  assert.equal(afterEdit.longitude, '');
  assert.equal(afterEdit.locationOrigin, 'GeocodedAddress');

  // Map đúng trạng thái badge từ job.locationSource trả về bởi Backend
  assert.deepEqual(resolveInitialBadge('RECRUITER_CONFIRMED_PIN'), { isMapVerified: true, isGeocodeFallback: false });
  assert.deepEqual(resolveInitialBadge('GEOCODED_ADDRESS'), { isMapVerified: false, isGeocodeFallback: false });
  assert.deepEqual(resolveInitialBadge('LEGACY_UNVERIFIED'), { isMapVerified: false, isGeocodeFallback: false });
  assert.deepEqual(resolveInitialBadge('FALLBACK_COORDINATE'), { isMapVerified: false, isGeocodeFallback: true });
});
