import { useLayoutEffect, useRef, useState, type PointerEvent } from 'react'
import { linePath, niceTicks } from '../lib/chart'

export interface ChartSeries {
  key: string
  label: string
  color: string
  dashed?: boolean
  bold?: boolean
}

export type ChartRow = Record<string, number | null>

interface Props {
  rows: ChartRow[]
  series: ChartSeries[]
  xTicks: { value: number; label: string }[]
  xTitle: (x: number) => string
  marker?: { x: number; label: string }
  label: string
  height?: number
}

const M = { top: 18, right: 16, bottom: 30, left: 44 }

export function LineChart({ rows, series, xTicks, xTitle, marker, label, height = 340 }: Props) {
  const ref = useRef<HTMLDivElement>(null)
  const [width, setWidth] = useState(0)
  const [idx, setIdx] = useState<number | null>(null)

  useLayoutEffect(() => {
    const el = ref.current
    if (!el) return
    setWidth(el.clientWidth)
    const ro = new ResizeObserver(([e]) => setWidth(Math.round(e.contentRect.width)))
    ro.observe(el)
    return () => ro.disconnect()
  }, [])

  const values = rows.flatMap((r) => series.map((s) => r[s.key])).filter((v): v is number => v != null)
  const lo = Math.min(...values) - 3
  const hi = Math.max(...values) + 3
  const ticks = niceTicks(lo + 3, hi - 3).ticks.filter((t) => t >= lo && t <= hi)
  const xs = rows.map((r) => r.x as number)
  const x0 = xs[0]
  const x1 = xs[xs.length - 1]
  const iw = Math.max(10, width - M.left - M.right)
  const ih = height - M.top - M.bottom
  const X = (v: number) => M.left + ((v - x0) / (x1 - x0 || 1)) * iw
  const Y = (v: number) => M.top + ih - ((v - lo) / (hi - lo || 1)) * ih

  const onMove = (e: PointerEvent<SVGSVGElement>) => {
    const px = e.clientX - e.currentTarget.getBoundingClientRect().left
    const target = x0 + ((px - M.left) / iw) * (x1 - x0)
    let best = 0
    xs.forEach((x, i) => {
      if (Math.abs(x - target) < Math.abs(xs[best] - target)) best = i
    })
    setIdx(best)
  }

  const hover = idx != null ? rows[idx] : null
  const hx = hover ? X(hover.x as number) : 0

  return (
    <div ref={ref} className="relative w-full min-w-0">
      {width > 0 && (
        <svg width={width} height={height} role="img" aria-label={label} onPointerMove={onMove} onPointerLeave={() => setIdx(null)} className="block touch-pan-y">
          {ticks.map((t) => (
            <g key={t}>
              <line x1={M.left} x2={M.left + iw} y1={Y(t)} y2={Y(t)} className="stroke-slate-200" />
              <text x={M.left - 8} y={Y(t)} textAnchor="end" dominantBaseline="middle" className="fill-slate-500 text-[13px] tabular-nums">{t}°</text>
            </g>
          ))}
          {xTicks.map((t, i) => (
            <text key={t.value} x={X(t.value)} y={M.top + ih + 18} textAnchor={i === 0 ? 'start' : i === xTicks.length - 1 ? 'end' : 'middle'} className="fill-slate-500 text-[13px]">{t.label}</text>
          ))}
          {marker && (
            <g>
              <line x1={X(marker.x)} x2={X(marker.x)} y1={M.top} y2={M.top + ih} strokeDasharray="3 3" className="stroke-brand-navy" />
              <text x={X(marker.x) + 6} y={M.top + 12} className="fill-brand-navy text-xs">{marker.label}</text>
            </g>
          )}
          {series.map((s) => (
            <path
              key={s.key}
              d={linePath(rows.map((r) => (r[s.key] == null ? null : [X(r.x as number), Y(r[s.key] as number)])))}
              fill="none"
              stroke={s.color}
              strokeWidth={s.bold ? 3.5 : 2.5}
              strokeLinejoin="round"
              strokeDasharray={s.dashed ? '5 4' : undefined}
            />
          ))}
          {hover && (
            <g pointerEvents="none">
              <line x1={hx} x2={hx} y1={M.top} y2={M.top + ih} className="stroke-slate-400" />
              {series.map((s) => hover[s.key] != null && (
                <circle key={s.key} cx={hx} cy={Y(hover[s.key] as number)} r={4} fill={s.color} stroke="white" strokeWidth={2} />
              ))}
            </g>
          )}
        </svg>
      )}
      {hover && (
        <div role="status" className="pointer-events-none absolute top-2 z-10 min-w-40 rounded-lg border border-slate-200 bg-white p-2.5 text-[13px] shadow-lg" style={hx + 200 > width ? { right: width - hx + 14 } : { left: hx + 14 }}>
          <div className="mb-1 text-xs text-slate-500">{xTitle(hover.x as number)}</div>
          {series.filter((s) => hover[s.key] != null).map((s) => (
            <div key={s.key} className="flex items-center gap-2">
              <span className="inline-block h-0.5 w-4" style={{ background: s.color }} />
              <strong className="tabular-nums">{(hover[s.key] as number).toFixed(1)}°F</strong>
              <span className="text-slate-500">{s.label}</span>
            </div>
          ))}
        </div>
      )}
    </div>
  )
}

export function ChartLegend({ series }: { series: ChartSeries[] }) {
  return (
    <ul className="flex flex-wrap gap-4 text-[13px] text-slate-500">
      {series.map((s) => (
        <li key={s.key} className="flex items-center gap-1.5">
          <span className="inline-block w-4.5" style={{ borderTop: `${s.dashed ? '2px dashed' : '3px solid'} ${s.color}` }} />
          {s.label}
        </li>
      ))}
    </ul>
  )
}
