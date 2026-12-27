import { expect, it } from 'vitest'
import { requirements, validate } from './authFormFields'

it.each(['Aa1!b', 'aa1!bc', 'AA1!BC', 'Aaa!bc', 'Aa12bc'])('flags the missing requirement in %s', password => {
  expect(requirements(password).filter(rule => !rule.met)).toHaveLength(1)
  expect(validate({ username: 'runner', password }, password).password).toBeTruthy()
})

it('preserves password whitespace and applies the policy only during registration', () => {
  expect(validate({ username: 'a', password: ' Aa1!b' }, ' Aa1!b')).toEqual({})
  expect(validate({ username: 'a', password: 'old' })).toEqual({})
  expect(validate({ username: ' ', password: '' }, '')).toMatchObject({
    username: expect.any(String), password: expect.any(String), confirmation: expect.any(String),
  })
})
