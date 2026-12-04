import { http } from '../lib/http'

export type StudioFactCategory = 'Studio' | 'Chains' | 'Metals' | 'Prices' | 'Aftercare' | 'Events' | 'Parties' | 'GiftCards' | 'Examples'

export interface StudioFact {
  id: string
  category: StudioFactCategory
  title: string
  text: string
  updatedAt: string
}

export interface StudioFactInput {
  category: StudioFactCategory
  title: string
  text: string
}

export const studioFactKeys = {
  all: ['studio-facts'] as const,
}

export const fetchStudioFacts = () => http<StudioFact[]>('/api/studio-facts')
export const addStudioFact = (fact: StudioFactInput) => http<StudioFact>('/api/studio-facts', { method: 'POST', body: JSON.stringify(fact) })
export const updateStudioFact = ({ id, ...fact }: StudioFactInput & { id: string }) => http<StudioFact>(`/api/studio-facts/${id}`, { method: 'PUT', body: JSON.stringify(fact) })
export const deleteStudioFact = (id: string) => http<void>(`/api/studio-facts/${id}`, { method: 'DELETE' })
