import { describe, expect, it } from 'vitest'
import { activeTab, bottomTabs, moreNav, tabIsOpen, visibleNav } from './adminNav'

const labels = (items: { label: string }[]) => items.map((i) => i.label)

describe('visibleNav', () => {
  it('shows nothing to a viewer', () => {
    expect(labels(visibleNav(['Pilots.View']))).toEqual([])
  })

  it('hides email pages and Users from an admin', () => {
    expect(labels(visibleNav(['Pilots.View', 'Pilots.Edit', 'Orders.View', 'Finance.View']))).toEqual([])
  })

  it('shows the work pages and the settings to an owner', () => {
    const owner = visibleNav(['Pilots.View', 'Orders.View', 'Finance.View', 'Users.Manage', 'AI.Use', 'Studio.Edit'])
    expect(labels(owner)).toEqual(['Plan my week', 'Sky', 'Social posts', 'Picture maker', 'Studio Facts', 'Users'])
    expect(owner.filter((i) => i.group === 'Settings').map((i) => i.label)).toEqual(['Users'])
  })

  it('lets an admin edit Studio Facts without the AI pages', () => {
    expect(labels(visibleNav(['Studio.Edit']))).toEqual(['Studio Facts'])
  })

  it('shows nothing with no permissions', () => {
    expect(labels(visibleNav([]))).toEqual([])
  })
})

describe('bottom tabs', () => {
  const owner = ['Users.Manage', 'AI.Use', 'Studio.Edit'] as const

  it('lists Social, Today, Sell, Clients and More in that order', () => {
    expect(labels(bottomTabs)).toEqual(['Social', 'Today', 'Sell', 'Clients', 'More'])
  })

  it('opens only Social and More for the owner; the rest are coming soon', () => {
    expect(labels(bottomTabs.filter((t) => tabIsOpen(t, owner)))).toEqual(['Social', 'More'])
  })

  it('keeps Social closed without AI', () => {
    expect(labels(bottomTabs.filter((t) => tabIsOpen(t, ['Studio.Edit'])))).toEqual(['More'])
  })

  it('marks Social on the board and on a post, More everywhere else', () => {
    expect(activeTab('/admin/social')).toBe('Social')
    expect(activeTab('/admin/social/posts/42')).toBe('Social')
    expect(activeTab('/admin/socialist')).toBe('More')
    expect(activeTab('/admin/studio-facts')).toBe('More')
    expect(activeTab('/admin/more')).toBe('More')
  })

  it('puts every page that is not a tab under More', () => {
    expect(labels(moreNav([...owner]))).toEqual(['Plan my week', 'Sky', 'Picture maker', 'Studio Facts', 'Users'])
    expect(labels(moreNav(['Studio.Edit']))).toEqual(['Studio Facts'])
  })
})
