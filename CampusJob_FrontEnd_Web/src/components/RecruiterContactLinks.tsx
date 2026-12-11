import type { RecruiterContact } from "../api/applications"

export default function RecruiterContactLinks({ contact, compact = false }: {
  contact?: RecruiterContact | null
  compact?: boolean
}) {
  const phone = contact?.phoneNumber
  const email = contact?.email
  if (!phone && !email) return null

  return (
    <section aria-label="Liên hệ nhà tuyển dụng" className={`rounded-2xl border border-brand/15 bg-sky/55 ${compact ? "mt-3.5 px-3.5 py-2.5" : "p-4"}`}>
      <h3 className={`font-bold text-navy ${compact ? "text-xs" : "text-sm"}`}>Liên hệ nhà tuyển dụng</h3>
      <div className="mt-2 flex flex-wrap gap-2.5">
        {phone && (
          <a href={`tel:${phone}`} className="min-w-0 rounded-xl bg-white px-3 py-2 text-xs font-semibold text-brand shadow-xs hover:underline">
            Gọi {phone}
          </a>
        )}
        {email && (
          <a href={`mailto:${encodeURIComponent(email).replace("%40", "@")}`} className="min-w-0 break-all rounded-xl bg-white px-3 py-2 text-xs font-semibold text-brand shadow-xs hover:underline">
            {email}
          </a>
        )}
      </div>
    </section>
  )
}
