import { clearSession, readSession, writeSession } from '../auth/session'

const baseUrl = import.meta.env.VITE_API_BASE_URL ?? ''

export interface SystemInfo {
  name: string
  version: string
  environment: string
  serverTimeUtc: string
}

export interface AppraisalState {
  status: string
  value: number
  isTerminal: boolean
  nextStates: string[]
}

export interface AuthTokens {
  accessToken: string
  tokenType: string
  expiresAt: string
  refreshToken: string
  refreshTokenExpiresAt: string
  sessionId: string
}

export interface CurrentUser {
  id: string
  email: string
  displayName: string
  roles: string[]
  sessionId: string
}

export interface LoginResponse {
  tokens: AuthTokens
  user: CurrentUser
}

export interface FormFieldSchema {
  name: string
  type: string
  label: string
  required?: boolean
  readOnly?: boolean
  maxLength?: number
  options?: string[]
  proofModes?: string[]
  maxMarks?: number
}

export interface FormSectionSchema {
  id: string
  title: string
  weightage?: number
  fields: FormFieldSchema[]
}

export interface FormSchema {
  sections: FormSectionSchema[]
  dueDate?: string
}

export interface FormTemplateSummary {
  id: string
  key: string
  title: string
  description: string
  version: number
  status: string
  publishedAt: string | null
  fieldCount: number
  createdAt: string
}

export interface FormTemplate {
  id: string
  key: string
  title: string
  description: string
  version: number
  status: string
  schema: FormSchema
  publishedAt: string | null
  archivedAt: string | null
  createdAt: string
  modifiedAt: string | null
}

export interface FormSubmission {
  id: string
  templateId: string
  templateKey: string
  templateVersion: number
  submittedByUserId: string
  submittedByEmail: string
  data: Record<string, unknown>
  submittedAt: string
}

export interface FormUpload {
  id: string
  fileName: string
  contentType: string
  sizeBytes: number
  uploadedByUserId: string
  uploadedByEmail: string
  uploadedAt: string
}

export class ApiError extends Error {
  readonly status: number
  readonly code?: string
  readonly errors?: Record<string, string[]>

  constructor(status: number, message: string, code?: string, errors?: Record<string, string[]>) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.code = code
    this.errors = errors
  }
}

interface RequestOptions {
  method?: string
  body?: unknown
  auth?: boolean
  retry?: boolean
}

let refreshInFlight: Promise<boolean> | null = null

async function refreshSession(): Promise<boolean> {
  if (refreshInFlight) {
    return refreshInFlight
  }

  const current = readSession()

  if (!current) {
    return false
  }

  refreshInFlight = (async () => {
    try {
      const response = await fetch(`${baseUrl}/api/auth/refresh`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json', Accept: 'application/json' },
        body: JSON.stringify({ refreshToken: current.tokens.refreshToken }),
      })

      if (!response.ok) {
        clearSession()
        return false
      }

      const tokens = (await response.json()) as AuthTokens
      writeSession({ tokens, user: { ...current.user, sessionId: tokens.sessionId } })
      return true
    } catch {
      return false
    } finally {
      refreshInFlight = null
    }
  })()

  return refreshInFlight
}

async function toApiError(response: Response): Promise<ApiError> {
  let title = `${response.status} ${response.statusText}`
  let code: string | undefined
  let errors: Record<string, string[]> | undefined

  try {
    const problem = (await response.json()) as {
      title?: string
      detail?: string
      code?: string
      errors?: Record<string, string[]>
    }

    title = problem.detail ?? problem.title ?? title
    code = problem.code
    errors = problem.errors
  } catch {
    // A body that is not problem+json leaves the status line as the message.
  }

  return new ApiError(response.status, title, code, errors)
}

async function request<T>(path: string, options: RequestOptions = {}): Promise<T> {
  const { method = 'GET', body, auth = true, retry = true } = options
  const headers: Record<string, string> = { Accept: 'application/json' }
  const session = auth ? readSession() : null

  if (body !== undefined) {
    headers['Content-Type'] = 'application/json'
  }

  if (session) {
    headers.Authorization = `Bearer ${session.tokens.accessToken}`
  }

  const response = await fetch(`${baseUrl}${path}`, {
    method,
    headers,
    body: body === undefined ? undefined : JSON.stringify(body),
  })

  if (response.status === 401 && auth && session && retry) {
    const refreshed = await refreshSession()

    if (refreshed) {
      return request<T>(path, { ...options, retry: false })
    }
  }

  if (!response.ok) {
    throw await toApiError(response)
  }

  if (response.status === 204) {
    return undefined as T
  }

  return (await response.json()) as T
}

export const getSystemInfo = () => request<SystemInfo>('/api/system/info', { auth: false })

export const getAppraisalStates = () =>
  request<AppraisalState[]>('/api/system/appraisal-states', { auth: false })

export const startEmailLogin = (email: string) =>
  request<{ message: string }>('/api/auth/email/start', {
    method: 'POST',
    body: { email },
    auth: false,
  })

export const verifyEmailLink = (token: string) =>
  request<LoginResponse>('/api/auth/email/verify', {
    method: 'POST',
    body: { token },
    auth: false,
  })

export const getMe = () => request<CurrentUser>('/api/auth/me')

export const logout = (refreshToken: string) =>
  request<void>('/api/auth/logout', {
    method: 'POST',
    body: { refreshToken },
    auth: false,
  })

export const listTemplates = () => request<FormTemplateSummary[]>('/api/forms/templates')

export const getTemplate = (id: string) => request<FormTemplate>(`/api/forms/templates/${id}`)

export const submitForm = (id: string, data: Record<string, unknown>) =>
  request<FormSubmission>(`/api/forms/templates/${id}/submissions`, {
    method: 'POST',
    body: { data },
  })

export const listSubmissions = () => request<FormSubmission[]>('/api/forms/submissions')

export const getSubmission = (id: string) => request<FormSubmission>(`/api/forms/submissions/${id}`)

export async function uploadProof(file: File): Promise<FormUpload> {
  const form = new FormData()
  form.append('file', file)

  const session = readSession()
  const headers: Record<string, string> = { Accept: 'application/json' }

  if (session) {
    headers.Authorization = `Bearer ${session.tokens.accessToken}`
  }

  const response = await fetch(`${baseUrl}/api/forms/uploads`, {
    method: 'POST',
    headers,
    body: form,
  })

  if (!response.ok) {
    throw await toApiError(response)
  }

  return (await response.json()) as FormUpload
}
