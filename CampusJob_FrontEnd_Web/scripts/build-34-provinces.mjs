import fs from 'fs';

// 34 đơn vị hành chính cấp tỉnh mới (Nghị quyết 202/2025/QH15)
// Định nghĩa: [tên mới, mã đại diện, [danh sách mã tỉnh cũ hợp nhất]]
const MAPPING_34 = [
  // 11 địa phương giữ nguyên
  { name: "Thành phố Hà Nội", code: "01", mergedCodes: [1], isMajor: true },
  { name: "Thành phố Huế", code: "46", mergedCodes: [46], isMajor: true },
  { name: "Tỉnh Cao Bằng", code: "04", mergedCodes: [4] },
  { name: "Tỉnh Lạng Sơn", code: "20", mergedCodes: [20] },
  { name: "Tỉnh Lai Châu", code: "12", mergedCodes: [12] },
  { name: "Tỉnh Điện Biên", code: "11", mergedCodes: [11] },
  { name: "Tỉnh Sơn La", code: "14", mergedCodes: [14] },
  { name: "Tỉnh Quảng Ninh", code: "22", mergedCodes: [22] },
  { name: "Tỉnh Thanh Hóa", code: "38", mergedCodes: [38] },
  { name: "Tỉnh Nghệ An", code: "40", mergedCodes: [40] },
  { name: "Tỉnh Hà Tĩnh", code: "42", mergedCodes: [42] },

  // 23 địa phương hình thành sau sắp xếp, sáp nhập
  { name: "Tỉnh Tuyên Quang", code: "08", mergedCodes: [2, 8] }, // Hà Giang (2) + Tuyên Quang (8)
  { name: "Tỉnh Lào Cai", code: "10", mergedCodes: [10, 15] }, // Lào Cai (10) + Yên Bái (15)
  { name: "Tỉnh Thái Nguyên", code: "19", mergedCodes: [6, 19] }, // Bắc Kạn (6) + Thái Nguyên (19)
  { name: "Tỉnh Phú Thọ", code: "25", mergedCodes: [17, 25, 26] }, // Hòa Bình (17) + Phú Thọ (25) + Vĩnh Phúc (26)
  { name: "Tỉnh Bắc Ninh", code: "27", mergedCodes: [24, 27] }, // Bắc Giang (24) + Bắc Ninh (27)
  { name: "Tỉnh Hưng Yên", code: "33", mergedCodes: [33, 34] }, // Hưng Yên (33) + Thái Bình (34)
  { name: "Thành phố Hải Phòng", code: "31", mergedCodes: [30, 31], isMajor: true }, // Hải Dương (30) + Hải Phòng (31)
  { name: "Tỉnh Ninh Bình", code: "37", mergedCodes: [35, 36, 37] }, // Hà Nam (35) + Nam Định (36) + Ninh Bình (37)
  { name: "Thành phố Đà Nẵng", code: "48", mergedCodes: [48, 49], isMajor: true }, // Đà Nẵng (48) + Quảng Nam (49)
  { name: "Tỉnh Quảng Trị", code: "45", mergedCodes: [44, 45] }, // Quảng Bình (44) + Quảng Trị (45)
  { name: "Tỉnh Quảng Ngãi", code: "51", mergedCodes: [51, 62] }, // Quảng Ngãi (51) + Kon Tum (62)
  { name: "Tỉnh Gia Lai", code: "64", mergedCodes: [52, 64] }, // Bình Định (52) + Gia Lai (64)
  { name: "Tỉnh Khánh Hòa", code: "56", mergedCodes: [56, 58] }, // Khánh Hòa (56) + Ninh Thuận (58)
  { name: "Tỉnh Đắk Lắk", code: "66", mergedCodes: [54, 66] }, // Phú Yên (54) + Đắk Lắk (66)
  { name: "Tỉnh Lâm Đồng", code: "68", mergedCodes: [60, 67, 68] }, // Bình Thuận (60) + Đắk Nông (67) + Lâm Đồng (68)
  { name: "Thành phố Hồ Chí Minh", code: "79", mergedCodes: [74, 77, 79], isMajor: true }, // Bình Dương (74) + Bà Rịa Vũng Tàu (77) + TP.HCM (79)
  { name: "Tỉnh Đồng Nai", code: "75", mergedCodes: [70, 75] }, // Bình Phước (70) + Đồng Nai (75)
  { name: "Tỉnh Tây Ninh", code: "72", mergedCodes: [72, 80] }, // Tây Ninh (72) + Long An (80)
  { name: "Tỉnh Đồng Tháp", code: "87", mergedCodes: [82, 87] }, // Tiền Giang (82) + Đồng Tháp (87)
  { name: "Tỉnh Vĩnh Long", code: "86", mergedCodes: [83, 84, 86] }, // Bến Tre (83) + Trà Vinh (84) + Vĩnh Long (86)
  { name: "Thành phố Cần Thơ", code: "92", mergedCodes: [92, 93, 94], isMajor: true }, // Cần Thơ (92) + Hậu Giang (93) + Sóc Trăng (94)
  { name: "Tỉnh An Giang", code: "89", mergedCodes: [89, 91] }, // An Giang (89) + Kiên Giang (91)
  { name: "Tỉnh Cà Mau", code: "96", mergedCodes: [95, 96] }, // Bạc Liêu (95) + Cà Mau (96)
];

async function run() {
  console.log('Fetching official provinces open API...');
  const res = await fetch('https://provinces.open-api.vn/api/?depth=2');
  if (!res.ok) throw new Error(`HTTP ${res.status}`);
  const data = await res.json();

  console.log(`Received ${data.length} original provinces.`);

  // Build a lookup by numeric code
  const originalMap = new Map();
  for (const p of data) {
    originalMap.set(p.code, p);
  }

  // Construct 34 provinces
  const provinces34 = MAPPING_34.map((target) => {
    const districts = [];
    for (const oldCode of target.mergedCodes) {
      const orig = originalMap.get(oldCode);
      if (!orig) {
        console.warn(`Original province code ${oldCode} not found!`);
        continue;
      }
      for (const d of orig.districts || []) {
        districts.push({
          code: String(d.code).padStart(3, '0'),
          name: d.name,
          provinceCode: target.code,
        });
      }
    }

    return {
      code: target.code,
      name: target.name,
      isMajor: !!target.isMajor,
      districts,
    };
  });

  // Sort: Top major cities first (Hà Nội, TP.HCM, Đà Nẵng, Hải Phòng, Cần Thơ, Huế), then others A-Z
  const majorOrder = ["01", "79", "48", "31", "92", "46"];
  const majors = provinces34.filter((p) => majorOrder.includes(p.code));
  majors.sort((a, b) => majorOrder.indexOf(a.code) - majorOrder.indexOf(b.code));

  const others = provinces34.filter((p) => !majorOrder.includes(p.code));
  others.sort((a, b) => a.name.localeCompare(b.name, 'vi'));

  const sorted34 = [...majors, ...others];

  const totalDistricts = sorted34.reduce((acc, p) => acc + p.districts.length, 0);
  console.log(`Total 34 provinces, total districts: ${totalDistricts}`);

  const outputContent = `export interface District {
  code: string
  name: string
  provinceCode: string
}

export interface Province {
  code: string
  name: string
  isMajor?: boolean
  districts: District[]
}

// Danh mục chuẩn 34 Tỉnh / Thành phố mới (Nghị quyết số 202/2025/QH15) và ${totalDistricts} Quận / Huyện
export const administrativeData: Province[] = ${JSON.stringify(sorted34, null, 2)}

// Tiện ích tra cứu nhanh
export const getProvinceByCode = (code?: string): Province | undefined => {
  if (!code) return undefined
  return administrativeData.find((p) => p.code === code)
}

export const getDistrictByCode = (provinceCode?: string, districtCode?: string): District | undefined => {
  if (!districtCode) return undefined
  const prov = getProvinceByCode(provinceCode)
  if (prov) {
    return prov.districts.find((d) => d.code === districtCode)
  }
  for (const p of administrativeData) {
    const found = p.districts.find((d) => d.code === districtCode)
    if (found) return found
  }
  return undefined
}

export const getDistrictsOfProvince = (provinceCode?: string): District[] => {
  if (!provinceCode) return []
  const prov = getProvinceByCode(provinceCode)
  return prov ? prov.districts : []
}

// Danh sách quận chuẩn dùng làm fallback / backward compatibility cho data.ts
export const allPopularDistricts = administrativeData.flatMap((p) => p.districts)
`;

  fs.writeFileSync('CampusJob_FrontEnd_Web/src/data/administrative.ts', outputContent, 'utf8');
  console.log('Written successfully to CampusJob_FrontEnd_Web/src/data/administrative.ts');
}

run().catch(console.error);
