import { ApiError, messageFromUnknown } from '../api/errors';

test('uses ProblemDetails text from API errors', () => {
  const error = new ApiError(401, 'Unauthorized', 'Sign in to continue.');
  expect(messageFromUnknown(error, 'fallback')).toBe('Sign in to continue.');
});
