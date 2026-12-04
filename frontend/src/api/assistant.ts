import { http } from '../lib/http'

export interface ChartSpec {
  title: string
  kind: 'line' | 'bar'
  labels: string[]
  series: { name: string; values: (number | null)[] }[]
}

export interface AskResponse {
  answer: string
  steps: { tool: string; label: string }[]
  charts: ChartSpec[]
  followUps: string[]
  model: string
  costUsd: number
}

export interface HistoryItem {
  question: string
  answer: string
}

export const assistantKeys = { usage: ['assistant', 'usage'] as const }

export const ask = (input: { question: string; history: HistoryItem[]; deep: boolean }) =>
  http<AskResponse>('/api/assistant/ask', { method: 'POST', body: JSON.stringify(input) })

export const fetchUsage = () => http<{ spentUsd: number; capUsd: number }>('/api/assistant/usage')

export interface NoteDraft {
  title: string
  text: string
}

export const draftNote = (input: { question: string; answer: string }) =>
  http<NoteDraft>('/api/assistant/note', { method: 'POST', body: JSON.stringify(input) })
