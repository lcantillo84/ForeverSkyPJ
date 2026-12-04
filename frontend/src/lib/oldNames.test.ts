import { describe, expect, it } from 'vitest'

const files = import.meta.glob(['../**/*.{ts,tsx}', '!../**/*.test.{ts,tsx}'], { query: '?raw', import: 'default', eager: true }) as Record<string, string>

describe('old names', () => {
  it('no screen text says Deal Desk, Assistant, To sort or [check]', () => {
    expect(Object.keys(files).length).toBeGreaterThan(20)
    const found = Object.entries(files).filter(([, text]) => /Deal Desk|Assistant|To sort|\[check\]/.test(text)).map(([path]) => path)
    expect(found).toEqual([])
  })

  it('no screen text names Ella, Tim, Just Cool It, Heat Armor or LinkedIn', () => {
    const found = Object.entries(files).filter(([, text]) => /Ella|\bTim\b|Just Cool It|Heat Armor|LinkedIn|linkedin|coollast/.test(text)).map(([path]) => path)
    expect(found).toEqual([])
  })

  it('no route says assistant', () => {
    const routes = [...(files['../router.tsx'] ?? '').matchAll(/path: '([^']*)'/g)].map((m) => m[1])
    expect(routes).toContain('sky')
    expect(routes).toContain('studio-facts')
    expect(routes).not.toContain('ella')
    expect(routes.filter((p) => /assistant|deal|sort/i.test(p))).toEqual([])
  })
})
