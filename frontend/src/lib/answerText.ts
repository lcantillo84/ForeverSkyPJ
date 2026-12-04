export type Block = { kind: 'p'; parts: Part[] } | { kind: 'ul'; items: Part[][] }
export type Part = { text: string; bold: boolean }

export function inline(text: string): Part[] {
  return text.split(/(\*\*[^*]+\*\*)/).filter(Boolean).map((t) => (t.startsWith('**') && t.endsWith('**') ? { text: t.slice(2, -2), bold: true } : { text: t, bold: false }))
}

export function blocks(answer: string): Block[] {
  const out: Block[] = []
  for (const line of answer.split('\n').map((l) => l.trim()).filter(Boolean)) {
    const bullet = /^[-*•]\s+(.*)/.exec(line)
    const last = out[out.length - 1]
    if (bullet) {
      if (last?.kind === 'ul') last.items.push(inline(bullet[1]))
      else out.push({ kind: 'ul', items: [inline(bullet[1])] })
    } else {
      out.push({ kind: 'p', parts: inline(line.replace(/^#+\s*/, '')) })
    }
  }
  return out
}
