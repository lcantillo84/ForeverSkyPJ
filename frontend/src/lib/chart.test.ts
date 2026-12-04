import { describe, expect, it } from 'vitest'
import { linePath, niceTicks } from './chart'

describe('niceTicks', () => {
  it('covers the range with round steps', () => {
    expect(niceTicks(78, 124)).toEqual({ ticks: [70, 80, 90, 100, 110, 120, 130], lo: 70, hi: 130 })
  })
})

describe('linePath', () => {
  it('breaks the line at missing values', () => {
    expect(linePath([[0, 1], [2, 3], null, [4, 5]])).toBe('M0.0,1.0L2.0,3.0M4.0,5.0')
  })
})
