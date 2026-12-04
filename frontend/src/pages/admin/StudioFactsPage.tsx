import { useState } from 'react'
import type { StudioFact, StudioFactCategory } from '../../api/studioFacts'
import { useAddStudioFact, useDeleteStudioFact, useStudioFacts, useUpdateStudioFact } from '../../hooks/useStudioFacts'
import { errorMessage } from '../../lib/http'
import { factCategories, groupFacts } from '../../lib/studioFacts'

const panel = 'flex min-w-0 flex-col gap-3 rounded-2xl border border-line bg-white p-[18px]'
const field = 'min-h-11 w-full rounded-[10px] border border-line bg-white px-3 text-[15px] text-slate-900'
const primary = 'min-h-11 rounded-[10px] bg-brand-blue px-4 text-[15px] font-semibold text-white hover:bg-brand-navy disabled:opacity-60'
const plain = 'min-h-11 rounded-[10px] border border-line bg-white px-4 text-[15px] font-semibold text-slate-900 hover:border-brand-blue disabled:opacity-60'

function FactForm({ start, onDone, submitLabel }: { start: { category: StudioFactCategory; title: string; text: string; id?: string }; onDone: () => void; submitLabel: string }) {
  const add = useAddStudioFact()
  const update = useUpdateStudioFact()
  const [category, setCategory] = useState(start.category)
  const [title, setTitle] = useState(start.title)
  const [text, setText] = useState(start.text)
  const busy = add.isPending || update.isPending
  const error = add.error ?? update.error
  const onSave = () => {
    const fact = { category, title: title.trim(), text: text.trim() }
    if (start.id) update.mutate({ id: start.id, ...fact }, { onSuccess: onDone })
    else add.mutate(fact, { onSuccess: () => { setTitle(''); setText(''); onDone() } })
  }
  return (
    <div className="flex flex-col gap-2.5">
      <div className="flex flex-wrap gap-2.5">
        <label className="flex flex-[1_1_160px] flex-col gap-1 text-[13px] font-semibold text-slate-600">Category
          <select value={category} onChange={(e) => setCategory(e.target.value as StudioFactCategory)} className={field}>
            {factCategories.map((c) => <option key={c.key} value={c.key}>{c.label}</option>)}
          </select>
        </label>
        <label className="flex flex-[2_1_220px] flex-col gap-1 text-[13px] font-semibold text-slate-600">Title
          <input value={title} maxLength={200} onChange={(e) => setTitle(e.target.value)} placeholder="Gold-filled Figaro" className={field} />
        </label>
      </div>
      <label className="flex flex-col gap-1 text-[13px] font-semibold text-slate-600">Fact
        <textarea rows={3} value={text} maxLength={4000} onChange={(e) => setText(e.target.value)} placeholder="Gold-filled tier. New this month." className={`${field} py-2.5`} />
      </label>
      <div className="flex flex-wrap gap-2">
        <button type="button" disabled={busy || !title.trim() || !text.trim()} onClick={onSave} className={primary}>{busy ? 'Saving…' : submitLabel}</button>
        {start.id && <button type="button" onClick={onDone} className={plain}>Cancel</button>}
      </div>
      {error && <p role="alert" className="text-sm text-red-700">{errorMessage(error)}</p>}
    </div>
  )
}

function FactRow({ fact }: { fact: StudioFact }) {
  const remove = useDeleteStudioFact()
  const [editing, setEditing] = useState(false)
  const [sure, setSure] = useState(false)
  if (editing) return <li className="rounded-xl border border-brand-blue p-3"><FactForm start={fact} onDone={() => setEditing(false)} submitLabel="Save" /></li>
  return (
    <li className="flex flex-col gap-2 rounded-xl border border-line p-3">
      <span className="text-[15px] font-bold text-brand-navy">{fact.title}</span>
      <p className="m-0 text-sm whitespace-pre-wrap text-slate-800">{fact.text}</p>
      <div className="flex flex-wrap gap-2">
        <button type="button" onClick={() => setEditing(true)} className={plain}>Edit</button>
        {sure
          ? <button type="button" disabled={remove.isPending} onClick={() => remove.mutate(fact.id)} className="min-h-11 rounded-[10px] bg-[#8F1D3F] px-4 text-[15px] font-semibold text-white disabled:opacity-60">Yes, delete</button>
          : <button type="button" onClick={() => setSure(true)} className={plain}>Delete</button>}
        {sure && <button type="button" onClick={() => setSure(false)} className={plain}>Keep</button>}
      </div>
      {remove.isError && <p role="alert" className="text-sm text-red-700">{errorMessage(remove.error)}</p>}
    </li>
  )
}

export function StudioFactsPage() {
  const { data, isPending, isError } = useStudioFacts()
  return (
    <div className="flex flex-col gap-5">
      <header className="flex flex-col gap-1.5">
        <span className="text-xs font-semibold tracking-wider text-brand-blue uppercase">What Sky is allowed to say</span>
        <h1 className="text-3xl font-bold text-brand-navy">Studio Facts</h1>
        <p className="m-0 text-[15px] text-slate-600">Sky writes posts only from these facts. Keep prices and events up to date: a post with a price that isn't here can't be approved.</p>
      </header>
      <section aria-label="Add a fact" className={panel}>
        <span className="text-sm font-bold text-brand-navy">Add a fact</span>
        <FactForm start={{ category: 'Chains', title: '', text: '' }} onDone={() => undefined} submitLabel="Add fact" />
      </section>
      {isPending && <p className="text-slate-500">Loading…</p>}
      {isError && <p className="text-red-600">Could not load Studio Facts.</p>}
      {data && groupFacts(data).map((group) => (
        <section key={group.key} aria-label={group.label} className={panel}>
          <div className="flex flex-col gap-0.5">
            <h2 className="m-0 text-lg font-bold text-brand-navy">{group.label}</h2>
            <span className="text-[13px] text-slate-600">{group.hint}</span>
          </div>
          {group.facts.length === 0
            ? <p className="m-0 text-sm text-slate-500">Nothing here yet.</p>
            : <ul className="m-0 flex list-none flex-col gap-2 p-0">{group.facts.map((f) => <FactRow key={f.id} fact={f} />)}</ul>}
        </section>
      ))}
    </div>
  )
}
