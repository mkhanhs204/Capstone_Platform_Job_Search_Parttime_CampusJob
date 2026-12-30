import {
  BASELINE_ESTIMATE_DISCLAIMER,
  formatLegTravelSummary,
  formatJourneyLocalDateTime,
  formatLocalTimeHHmm,
  formatShiftSpanHHmm,
  formatShortDateDdMm,
  getJourneyVerdictMeta,
  getAfterShiftDeadlineText,
  getJourneyRequirementMeta,
  compareJourneyOccurrences,
  type JourneyJobEvaluationDto,
  type JourneyOccurrenceEvaluationDto,
  type JourneyTravelMode,
} from "../../api/journeys"

export interface JourneyVerdictCardProps {
  evaluation: JourneyJobEvaluationDto
  travelMode: JourneyTravelMode | string
  compact?: boolean
  onSwitchWorkDate?: (nextWorkDate: string) => void
  onShowRoute?: (occurrence: JourneyOccurrenceEvaluationDto) => void
  activeRouteKey?: string | null
}

export function JourneyVerdictCard({
  evaluation,
  travelMode,
  compact = false,
  onSwitchWorkDate,
  onShowRoute,
  activeRouteKey,
}: JourneyVerdictCardProps) {
  const showLegSummary =
    Boolean(evaluation.outboundLeg) ||
    !["NO_SHIFT_ON_DATE", "NOT_SHIFT_BASED", "UNAVAILABLE"].includes(String(evaluation.summaryVerdict))
  const legText = formatLegTravelSummary(evaluation.outboundLeg, travelMode)
  const isBaseline = evaluation.outboundLeg?.basis === "Baseline"
  const occurrences = evaluation.occurrences ?? []
  const recurringScope = evaluation.recurringScope ?? occurrences[0]?.recurringScope ?? null
  const hasAfterShift = occurrences.some((occurrence) => Boolean(occurrence.afterShift))
  // Keep the order of recurring sessions so the card still shows their schedule, not a best day.
  const displayedOccurrences = hasAfterShift && !recurringScope
    ? [...occurrences].sort(compareJourneyOccurrences)
    : occurrences
  const visibleOccurrences = compact ? displayedOccurrences.slice(0, 2) : displayedOccurrences
  const firstAfterShift = displayedOccurrences[0]?.afterShift
  const basis = evaluation.outboundLeg?.basis
  const outboundMeta = getJourneyVerdictMeta(evaluation.summaryVerdict, hasAfterShift, basis, occurrences[0]?.lateMinutes)
  const meta = firstAfterShift
    ? recurringScope && evaluation.afterShiftLeg?.status !== "NO_ROUTE"
      ? { ...getJourneyVerdictMeta("ROUTE_UNAVAILABLE"), label: "Đánh giá từng buổi định kỳ", icon: "📆" }
      : getJourneyRequirementMeta(firstAfterShift, evaluation.afterShiftLeg)
    : outboundMeta

  return (
    <div
      data-testid={`journey-verdict-card-${evaluation.jobId}`}
      data-verdict={evaluation.summaryVerdict}
      className={`rounded-2xl border px-3 py-2 text-xs ${meta.borderClass} ${meta.bgClass}`}
    >
      <div className="flex flex-wrap items-center justify-between gap-1.5">
        <div className="flex flex-wrap items-center gap-1.5">
          <span
            data-testid={`journey-verdict-badge-${evaluation.jobId}`}
            data-verdict={evaluation.summaryVerdict}
            className={`inline-flex items-center gap-1 rounded-full border px-2 py-0.5 text-[11px] font-extrabold ${meta.badgeClass}`}
          >
            <span>{meta.icon}</span>
            <span>{meta.label}</span>
          </span>

          {showLegSummary && (
            <span
              data-testid={`journey-leg-summary-${evaluation.jobId}`}
              className="font-bold text-slate-800"
            >
              {travelMode === "walk" ? "🚶" : "🛵"} {hasAfterShift && "Tới ca · "}{legText}
            </span>
          )}
        </div>

        {isBaseline && (
          <span
            className="text-[10px] font-medium text-slate-500"
            title={evaluation.outboundLeg?.basisLabel || BASELINE_ESTIMATE_DISCLAIMER}
          >
            Chưa tính kẹt xe
          </span>
        )}
      </div>

      {visibleOccurrences.length > 0 ? (
        <div className="mt-1.5 space-y-1">
          {visibleOccurrences.map((occ) => {
            const occMeta = occ.afterShift
              ? getJourneyRequirementMeta(occ.afterShift, evaluation.afterShiftLeg)
              : getJourneyVerdictMeta(occ.verdict, false, basis, occ.lateMinutes)
            const deadlineText = occ.afterShift ? getAfterShiftDeadlineText(occ.afterShift, evaluation.afterShiftLeg) : ""
            const arrivalHHmm = formatLocalTimeHHmm(occ.expectedArrivalLocal)
            return (
              <div
                key={`${occ.shiftRef}-${occ.workDate}`}
                data-testid={`journey-occ-${evaluation.jobId}-${occ.shiftRef}`}
                className="rounded-xl bg-white/85 px-2.5 py-1.5 text-[11px] text-slate-700 border border-slate-200/70"
              >
                <div className="flex flex-wrap items-center justify-between gap-1">
                  <span className="font-bold text-slate-900">
                    Ca {formatShiftSpanHHmm(occ.startTime, occ.endTime)}
                    {occ.isOvernight && (
                      <span className="ml-1 rounded bg-indigo-100 px-1 py-0.5 text-[9px] font-bold text-indigo-700">
                        Qua đêm
                      </span>
                    )}
                    {arrivalHHmm && (
                      <span className="ml-1.5 font-semibold text-slate-600">
                        · Đến ~{arrivalHHmm}
                      </span>
                    )}
                  </span>
                  {(visibleOccurrences.length > 1 || (occ.afterShift && recurringScope)) && (
                    <span
                      className={`rounded-full border px-1.5 py-0.5 text-[10px] font-bold ${occMeta.badgeClass}`}
                    >
                      {occMeta.label}
                    </span>
                  )}
                </div>

                <p className="mt-0.5 text-[11px] font-medium text-slate-700">
                  {occ.afterShift && "Chặng tới ca · "}{occ.reasonText}
                </p>
                {occ.afterShift && (
                  <div className="mt-1 border-t border-slate-100 pt-1">
                    <p>Chặng sau ca · {formatLegTravelSummary(evaluation.afterShiftLeg, travelMode)}</p>
                    {occ.afterShift.arrivalLocal && <p>Đến dự kiến {formatJourneyLocalDateTime(occ.afterShift.arrivalLocal)}</p>}
                    {deadlineText && <p className="font-semibold">{deadlineText}</p>}
                  </div>
                )}

                {onShowRoute && (
                  <button
                    type="button"
                    data-testid={`journey-show-route-${evaluation.jobId}-${occ.shiftRef}`}
                    aria-pressed={activeRouteKey === `${evaluation.jobId}:${occ.shiftRef}:${occ.workDate}`}
                    onClick={() => onShowRoute(occ)}
                    className="mt-1 cursor-pointer rounded-lg border border-[#1847c6]/30 bg-white px-2 py-0.5 text-[10px] font-bold text-[#1847c6] hover:bg-[#eef4ff]"
                  >
                    Xem đường đi
                  </button>
                )}

                {occ.waitNote && (
                  <p
                    data-testid={`journey-wait-note-${evaluation.jobId}`}
                    className={`mt-0.5 text-[10px] font-semibold ${
                      (occ.waitMinutes ?? 0) >= 45 ? "text-amber-700" : "text-slate-500"
                    }`}
                  >
                    ⏳ {occ.waitNote}
                  </p>
                )}
              </div>
            )
          })}

          {compact && occurrences.length > 2 && (
            <p className="text-[10px] font-semibold text-slate-500">
              +{occurrences.length - 2} {recurringScope ? "buổi khác" : "ca khác trong ngày"} (bấm ghim trên bản đồ để xem đầy đủ)
            </p>
          )}
        </div>
      ) : (
        <div className="mt-1 flex flex-wrap items-center justify-between gap-2 text-[11px] text-slate-700">
          <span>{evaluation.summaryReason}</span>
          {evaluation.summaryVerdict === "NO_SHIFT_ON_DATE" &&
            evaluation.nextAvailableWorkDate &&
            onSwitchWorkDate && (
              <button
                type="button"
                data-testid={`journey-switch-date-${evaluation.jobId}`}
                onClick={() => onSwitchWorkDate(evaluation.nextAvailableWorkDate!)}
                className="shrink-0 rounded-lg border border-[#1847c6]/30 bg-white px-2 py-0.5 text-[10px] font-bold text-[#1847c6] hover:bg-[#eef4ff] cursor-pointer"
              >
                Xem ngày {formatShortDateDdMm(evaluation.nextAvailableWorkDate)} →
              </button>
            )}
        </div>
      )}

      {/* BR-JMAP-09: Tường minh phạm vi buổi đã xét / chưa xét đối với Ca định kỳ (RecurringParttime) */}
      {recurringScope && (
        <div
          data-testid={`journey-recurring-scope-${evaluation.jobId}`}
          className={`mt-1.5 rounded-xl border px-2.5 py-1.5 text-[10px] ${
            recurringScope.isFullWeeklyScheduleVerified
              ? "border-emerald-200 bg-emerald-50/70 text-emerald-900"
              : "border-purple-200 bg-purple-50/80 text-purple-950"
          }`}
        >
          <div className="flex flex-wrap items-center gap-1.5 font-bold">
            <span>📆 Phạm vi ca định kỳ:</span>
            <span>
              Đã xét {recurringScope.evaluatedSessionsCount}/{recurringScope.totalWeeklySessionsCount} buổi/tuần
              {recurringScope.evaluatedDayLabels.length > 0
                ? ` (${recurringScope.evaluatedDayLabels.join(", ")})`
                : ""}
            </span>
            {recurringScope.uncheckedDayLabels.length > 0 && (
              <span className="rounded-md bg-white/90 px-1.5 py-0.5 text-purple-800 border border-purple-200">
                Chưa có giờ đi: {recurringScope.uncheckedDayLabels.join(", ")}
              </span>
            )}
          </div>
          <p className="mt-0.5 leading-snug opacity-90">{recurringScope.scopeNote}</p>
        </div>
      )}
    </div>
  )
}
