import { describe, expect, it } from 'vitest'
import { visibleNav } from './adminNav'

const labels = (items: { label: string }[]) => items.map((i) => i.label)

describe('visibleNav', () => {
  it('shows nothing to a viewer', () => {
    expect(labels(visibleNav(['Pilots.View']))).toEqual([])
  })

  it('hides email pages and Users from an admin', () => {
    expect(labels(visibleNav(['Pilots.View', 'Pilots.Edit', 'Orders.View', 'Finance.View']))).toEqual([])
  })

  it('shows the work pages and the settings to an owner', () => {
    const owner = visibleNav(['Pilots.View', 'Orders.View', 'Finance.View', 'Users.Manage', 'AI.Use'])
    expect(labels(owner)).toEqual(['Ella', 'Social posts', 'Users'])
    expect(owner.filter((i) => i.group === 'Settings').map((i) => i.label)).toEqual(['Users'])
  })

  it('shows nothing with no permissions', () => {
    expect(labels(visibleNav([]))).toEqual([])
  })
})
