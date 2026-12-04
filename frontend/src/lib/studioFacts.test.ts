import { describe, expect, it } from 'vitest'
import type { StudioFact } from '../api/studioFacts'
import { factCategories, groupFacts } from './studioFacts'

const fact = (category: StudioFact['category'], title: string) => ({ id: title, category, title, text: 'x', updatedAt: '' }) as StudioFact

describe('studio facts', () => {
  it('lists every category the owner edits, in order', () => {
    expect(factCategories.map((c) => c.label)).toEqual(['Studio', 'Chains', 'Metals', 'Prices', 'Aftercare', 'Upcoming events', 'Parties', 'Gift cards', 'Post examples'])
  })

  it('groups facts by category and keeps empty groups', () => {
    const groups = groupFacts([fact('Prices', 'Silver tier prices'), fact('Chains', 'Alissa'), fact('Prices', 'Gold-filled tier prices')])
    expect(groups.find((g) => g.key === 'Prices')?.facts.map((f) => f.title)).toEqual(['Silver tier prices', 'Gold-filled tier prices'])
    expect(groups.find((g) => g.key === 'Events')?.facts).toEqual([])
    expect(groups).toHaveLength(9)
  })
})
