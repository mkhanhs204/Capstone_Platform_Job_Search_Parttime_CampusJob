import React, { useEffect, useMemo, useRef, useState } from "react"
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

  const [openMenu, setOpenMenu] = useState<"province" | "district" | null>(null)
  const [provQuery, setProvQuery] = useState("")
  const [distQuery, setDistQuery] = useState("")
  const wrapperRef = useRef<HTMLDivElement>(null)

  useEffect(() => {
    if (!openMenu) return
    const handleOutside = (e: MouseEvent) => {
      if (wrapperRef.current && !wrapperRef.current.contains(e.target as Node)) {
        setOpenMenu(null)
      }
    }
    const handleEsc = (e: KeyboardEvent) => {
      if (e.key === "Escape") setOpenMenu(null)
    }
    document.addEventListener("mousedown", handleOutside)
    document.addEventListener("keydown", handleEsc)
    return () => {
      document.removeEventListener("mousedown", handleOutside)
      document.removeEventListener("keydown", handleEsc)
    }
  }, [openMenu])

  const selectedProvince = useMemo(
    () => administrativeData.find((p) => p.code === provinceCode),
    [provinceCode]
  )
  const selectedDistrict = useMemo(
    () => currentDistricts.find((d) => d.code === districtCode),
    [currentDistricts, districtCode]
  )

  const filteredMajorProvinces = useMemo(() => {
    const q = provQuery.trim().toLowerCase()
    if (!q) return majorProvinces
    return majorProvinces.filter((p) => p.name.toLowerCase().includes(q))
  }, [majorProvinces, provQuery])

  const filteredOtherProvinces = useMemo(() => {
    const q = provQuery.trim().toLowerCase()
    if (!q) return otherProvinces
    return otherProvinces.filter((p) => p.name.toLowerCase().includes(q))
  }, [otherProvinces, provQuery])

  const filteredDistricts = useMemo(() => {
    const q = distQuery.trim().toLowerCase()
    if (!q) return currentDistricts
    return currentDistricts.filter((d) => d.name.toLowerCase().includes(q))
  }, [currentDistricts, distQuery])

  const handleProvinceSelect = (e: React.ChangeEvent<HTMLSelectElement>) => {
    const newProvCode = e.target.value
    onProvinceChange(newProvCode)
    // Tự động reset quận khi đổi tỉnh
    onDistrictChange("")
  }

  if (layout === "search-bar") {
    const provOpen = openMenu === "province"
    const distOpen = openMenu === "district"

    return (
      <div
        ref={wrapperRef}
        className={`grid w-full grid-cols-2 gap-2 sm:flex sm:w-auto sm:shrink-0 sm:items-center ${className}`}
      >
        {/* Tỉnh / Thành */}
        <div className="relative">
          <button
            type="button"
            aria-label="Tỉnh / Thành phố"
            aria-expanded={provOpen}
            onClick={() => {
              setOpenMenu(provOpen ? null : "province")
              setProvQuery("")
            }}
            className={`flex w-full items-center justify-between gap-2 rounded-2xl border border-rule/60 bg-snow/80 px-3 py-2.5 text-left text-sm transition-colors focus:outline-none sm:w-40 sm:rounded-none sm:border-0 sm:border-l sm:border-[#d8deeb] sm:bg-transparent sm:py-3 sm:pl-3.5 sm:pr-3 lg:w-44 ${
              selectedProvince ? "font-semibold text-navy" : "text-ink-soft"
            } ${provOpen ? "text-brand" : "hover:text-navy"}`}
          >
            <span className="truncate">
              {selectedProvince ? selectedProvince.name.replace(/^(Thành phố|Tỉnh)\s+/i, "") : provincePlaceholder}
            </span>
            <svg
              viewBox="0 0 20 20"
              className={`size-4 shrink-0 text-ink-soft/80 transition-transform duration-200 ${
                provOpen ? "rotate-180 text-brand" : ""
              }`}
              fill="none"
              stroke="currentColor"
              strokeWidth="1.9"
              aria-hidden="true"
            >
              <path d="m5.5 7.5 4.5 4.5 4.5-4.5" strokeLinecap="round" strokeLinejoin="round" />
            </svg>
          </button>

          {provOpen && (
            <div className="absolute left-0 top-[calc(100%+10px)] z-50 w-72 overflow-hidden rounded-2xl border border-[#dce5f5] bg-white shadow-[0_22px_48px_-14px_rgba(15,23,42,0.22)]">
              <div className="border-b border-[#edf2fb] p-2.5">
                <div className="flex items-center gap-2 rounded-xl border border-[#dce5f5] bg-[#f8faff] px-3 py-2 focus-within:border-brand/50 focus-within:bg-white">
                  <svg
                    viewBox="0 0 20 20"
                    className="size-4 shrink-0 text-ink-soft/70"
                    fill="none"
                    stroke="currentColor"
                    strokeWidth="1.8"
                  >
                    <circle cx="9" cy="9" r="5.8" />
                    <path d="m13.5 13.5 3.5 3.5" strokeLinecap="round" />
                  </svg>
                  <input
                    type="text"
                    value={provQuery}
                    onChange={(e) => setProvQuery(e.target.value)}
                    placeholder="Tìm nhanh tỉnh/thành..."
                    className="w-full bg-transparent text-xs text-navy outline-none placeholder:text-ink-soft/65"
                  />
                </div>
              </div>

              <div className="max-h-72 overflow-y-auto p-1.5">
                <button
                  type="button"
                  onClick={() => {
                    onProvinceChange("")
                    onDistrictChange("")
                    setOpenMenu(null)
                  }}
                  className={`flex w-full items-center justify-between rounded-xl px-3 py-2 text-left text-xs font-semibold transition-colors ${
                    !provinceCode
                      ? "bg-[#eef4ff] text-brand"
                      : "text-ink-soft hover:bg-slate-50 hover:text-navy"
                  }`}
                >
                  <span>Tất cả Tỉnh / Thành phố</span>
                  {!provinceCode && (
                    <svg viewBox="0 0 20 20" className="size-4 text-brand" fill="none" stroke="currentColor" strokeWidth="2.2">
                      <path d="m4.5 10.5 3.5 3.5 7.5-7.5" strokeLinecap="round" strokeLinejoin="round" />
                    </svg>
                  )}
                </button>

                {filteredMajorProvinces.length > 0 && (
                  <div className="mt-1">
                    <div className="px-3 py-1.5 text-[10.5px] font-extrabold uppercase tracking-wider text-brand/80">
                      Thành phố trọng điểm
                    </div>
                    {filteredMajorProvinces.map((p) => {
                      const active = p.code === provinceCode
                      return (
                        <button
                          key={p.code}
                          type="button"
                          onClick={() => {
                            onProvinceChange(p.code)
                            onDistrictChange("")
                            setOpenMenu("district")
                            setDistQuery("")
                          }}
                          className={`flex w-full items-center justify-between rounded-xl px-3 py-2 text-left text-[13px] transition-colors ${
                            active
                              ? "bg-[#eef4ff] font-bold text-brand"
                              : "font-medium text-navy hover:bg-slate-50"
                          }`}
                        >
                          <span className="truncate">{p.name}</span>
                          {active && (
                            <svg viewBox="0 0 20 20" className="size-4 shrink-0 text-brand" fill="none" stroke="currentColor" strokeWidth="2.2">
                              <path d="m4.5 10.5 3.5 3.5 7.5-7.5" strokeLinecap="round" strokeLinejoin="round" />
                            </svg>
                          )}
                        </button>
                      )
                    })}
                  </div>
                )}

                {filteredOtherProvinces.length > 0 && (
                  <div className="mt-1.5 border-t border-[#f0f4fa] pt-1.5">
                    <div className="px-3 py-1.5 text-[10.5px] font-extrabold uppercase tracking-wider text-ink-soft/75">
                      Tỉnh / Thành khác (A - Z)
                    </div>
                    {filteredOtherProvinces.map((p) => {
                      const active = p.code === provinceCode
                      return (
                        <button
                          key={p.code}
                          type="button"
                          onClick={() => {
                            onProvinceChange(p.code)
                            onDistrictChange("")
                            setOpenMenu("district")
                            setDistQuery("")
                          }}
                          className={`flex w-full items-center justify-between rounded-xl px-3 py-2 text-left text-[13px] transition-colors ${
                            active
                              ? "bg-[#eef4ff] font-bold text-brand"
                              : "font-medium text-navy hover:bg-slate-50"
                          }`}
                        >
                          <span className="truncate">{p.name}</span>
                          {active && (
                            <svg viewBox="0 0 20 20" className="size-4 shrink-0 text-brand" fill="none" stroke="currentColor" strokeWidth="2.2">
                              <path d="m4.5 10.5 3.5 3.5 7.5-7.5" strokeLinecap="round" strokeLinejoin="round" />
                            </svg>
                          )}
                        </button>
                      )
                    })}
                  </div>
                )}

                {filteredMajorProvinces.length === 0 && filteredOtherProvinces.length === 0 && (
                  <div className="px-3 py-6 text-center text-xs text-ink-soft">
                    Không tìm thấy tỉnh/thành phù hợp
                  </div>
                )}
              </div>
            </div>
          )}
        </div>

        {/* Phường / Xã / Đơn vị cấp 2 (Reactive theo Tỉnh) */}
        <div className="relative">
          <button
            type="button"
            aria-label="Phường / Xã / Đơn vị trực thuộc"
            aria-expanded={distOpen}
            onClick={() => {
              setOpenMenu(distOpen ? null : "district")
              setDistQuery("")
            }}
            className={`flex w-full items-center justify-between gap-2 rounded-2xl border border-rule/60 bg-snow/80 px-3 py-2.5 text-left text-sm transition-colors focus:outline-none sm:w-40 sm:rounded-none sm:border-0 sm:border-l sm:border-[#d8deeb] sm:bg-transparent sm:py-3 sm:pl-3.5 sm:pr-3 lg:w-44 ${
              selectedDistrict ? "font-semibold text-navy" : "text-ink-soft"
            } ${distOpen ? "text-brand" : "hover:text-navy"}`}
          >
            <span className="truncate">
              {selectedDistrict ? selectedDistrict.name : districtPlaceholder}
            </span>
            <svg
              viewBox="0 0 20 20"
              className={`size-4 shrink-0 text-ink-soft/80 transition-transform duration-200 ${
                distOpen ? "rotate-180 text-brand" : ""
              }`}
              fill="none"
              stroke="currentColor"
              strokeWidth="1.9"
              aria-hidden="true"
            >
              <path d="m5.5 7.5 4.5 4.5 4.5-4.5" strokeLinecap="round" strokeLinejoin="round" />
            </svg>
          </button>

          {distOpen && (
            <div className="absolute right-0 top-[calc(100%+10px)] z-50 w-72 overflow-hidden rounded-2xl border border-[#dce5f5] bg-white shadow-[0_22px_48px_-14px_rgba(15,23,42,0.22)] sm:left-0 sm:right-auto">
              {!provinceCode ? (
                <div className="p-4 text-center">
                  <p className="text-xs font-medium text-ink-soft">
                    Vui lòng chọn <strong className="font-bold text-navy">Tỉnh/thành</strong> trước để xem danh sách Phường/xã.
                  </p>
                  <button
                    type="button"
                    onClick={() => {
                      setOpenMenu("province")
                      setProvQuery("")
                    }}
                    className="mt-3 inline-flex items-center gap-1 rounded-full bg-[#eef4ff] px-3.5 py-1.5 text-xs font-bold text-brand hover:bg-[#dfeaff]"
                  >
                    Chọn Tỉnh/thành ngay →
                  </button>
                </div>
              ) : (
                <>
                  <div className="border-b border-[#edf2fb] p-2.5">
                    <div className="flex items-center gap-2 rounded-xl border border-[#dce5f5] bg-[#f8faff] px-3 py-2 focus-within:border-brand/50 focus-within:bg-white">
                      <svg
                        viewBox="0 0 20 20"
                        className="size-4 shrink-0 text-ink-soft/70"
                        fill="none"
                        stroke="currentColor"
                        strokeWidth="1.8"
                      >
                        <circle cx="9" cy="9" r="5.8" />
                        <path d="m13.5 13.5 3.5 3.5" strokeLinecap="round" />
                      </svg>
                      <input
                        type="text"
                        value={distQuery}
                        onChange={(e) => setDistQuery(e.target.value)}
                        placeholder={`Tìm phường/xã tại ${selectedProvince?.name.replace(/^(Thành phố|Tỉnh)\s+/i, "") || ""}...`}
                        className="w-full bg-transparent text-xs text-navy outline-none placeholder:text-ink-soft/65"
                      />
                    </div>
                  </div>

                  <div className="max-h-72 overflow-y-auto p-1.5">
                    <button
                      type="button"
                      onClick={() => {
                        onDistrictChange("")
                        setOpenMenu(null)
                      }}
                      className={`flex w-full items-center justify-between rounded-xl px-3 py-2 text-left text-xs font-semibold transition-colors ${
                        !districtCode
                          ? "bg-[#eef4ff] text-brand"
                          : "text-ink-soft hover:bg-slate-50 hover:text-navy"
                      }`}
                    >
                      <span>Tất cả Phường / Xã</span>
                      {!districtCode && (
                        <svg viewBox="0 0 20 20" className="size-4 text-brand" fill="none" stroke="currentColor" strokeWidth="2.2">
                          <path d="m4.5 10.5 3.5 3.5 7.5-7.5" strokeLinecap="round" strokeLinejoin="round" />
                        </svg>
                      )}
                    </button>

                    <div className="mt-1 space-y-0.5">
                      {filteredDistricts.map((d) => {
                        const active = d.code === districtCode
                        return (
                          <button
                            key={d.code}
                            type="button"
                            onClick={() => {
                              onDistrictChange(d.code)
                              setOpenMenu(null)
                            }}
                            className={`flex w-full items-center justify-between rounded-xl px-3 py-2 text-left text-[13px] transition-colors ${
                              active
                                ? "bg-[#eef4ff] font-bold text-brand"
                                : "font-medium text-navy hover:bg-slate-50"
                            }`}
                          >
                            <span className="truncate">{d.name}</span>
                            {active && (
                              <svg viewBox="0 0 20 20" className="size-4 shrink-0 text-brand" fill="none" stroke="currentColor" strokeWidth="2.2">
                                <path d="m4.5 10.5 3.5 3.5 7.5-7.5" strokeLinecap="round" strokeLinejoin="round" />
                              </svg>
                            )}
                          </button>
                        )
                      })}
                    </div>

                    {filteredDistricts.length === 0 && (
                      <div className="px-3 py-6 text-center text-xs text-ink-soft">
                        Không tìm thấy phường/xã phù hợp
                      </div>
                    )}
                  </div>
                </>
              )}
            </div>
          )}
        </div>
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
