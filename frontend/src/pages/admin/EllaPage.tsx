import { useState, type FormEvent } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ask, assistantKeys, fetchUsage, type AskResponse, type ChartSpec } from '../../api/assistant'
import { ChartLegend, LineChart, type ChartSeries } from '../../components/LineChart'
import { errorMessage } from '../../lib/http'
import { blocks, type Part } from '../../lib/answerText'

const COLORS = ['#0B5CC0', '#8FB3E3', '#9A5B00', '#5C9E8F', '#B07CC6', '#536079']

function Text({ parts }: { parts: Part[] }) {
  return <>{parts.map((p, i) => (p.bold ? <strong key={i}>{p.text}</strong> : <span key={i}>{p.text}</span>))}</>
}

function Chart({ chart }: { chart: ChartSpec }) {
  const series: ChartSeries[] = chart.series.map((s, i) => ({ key: `s${i}`, label: s.name, color: COLORS[i % COLORS.length] }))
  if (chart.kind === 'bar') {
    const max = Math.max(...chart.series.flatMap((s) => s.values).filter((v): v is number => v != null), 1)
    return (
      <div className="flex flex-col gap-2.5 rounded-xl border border-line p-4">
        <div className="text-[13px] font-semibold text-brand-navy">{chart.title}</div>
        <div className="grid grid-cols-[minmax(0,160px)_minmax(0,1fr)_56px] items-center gap-x-3 gap-y-2 text-sm">
          {chart.labels.flatMap((label, li) => chart.series.map((s, si) => (
            <div key={`${li}-${si}`} className="contents">
              <span className="truncate">{chart.series.length > 1 ? `${label} · ${s.name}` : label}</span>
              <div className="h-4.5 rounded bg-slate-100"><div className="h-4.5 rounded" style={{ width: `${((s.values[li] ?? 0) / max) * 100}%`, background: COLORS[si % COLORS.length] }} /></div>
              <span className="tabular-nums">{s.values[li]?.toFixed(1) ?? '–'}</span>
            </div>
          )))}
        </div>
        <div className="text-xs text-slate-500">Drawn by our code from the data, not typed by the AI.</div>
      </div>
    )
  }
  const rows = chart.labels.map((_, i) => ({ x: i, ...Object.fromEntries(chart.series.map((s, si) => [`s${si}`, s.values[i] ?? null])) }))
  const step = Math.max(1, Math.ceil(chart.labels.length / 6))
  const ticks = chart.labels.map((label, i) => ({ value: i, label })).filter((_, i) => i % step === 0 || i === chart.labels.length - 1)
  return (
    <div className="flex flex-col gap-2.5 rounded-xl border border-line p-4">
      <div className="flex flex-wrap items-baseline justify-between gap-2">
        <div className="text-[13px] font-semibold text-brand-navy">{chart.title}</div>
        <ChartLegend series={series} />
      </div>
      <LineChart rows={rows} series={series} xTicks={ticks} xTitle={(x) => chart.labels[x] ?? ''} label={chart.title} height={260} />
      <div className="text-xs text-slate-500">Drawn by our code from the data, not typed by the AI.</div>
    </div>
  )
}

type Turn = { question: string; reply?: AskResponse; error?: string }

export function EllaPage() {
  const [turns, setTurns] = useState<Turn[]>([])
  const [question, setQuestion] = useState('')
  const [deep, setDeep] = useState(false)
  const queryClient = useQueryClient()
  const usage = useQuery({ queryKey: assistantKeys.usage, queryFn: fetchUsage, staleTime: 60_000 })
  const send = useMutation({ mutationFn: ask, onSettled: () => queryClient.invalidateQueries({ queryKey: assistantKeys.usage }) })

  const submit = (text: string) => {
    const q = text.trim()
    if (!q || send.isPending) return
    const history = turns.filter((t) => t.reply).map((t) => ({ question: t.question, answer: t.reply!.answer }))
    setTurns((all) => [...all, { question: q }])
    setQuestion('')
    send.mutate({ question: q, history, deep }, {
      onSuccess: (reply) => setTurns((all) => all.map((t, i) => (i === all.length - 1 ? { ...t, reply } : t))),
      onError: (e) => setTurns((all) => all.map((t, i) => (i === all.length - 1 ? { ...t, error: errorMessage(e) } : t))),
    })
  }

  const onSubmit = (e: FormEvent) => {
    e.preventDefault()
    submit(question)
  }

  return (
    <div className="flex max-w-4xl flex-col gap-5">
      <header className="flex flex-wrap items-end justify-between gap-4">
        <div className="flex flex-col gap-1.5">
          <span className="text-xs font-semibold tracking-wider text-brand-blue uppercase">Tim's assistant · ask about any project or pilot</span>
          <h1 className="text-3xl text-brand-navy">Ella</h1>
        </div>
        <span className="text-[13px] text-slate-500">
          Reads only what your role allows{usage.data && ` · $${usage.data.spentUsd.toFixed(2)} of $${usage.data.capUsd.toFixed(2)} used this month`}
        </span>
      </header>

      {turns.length === 0 && <p className="text-slate-600">Try: "How did the Titan pilot go? Give me 3 lines I can send to an investor."</p>}

      {turns.map((t, i) => (
        <div key={i} className="flex flex-col gap-3">
          <div className="max-w-xl self-end rounded-2xl rounded-br-sm bg-brand-blue px-4 py-3 text-white">{t.question}</div>
          {!t.reply && !t.error && <p className="text-sm text-slate-500">Looking it up…</p>}
          {t.error && <p role="alert" className="rounded-lg bg-red-50 p-3 text-sm text-red-700">{t.error}</p>}
          {t.reply && (
            <>
              {t.reply.steps.length > 0 && (
                <div className="flex flex-wrap gap-2 text-xs text-slate-500">
                  {t.reply.steps.map((s, si) => <span key={si} className="rounded-full border border-line bg-white px-2.5 py-0.5">Looked up: {s.label}</span>)}
                </div>
              )}
              <article className="flex flex-col gap-3 rounded-2xl rounded-bl-sm border border-line bg-white px-6 py-5 leading-relaxed">
                {blocks(t.reply.answer).map((b, bi) => b.kind === 'p'
                  ? <p key={bi}><Text parts={b.parts} /></p>
                  : <ul key={bi} className="flex list-disc flex-col gap-1.5 pl-5">{b.items.map((item, ii) => <li key={ii}><Text parts={item} /></li>)}</ul>)}
                {t.reply.charts.map((c, ci) => <Chart key={ci} chart={c} />)}
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <span className="text-xs text-slate-400">{t.reply.model} · ${t.reply.costUsd.toFixed(4)}</span>
                </div>
              </article>
              {i === turns.length - 1 && t.reply.followUps.length > 0 && (
                <div className="flex flex-wrap gap-2">
                  {t.reply.followUps.map((f) => <button key={f} type="button" onClick={() => submit(f)} className="min-h-10 rounded-full border border-brand-blue bg-white px-3.5 text-sm text-brand-blue">{f}</button>)}
                </div>
              )}
            </>
          )}
        </div>
      ))}

      <form onSubmit={onSubmit} className="flex flex-wrap items-center gap-2.5 rounded-2xl border border-line bg-white p-2 pl-4">
        <label htmlFor="ask" className="sr-only">Your question for Ella</label>
        <input id="ask" value={question} onChange={(e) => setQuestion(e.target.value)} placeholder="Ask about projects, pilots and more…" className="min-w-0 flex-1 bg-transparent py-2.5 outline-none" />
        <label className="flex items-center gap-1.5 text-sm text-slate-600"><input type="checkbox" checked={deep} onChange={(e) => setDeep(e.target.checked)} />Think harder</label>
        <button type="submit" disabled={send.isPending || !question.trim()} className="min-h-11 rounded-lg bg-brand-blue px-5 font-semibold text-white disabled:opacity-60">Ask</button>
      </form>
    </div>
  )
}
