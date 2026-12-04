export function niceTicks(lo: number, hi: number, target = 5) {
  const raw = (hi - lo) / target
  const pow = 10 ** Math.floor(Math.log10(raw))
  const step = [1, 2, 2.5, 5, 10].map((m) => m * pow).find((s) => s >= raw * 0.7) ?? 10 * pow
  const a = Math.floor(lo / step) * step
  const b = Math.ceil(hi / step) * step
  const ticks: number[] = []
  for (let v = a; v <= b + 1e-9; v += step) ticks.push(+v.toFixed(6))
  return { ticks, lo: a, hi: b }
}

export function linePath(points: Array<[number, number] | null>) {
  let d = ''
  let pen = false
  for (const p of points) {
    if (!p) {
      pen = false
      continue
    }
    d += `${pen ? 'L' : 'M'}${p[0].toFixed(1)},${p[1].toFixed(1)}`
    pen = true
  }
  return d
}
