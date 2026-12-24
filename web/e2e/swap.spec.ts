import { expect, type Browser, test } from '@playwright/test'

/** Each person gets their own browser session, like in real life. */
async function signInAs(browser: Browser, name: string) {
  const page = await (await browser.newContext()).newPage()
  await page.goto('/login')
  if (name === 'manager') {
    await page.getByRole('button', { name: 'Try as manager' }).click()
  } else {
    await page.getByLabel('Email').fill(`${name}@tallochkopp.example`)
    await page.getByLabel('Password').fill('Demo-2026!')
    await page.getByRole('button', { name: 'Sign in' }).click()
  }
  await expect(page.getByRole('heading', { name: /^Week/ })).toBeVisible()
  return page
}

test('request a swap, colleague accepts, manager approves, schedule updates', async ({ browser }) => {
  // Two weeks ahead, Elin's Thursday morning shift. The seed data leaves Amira free that day.
  const elin = await signInAs(browser, 'elin')
  await elin.getByRole('button', { name: 'Next week' }).click()
  await elin.getByRole('button', { name: 'Next week' }).click()
  const thursday = elin.getByRole('button', { name: /^Swap shift: You, Barista, Thu/ })
  const shiftTime = (await thursday.getAttribute('aria-label'))!.match(/Thu .*–\d\d:\d\d/)![0]
  await thursday.click()
  await elin.getByLabel('Colleague', { exact: true }).selectOption({ label: 'Amira Haddad' })
  await elin.getByRole('button', { name: 'Send request' }).click()
  await expect(elin.getByRole('status').filter({ hasText: 'Request sent to Amira' })).toBeVisible()

  const amira = await signInAs(browser, 'amira')
  await amira.getByRole('link', { name: /My requests/ }).click()
  const question = amira.getByRole('listitem').filter({ hasText: 'Elin Sjögren asks you to take a shift' })
  await expect(question).toContainText(shiftTime)
  await question.getByRole('button', { name: 'Accept' }).click()
  await expect(amira.getByRole('status').filter({ hasText: 'Accepted' })).toBeVisible()

  const manager = await signInAs(browser, 'manager')
  await manager.getByRole('link', { name: /Inbox/ }).click()
  const card = manager.getByRole('article').filter({ hasText: shiftTime })
  await card.getByLabel(/Comment/).fill('Thanks for sorting it out')
  await card.getByRole('button', { name: 'Approve' }).click()
  await expect(manager.getByRole('status').filter({ hasText: 'Swap approved' })).toBeVisible()

  await manager.getByRole('link', { name: 'History' }).click()
  await expect(manager.getByRole('listitem').first()).toContainText('Thanks for sorting it out')

  await elin.reload()
  await expect(elin.getByRole('button', { name: `Ask to trade for shift: Amira Haddad, Barista, ${shiftTime}` })).toBeVisible()
  await expect(thursday).toHaveCount(0)
})
