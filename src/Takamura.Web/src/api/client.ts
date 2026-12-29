import createClient from 'openapi-fetch';
import { endSession, getToken } from '../auth/session';
import type { components, paths } from './schema';

export type Schemas = components['schemas'];

/** What the API said was wrong (NFR-API-02): problem details, with every message in errors[]. */
export class ApiError extends Error {
  constructor(
    readonly status: number,
    readonly messages: string[],
  ) {
    super(messages.join('. '));
  }

  /** Someone changed the row after it was read (C10). */
  get isStale() {
    return this.status === 412;
  }
}

const fallback: Record<number, string> = {
  401: 'Your session ended. Sign in again',
  403: 'You are not allowed to do this',
  404: 'This no longer exists',
  429: 'Too many requests. Wait a moment and try again',
};

function toError(status: number, body: unknown) {
  const problem = (typeof body === 'object' ? body : null) as { errors?: unknown; detail?: string } | null;
  const messages = Array.isArray(problem?.errors) ? problem.errors.map(String) : problem?.detail ? [problem.detail] : [];
  return new ApiError(status, messages.length > 0 ? messages : [fallback[status] ?? 'Something went wrong on the server. Try again']);
}

export const api = createClient<paths>({ baseUrl: window.location.origin, fetch: (request) => globalThis.fetch(request) });

api.use({
  async onRequest({ request }) {
    const token = await getToken();
    if (token) request.headers.set('Authorization', `Bearer ${token}`);
    return request;
  },
  async onResponse({ response }) {
    if (response.status === 401) await endSession();
  },
});

/** The answer's data, or an {@link ApiError}. An unreachable API is one too, with status 0. */
export async function read<T>(call: Promise<{ data?: T; error?: unknown; response: Response }>): Promise<T> {
  let answer;
  try {
    answer = await call;
  } catch (error) {
    if (error instanceof DOMException && error.name === 'AbortError') throw error;
    throw new ApiError(0, ["Can't reach the server. Check that the API is running"]);
  }
  if (!answer.response.ok) throw toError(answer.response.status, answer.error);
  return answer.data as T;
}

/** The version a change was made from (C10). */
export const ifMatch = (rowVersion: string | null | undefined) => (rowVersion ? { 'If-Match': `"${rowVersion}"` } : {});
