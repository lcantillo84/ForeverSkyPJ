import { describe, expect, it } from 'vitest'
import { blocks } from './answerText'

describe('blocks', () => {
  it('turns lines into paragraphs and bullet lists with bold text', () => {
    expect(blocks('Results:\n- **8.9°F** cooler\n- 25 of 25 days\nDone.')).toEqual([
      { kind: 'p', parts: [{ text: 'Results:', bold: false }] },
      { kind: 'ul', items: [[{ text: '8.9°F', bold: true }, { text: ' cooler', bold: false }], [{ text: '25 of 25 days', bold: false }]] },
      { kind: 'p', parts: [{ text: 'Done.', bold: false }] },
    ])
  })

  it('never produces html, only text parts', () => {
    expect(blocks('<img src=x onerror=alert(1)>')).toEqual([{ kind: 'p', parts: [{ text: '<img src=x onerror=alert(1)>', bold: false }] }])
  })
})
