import fs from 'fs';

async function build() {
  console.log('Fetching 34 provinces and 3321 new level 2 units (Wards/Communes/Special Zones)...');
  const url = 'https://raw.githubusercontent.com/thanglequoc/vietnamese-provinces-database/master/json/full_json_generated_data_vn_units.json';
  const res = await fetch(url);
  if (!res.ok) throw new Error(`HTTP ${res.status}: ${res.statusText}`);
  const data = await res.json();

  console.log(`Fetched ${data.length} provinces.`);

  // Major cities to prioritize at top of dropdown
  const majorCodes = ['01', '79', '48', '31', '92', '46'];

  const formattedProvinces = data.map((p) => {
    const isMajor = majorCodes.includes(p.Code);
    const districts = (p.Wards || []).map((w) => ({
      code: w.Code,
      name: w.FullName,
      provinceCode: p.Code,
    }));

    return {
      code: p.Code,
      name: p.FullName,
      isMajor,
      districts,
    };
  });

  // Sort: Majors first, then other provinces A-Z
  const majors = formattedProvinces.filter((p) => p.isMajor);
  majors.sort((a, b) => majorCodes.indexOf(a.code) - majorCodes.indexOf(b.code));

  const others = formattedProvinces.filter((p) => !p.isMajor);
  others.sort((a, b) => a.name.localeCompare(b.name, 'vi'));

  const finalData = [...majors, ...others];

  const totalDistricts = finalData.reduce((acc, p) => acc + p.districts.length, 0);
  console.log(`Successfully formatted ${finalData.length} provinces and ${totalDistricts} level 2 units.`);

  // Verify Quang Ninh specifically
  const qn = finalData.find((p) => p.name.includes('Quảng Ninh'));
  console.log('Quang Ninh level 2 units count:', qn.districts.length);
  console.log('Sample Mong Cai units:', qn.districts.filter((d) => d.name.includes('Móng Cái')).map((d) => d.name));

  const fileContent = `export interface District {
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

// Danh mục chuẩn mô hình chính quyền 2 cấp: 34 Tỉnh / Thành phố mới & ${totalDistricts} Phường / Xã / Đặc khu trực thuộc
export const administrativeData: Province[] = ${JSON.stringify(finalData, null, 2)}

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

// Danh sách đơn vị cấp 2 chuẩn dùng làm fallback / backward compatibility cho data.ts
export const allPopularDistricts = administrativeData.flatMap((p) => p.districts)
`;

  fs.writeFileSync('CampusJob_FrontEnd_Web/src/data/administrative.ts', fileContent, 'utf8');
  console.log('Successfully written to CampusJob_FrontEnd_Web/src/data/administrative.ts');
}

build().catch((err) => {
  console.error(err);
  process.exit(1);
});
