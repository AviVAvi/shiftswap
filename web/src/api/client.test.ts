import { afterEach, describe, expect, it, vi } from 'vitest'
import { api, ApiError, whenSignedOut } from './client'

const respond = (status: number, body: unknown) =>
  vi.stubGlobal('fetch', vi.fn().mockResolvedValue(new Response(body === null ? null : JSON.stringify(body), { status })))
const failure = (call: Promise<unknown>) => call.then(() => { throw new Error('should fail') }, (e: ApiError) => e)

afterEach(() => vi.unstubAllGlobals())

describe('api errors', () => {
  it('keeps every broken rule', async () => {
    const violations = [{ rule: 'rest' }, { rule: 'weekly-hours' }]
    respond(409, { detail: 'This would break rules.', violations })
    expect(await failure(api.decideSwap(1, 'approve', ''))).toMatchObject({ status: 409, message: 'This would break rules.', violations })
  })

  it('joins validation messages', async () => {
    respond(400, { errors: { Position: ['Position is required.'], StartsAt: ['StartsAt is required.'] } })
    expect((await failure(api.me())).message).toBe('Position is required. StartsAt is required.')
  })

  it('reports an ended session, but not a wrong password', async () => {
    const signedOut = vi.fn()
    whenSignedOut(signedOut)
    respond(401, { detail: 'Wrong email or password.' })
    expect((await failure(api.login('a@b.c', 'x'))).message).toBe('Wrong email or password.')
    expect(signedOut).not.toHaveBeenCalled()
    respond(401, null)
    await failure(api.me())
    expect(signedOut).toHaveBeenCalledOnce()
  })

  it('explains a lost connection', async () => {
    vi.stubGlobal('fetch', vi.fn().mockRejectedValue(new TypeError('Failed to fetch')))
    expect((await failure(api.me())).message).toContain("Can't reach ShiftSwap")
  })
})
