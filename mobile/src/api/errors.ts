import type { ProblemDetails } from './types';

export class ApiError extends Error {
  readonly status: number;
  readonly title: string;
  readonly detail: string;

  constructor(status: number, title: string, detail: string) {
    super(detail || title);
    this.name = 'ApiError';
    this.status = status;
    this.title = title;
    this.detail = detail;
  }
}

export function messageFromUnknown(error: unknown, fallback: string): string {
  if (error instanceof ApiError) {
    return error.detail || error.title || `${fallback} (${error.status})`;
  }
  if (error instanceof Error && error.message) {
    return error.message;
  }
  return fallback;
}

export async function readProblem(response: Response): Promise<ProblemDetails> {
  try {
    const payload = (await response.json()) as ProblemDetails;
    return payload ?? {};
  } catch {
    return {};
  }
}
