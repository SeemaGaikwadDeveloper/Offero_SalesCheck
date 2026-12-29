import i18n from '../i18n';

/** RFC 7807 problem details as returned by the Offero API. */
export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  errors?: Record<string, string[]>;
}

export class ApiError extends Error {
  constructor(
    readonly status: number,
    readonly problem?: ProblemDetails,
  ) {
    super(problem?.title ?? `Request failed with status ${status}`);
    this.name = 'ApiError';
  }

  /** Field error from a validation problem, matched case-insensitively ("postcode" / "Postcode"). */
  fieldError(field: string): string | undefined {
    const entry = Object.entries(this.problem?.errors ?? {}).find(([key]) => key.toLowerCase() === field.toLowerCase());
    return entry?.[1][0];
  }
}

/** Same-origin fetch wrapper: cookies included, JSON in/out, UI language sent, problem details on error. */
export async function apiFetch<T>(path: string, init: RequestInit = {}): Promise<T> {
  const response = await fetch(path, {
    credentials: 'same-origin',
    ...init,
    headers: {
      Accept: 'application/json',
      'Accept-Language': i18n.resolvedLanguage ?? 'de',
      ...init.headers,
    },
  });

  if (!response.ok) {
    let problem: ProblemDetails | undefined;
    if (response.headers.get('content-type')?.includes('json')) {
      problem = (await response.json()) as ProblemDetails;
    }
    throw new ApiError(response.status, problem);
  }

  return (response.status === 204 ? undefined : await response.json()) as T;
}

// ---------------------------------------------------------------- unsafe requests (CSRF)

let csrfToken: string | null = null;

/** Antiforgery tokens are bound to the signed-in user: forget the token after login/logout. */
export function resetCsrfToken() {
  csrfToken = null;
}

async function getCsrfToken(): Promise<string> {
  if (!csrfToken) {
    csrfToken = (await apiFetch<{ token: string }>('/api/v1/auth/antiforgery')).token;
  }
  return csrfToken;
}

/** POST/PUT/PATCH/DELETE with JSON body and the X-XSRF-TOKEN header; retries once with a fresh token. */
export async function apiSend<T>(method: 'POST' | 'PUT' | 'PATCH' | 'DELETE', path: string, body?: unknown, retried = false): Promise<T> {
  const token = await getCsrfToken();
  try {
    return await apiFetch<T>(path, {
      method,
      headers: { 'Content-Type': 'application/json', 'X-XSRF-TOKEN': token },
      body: body === undefined ? undefined : JSON.stringify(body),
    });
  } catch (error) {
    if (!retried && error instanceof ApiError && error.status === 400 && /antiforgery/i.test(error.problem?.title ?? '')) {
      resetCsrfToken();
      return apiSend<T>(method, path, body, true);
    }
    throw error;
  }
}
