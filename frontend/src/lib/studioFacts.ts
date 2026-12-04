import type { StudioFact, StudioFactCategory } from '../api/studioFacts'

export const factCategories: { key: StudioFactCategory; label: string; hint: string }[] = [
  { key: 'Studio', label: 'Studio', hint: 'Who you are, where you are, your accounts.' },
  { key: 'Chains', label: 'Chains', hint: 'Each chain by name, its tier and metal. New chains go here.' },
  { key: 'Metals', label: 'Metals', hint: 'The metals you offer. Say gold-filled, never solid gold.' },
  { key: 'Prices', label: 'Prices', hint: 'Every price Sky may use. A post with any other price is blocked.' },
  { key: 'Aftercare', label: 'Aftercare', hint: 'Care steps you give clients.' },
  { key: 'Events', label: 'Upcoming events', hint: 'Name, day, time and place. Delete events once they are over.' },
  { key: 'Parties', label: 'Parties', hint: 'How private parties work and how to book.' },
  { key: 'GiftCards', label: 'Gift cards', hint: 'Amounts and how to buy.' },
  { key: 'Examples', label: 'Post examples', hint: 'Topics and styles you like. Sky copies the style, never the facts.' },
]

export const groupFacts = (facts: StudioFact[]) =>
  factCategories.map((c) => ({ ...c, facts: facts.filter((f) => f.category === c.key) }))
