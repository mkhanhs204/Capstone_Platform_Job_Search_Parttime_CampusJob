import React from "react"
import { administrativeData, getDistrictsOfProvince } from "../data/administrative"

export interface AdministrativeSelectProps {
  provinceCode: string
  districtCode: string
  onProvinceChange: (code: string) => void
  onDistrictChange: (code: string) => void
  provinceLabel?: string
  districtLabel?: string
  provincePlaceholder?: string
  districtPlaceholder?: string
  layout?: "grid" | "inline" | "search-bar"
  className?: string
  selectClassName?: string
  error?: {
    province?: string
    district?: string
  }
}

export function AdministrativeSelect({
  provinceCode,
  districtCode,
  onProvinceChange,
  onDistrictChange,
  provinceLabel,
  districtLabel,
  provincePlaceholder = "Tất cả Tỉnh / Thành",
  districtPlaceholder = "Tất cả Phường / Xã",
  layout = "grid",
  className = "",
  selectClassName = "w-full rounded-xl border border-rule bg-white px-3.5 py-2.5 text-sm text-ink focus:border-brand focus:outline-none",
  error,
}: AdministrativeSelectProps) {
  const currentDistricts = getDistrictsOfProvince(provinceCode)
  const majorProvinces = administrativeData.filter((p) => p.isMajor)
  const otherProvinces = administrativeData.filter((p) => !p.isMajor)

  const handleProvinceSelect = (e: React.ChangeEvent<HTMLSelectElement>) => {
    const newProvCode = e.target.value
    onProvinceChange(newProvCode)
    // Tự động reset quận khi đổi tỉnh
    onDistrictChange("")
  }

  if (layout === "search-bar") {
    return (
      <div className={`grid w-full grid-cols-2 gap-2 sm:flex sm:w-auto sm:items-center ${className}`}>
        {/* Tỉnh / Thành */}
        <select
          value={provinceCode}
          onChange={handleProvinceSelect}
          aria-label="Tỉnh / Thành phố"
          className="w-full truncate rounded-2xl border border-rule/60 bg-snow/80 px-3 py-2.5 text-sm text-ink focus:border-brand focus:outline-none sm:w-44 sm:rounded-full sm:border-0 sm:border-l sm:border-rule sm:bg-transparent sm:py-3 sm:text-ink-soft"
        >
          <option value="">{provincePlaceholder}</option>
          <optgroup label="Thành phố trọng điểm">
            {majorProvinces.map((p) => (
              <option key={p.code} value={p.code}>
                {p.name}
              </option>
            ))}
          </optgroup>
          <optgroup label="Tỉnh / Thành khác (A - Z)">
            {otherProvinces.map((p) => (
              <option key={p.code} value={p.code}>
                {p.name}
              </option>
            ))}
          </optgroup>
        </select>

        {/* Phường / Xã / Đơn vị cấp 2 (Reactive theo Tỉnh) */}
        <select
          value={districtCode}
          onChange={(e) => onDistrictChange(e.target.value)}
          disabled={!provinceCode && currentDistricts.length === 0}
          aria-label="Phường / Xã / Đơn vị trực thuộc"
          className="w-full truncate rounded-2xl border border-rule/60 bg-snow/80 px-3 py-2.5 text-sm text-ink focus:border-brand focus:outline-none sm:w-44 sm:rounded-full sm:border-0 sm:border-l sm:border-rule sm:bg-transparent sm:py-3 sm:text-ink-soft disabled:opacity-50"
        >
          <option value="">{districtPlaceholder}</option>
          {currentDistricts.map((d) => (
            <option key={d.code} value={d.code}>
              {d.name}
            </option>
          ))}
        </select>
      </div>
    )
  }

  return (
    <div className={`grid gap-4 sm:grid-cols-2 ${className}`}>
      {/* Cấp 1: Tỉnh / Thành phố */}
      <div>
        {provinceLabel && (
          <label className="mb-1.5 block text-sm font-semibold text-navy">
            {provinceLabel}
          </label>
        )}
        <select
          value={provinceCode}
          onChange={handleProvinceSelect}
          className={selectClassName}
        >
          <option value="">{provincePlaceholder}</option>
          <optgroup label="Thành phố trọng điểm">
            {majorProvinces.map((p) => (
              <option key={p.code} value={p.code}>
                {p.name}
              </option>
            ))}
          </optgroup>
          <optgroup label="Tỉnh / Thành khác (A - Z)">
            {otherProvinces.map((p) => (
              <option key={p.code} value={p.code}>
                {p.name}
              </option>
            ))}
          </optgroup>
        </select>
        {error?.province && <p className="mt-1 text-xs text-danger">{error.province}</p>}
      </div>

      {/* Cấp 2: Phường / Xã / Đơn vị trực thuộc */}
      <div>
        {districtLabel && (
          <label className="mb-1.5 block text-sm font-semibold text-navy">
            {districtLabel}
          </label>
        )}
        <select
          value={districtCode}
          onChange={(e) => onDistrictChange(e.target.value)}
          disabled={!provinceCode}
          className={`${selectClassName} ${!provinceCode ? "cursor-not-allowed bg-mist/50 text-ink-soft" : ""}`}
        >
          <option value="">{provinceCode ? districtPlaceholder : "— Vui lòng chọn Tỉnh trước —"}</option>
          {currentDistricts.map((d) => (
            <option key={d.code} value={d.code}>
              {d.name}
            </option>
          ))}
        </select>
        {error?.district && <p className="mt-1 text-xs text-danger">{error.district}</p>}
      </div>
    </div>
  )
}
