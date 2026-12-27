import { ApiError, isAccountUnavailable, messageFromUnknown } from '../api/errors';

test('uses ProblemDetails text from API errors', () => {
  const error = new ApiError(401, 'Unauthorized', 'Sign in to continue.');
  expect(messageFromUnknown(error, 'fallback')).toBe('Sign in to continue.');
});

test('detects a deleted or unavailable account', () => {
  const error = new ApiError(403, 'Account unavailable', 'This account is not available.');
  expect(isAccountUnavailable(error)).toBe(true);
  expect(isAccountUnavailable(new ApiError(500, 'Error', 'Try again.'))).toBe(false);
});
