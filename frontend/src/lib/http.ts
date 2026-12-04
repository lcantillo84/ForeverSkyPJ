const baseUrl = import.meta.env.VITE_API_URL ?? ''

export class ApiError extends Error {
  readonly status: number
  readonly body: unknown

  constructor(status: number, body: unknown) {
    super(`Request failed with status ${status}`)
    this.status = status
    this.body = body
  }
}

export async function http<T>(path: string, init: RequestInit = {}): Promise<T> {
  const headers = new Headers(init.headers)
  if (init.body !== undefined && !(init.body instanceof FormData) && !headers.has('Content-Type')) {
    headers.set('Content-Type', 'application/json')
  }

  const response = await fetch(`${baseUrl}${path}`, { ...init, headers, credentials: 'include' })
  const text = await response.text()
  const body: unknown = text ? JSON.parse(text) : undefined

  if (!response.ok) {
    throw new ApiError(response.status, body)
  }
  return body as T
}

export function errorMessage(error: unknown) {
  const body = error instanceof ApiError ? (error.body as { errors?: Record<string, string[]>; detail?: string } | undefined) : undefined
  return (body?.errors && Object.values(body.errors).flat()[0]) || body?.detail || 'Something went wrong. Try again.'
}
