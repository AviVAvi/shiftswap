import { ApiError } from '@/api/client'
import { flushPromises, mount } from '@vue/test-utils'
import { describe, expect, it, vi } from 'vitest'
import DecisionCard from './DecisionCard.vue'

const violation = { rule: 'rest', employeeId: 1, employeeName: 'Oskar', message: "Oskar would get 9 hours' rest." }

function card(props: Partial<InstanceType<typeof DecisionCard>['$props']> = {}) {
  const decide = vi.fn().mockResolvedValue(undefined)
  const wrapper = mount(DecisionCard, { props: { title: 'Elin and Oskar', violations: [], ownRequest: false, decide, ...props } })
  const button = (text: string) => wrapper.findAll('button').find((b) => b.text() === text)!
  return { wrapper, decide, button }
}

describe('DecisionCard', () => {
  it('sends the decision with the comment', async () => {
    const { wrapper, decide, button } = card()
    await wrapper.get('input').setValue('Fine by me')
    await button('Approve').trigger('click')
    await flushPromises()
    expect(decide).toHaveBeenCalledExactlyOnceWith('approve', 'Fine by me')
    expect(wrapper.emitted('decided')).toEqual([['approve']])
  })

  it('explains broken rules and only allows rejecting', () => {
    const { wrapper, button } = card({ violations: [violation] })
    expect(wrapper.text()).toContain("9 hours' rest")
    expect(button('Approve').attributes('disabled')).toBeDefined()
    expect(button('Reject').attributes('disabled')).toBeUndefined()
  })

  it('shows rules that broke after the page was loaded', async () => {
    const decide = vi.fn().mockRejectedValue(new ApiError(409, 'This would break one or more scheduling rules.', [violation]))
    const { wrapper, button } = card({ decide })
    await button('Approve').trigger('click')
    await flushPromises()
    expect(wrapper.get('[role=alert]').text()).toContain("9 hours' rest")
    expect(wrapper.emitted('decided')).toBeUndefined()
    expect(wrapper.emitted('failed')).toHaveLength(1)
  })

  it('has no buttons on your own request', () => {
    expect(card({ ownRequest: true }).wrapper.findAll('button')).toHaveLength(0)
  })
})
