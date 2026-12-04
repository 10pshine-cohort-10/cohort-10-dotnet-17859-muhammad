import { expect, test } from '@playwright/test'

// The API must be running on http://localhost:5003 before this suite.
test('signup, create a task, mark it done, and sign out', async ({ page }) => {
  const email = `e2e-${Date.now()}@example.com`
  const title = `E2E task ${Date.now()}`

  await page.goto('/register')
  await page.getByLabel('Name').fill('E2E Runner')
  await page.getByLabel('Email').fill(email)
  await page.getByLabel('Password', { exact: true }).fill('Str0ng!Passw0rd')
  await page.getByLabel('Confirm password').fill('Str0ng!Passw0rd')
  await page.getByRole('button', { name: 'Create account' }).click()
  await expect(page).toHaveURL('/')

  await page.goto('/tasks')
  await page.getByRole('link', { name: 'New task' }).click()
  await page.getByLabel('Title').fill(title)
  await page.getByLabel('Priority').selectOption('High')
  await page.getByRole('button', { name: 'Create task' }).click()
  await expect(page).toHaveURL(/\/tasks\//)
  await expect(page.getByRole('heading', { name: title })).toBeVisible()

  await page.goto('/tasks')
  await expect(page.getByRole('link', { name: title })).toBeVisible()
  await page.getByRole('link', { name: title }).click()
  await page.getByRole('button', { name: 'Mark done' }).click()
  await expect(page.getByText('Done')).toBeVisible()

  await page.goto('/profile')
  await page.getByRole('button', { name: 'Sign out' }).first().click()
  await expect(page).toHaveURL('/login')
})
