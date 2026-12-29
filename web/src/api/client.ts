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

export interface DirectoryUser {
  id: string
  email: string
  displayName: string
  firstName: string
  middleName: string
  lastName: string
  fullName: string
  initials: string
  employeeNumber: string
  department: string
  designation: string
  phone: string
  photoPath: string | null
  reportsToUserId: string | null
  appraiserUserId: string | null
  reviewerUserId: string | null
  assignedFormKey: string | null
  assignedFormTemplateId: string | null
  mapperCode: string | null
  markingDataPath: string | null
  isActive: boolean
  roles: string[]
  emailVerifiedAt: string | null
  lastLoginAt: string | null
  createdAt: string
  modifiedAt: string | null
}

export interface DirectoryStats {
  total: number
  active: number
  inactive: number
  withManager: number
  withoutManager: number
  emailVerified: number
  neverSignedIn: number
  byRole: Record<string, number>
  byDepartment: Record<string, number>
}

export interface CreateUserBody {
  email: string
  firstName: string
  middleName: string | null
  lastName: string
  employeeNumber: string | null
  department: string | null
  designation: string | null
  phone: string | null
  photoPath: string | null
  reportsToUserId: string | null
  appraiserUserId: string | null
  reviewerUserId: string | null
  assignedFormKey: string | null
  assignedFormTemplateId: string | null
  mapperCode: string | null
  markingDataPath: string | null
  isActive: boolean
  roles: string[]
}

export interface AssignFormBody {
  templateId: string | null
  formKey: string | null
  userIds: string[] | null
  mapperCode: string | null
  department: string | null
}

export interface AssignFormResult {
  assigned: number
  unchanged: number
  matched: number
}

export interface BulkAssignFailure {
  row: number
  email: string
  reason: string
}

export interface BulkAssignResult {
  assigned: number
  unchanged: number
  matched: number
  failures: BulkAssignFailure[]
}

export interface ImportFailure {
  row: number
  email: string
  reason: string
}

export interface UserImportResult {
  created: number
  updated: number
  unchanged: number
  failures: ImportFailure[]
}

export type CampaignStatus = 'Draft' | 'Scheduled' | 'Running' | 'Completed' | 'Cancelled'

export type CampaignAudienceKind = 'Everyone' | 'Role' | 'Department' | 'SubtreeOf'

export interface Campaign {
  id: string
  name: string
  description: string
  templateId: string | null
  audienceKind: CampaignAudienceKind
  audienceValue: string | null
  status: CampaignStatus
  scheduledAt: string | null
  dueDate: string | null
  recipientCount: number
  sentCount: number
  failedCount: number
  lastRunAt: string | null
  cancellationReason: string | null
  createdAt: string
  modifiedAt: string | null
}

export interface CampaignBody {
  name: string
  description: string | null
  templateId: string | null
  audienceKind: CampaignAudienceKind
  audienceValue: string | null
  scheduledAt: string | null
  dueDate: string | null
}

export interface CampaignLaunch {
  recipients: number
  sent: number
  failed: number
}

export interface CampaignStats {
  total: number
  draft: number
  scheduled: number
  running: number
  completed: number
  cancelled: number
  invitationsSent: number
  automationRules: number
  automationEnabled: number
}

export type EmailTrigger =
  | 'CampaignInvite'
  | 'SubmissionReminder'
  | 'SubmissionReceived'
  | 'AppraisalApproved'
  | 'AppraisalRejected'

export interface EmailRule {
  id: string
  name: string
  trigger: EmailTrigger
  delayDays: number
  subject: string
  bodyTemplate: string
  isEnabled: boolean
  sentCount: number
  lastSentAt: string | null
  createdAt: string
  modifiedAt: string | null
}

export interface EmailRuleBody {
  name: string
  trigger: EmailTrigger
  delayDays: number
  subject: string
  bodyTemplate: string
  isEnabled: boolean
}

export interface CampaignOptions {
  audienceKinds: CampaignAudienceKind[]
  triggers: { value: EmailTrigger; name: string }[]
  roles: string[]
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

export interface TeamAppraisalRow {
  userId: string
  email: string
  fullName: string
  initials: string
  department: string
  designation: string
  hasSubmitted: boolean
  appraisalId: string | null
  status: string | null
  selfScore: number | null
  appraiserScore: number | null
  decision: string | null
  submittedAt: string | null
}

export const getTeamAppraisals = () => request<TeamAppraisalRow[]>('/api/appraisals/team')

export interface AppraisalDetail {
  id: string
  facultyUserId: string
  facultyEmail: string
  appraiserUserId: string
  reviewerUserId: string | null
  templateId: string
  templateKey: string
  templateVersion: number
  selfSubmissionId: string
  appraiserSubmissionId: string | null
  status: string
  selfScore: number
  appraiserScore: number | null
  decision: string | null
  decisionComment: string | null
  decidedAt: string | null
  reviewerComment: string | null
  reviewerAdjustments: Record<string, number> | null
  reviewedScore: number | null
  selfData: Record<string, unknown>
  appraiserData: Record<string, unknown> | null
  createdAt: string
  modifiedAt: string | null
}

export type AppraisalSummary = {
  id: string
  facultyUserId: string
  facultyEmail: string
  appraiserUserId: string
  templateKey: string
  templateVersion: number
  status: string
  selfScore: number
  appraiserScore: number | null
  decision: string | null
  createdAt: string
  modifiedAt: string | null
}

export const listAppraisals = () => request<AppraisalSummary[]>('/api/appraisals')

export const getAppraisal = (id: string) => request<AppraisalDetail>(`/api/appraisals/${id}`)

export const submitAppraiserAssessment = (id: string, data: Record<string, unknown>) =>
  request<AppraisalDetail>(`/api/appraisals/${id}/appraiser-submission`, {
    method: 'POST',
    body: { data },
  })

export const recordDecision = (id: string, decision: 'Agree' | 'Disagree', comment: string) =>
  request<AppraisalDetail>(`/api/appraisals/${id}/decision`, {
    method: 'POST',
    body: { decision, comment },
  })

export const recordReviewerDecision = (
  id: string,
  comment: string,
  adjustments: Record<string, number>,
) =>
  request<AppraisalDetail>(`/api/appraisals/${id}/reviewer-decision`, {
    method: 'POST',
    body: { comment, adjustments },
  })

export const uploadContentUrl = (fileId: string) => `${baseUrl}/api/forms/uploads/${fileId}/content`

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

export const cookieSignOut = () =>
  request<void>('/api/auth/cookie/sign-out', { method: 'POST', auth: false })

export const logout = (refreshToken: string) =>
  request<void>('/api/auth/logout', {
    method: 'POST',
    body: { refreshToken },
    auth: false,
  })

export const listTemplates = () => request<FormTemplateSummary[]>('/api/forms/templates')

export const getTemplate = (id: string) => request<FormTemplate>(`/api/forms/templates/${id}`)

export const publishTemplate = (id: string) =>
  request<FormTemplate>(`/api/forms/templates/${id}/publish`, { method: 'POST' })

export const archiveTemplate = (id: string) =>
  request<FormTemplate>(`/api/forms/templates/${id}/archive`, { method: 'POST' })

export const submitForm = (id: string, data: Record<string, unknown>) =>
  request<FormSubmission>(`/api/forms/templates/${id}/submissions`, {
    method: 'POST',
    body: { data },
  })

export const listSubmissions = () => request<FormSubmission[]>('/api/forms/submissions')

export const getSubmission = (id: string) => request<FormSubmission>(`/api/forms/submissions/${id}`)

export const listUsers = () => request<DirectoryUser[]>('/api/users')

export const getUserStats = () => request<DirectoryStats>('/api/users/stats')

export const listRoles = () => request<string[]>('/api/users/roles')

export const createUser = (body: CreateUserBody) =>
  request<DirectoryUser>('/api/users', { method: 'POST', body })

export const updateUser = (id: string, body: Omit<CreateUserBody, 'email'>) =>
  request<DirectoryUser>(`/api/users/${id}`, { method: 'PUT', body })

export const deleteUser = (id: string) => request<void>(`/api/users/${id}`, { method: 'DELETE' })

export const assignForm = (body: AssignFormBody) =>
  request<AssignFormResult>('/api/users/assign-form', { method: 'POST', body })

export const assignFormBulk = async (file: File): Promise<BulkAssignResult> => {
  const session = readSession()
  const form = new FormData()
  form.append('file', file)

  const response = await fetch(`${baseUrl}/api/users/assign-form/bulk`, {
    method: 'POST',
    headers: session ? { Authorization: `Bearer ${session.tokens.accessToken}` } : {},
    body: form,
  })

  if (!response.ok) {
    throw await toApiError(response)
  }

  return (await response.json()) as BulkAssignResult
}

export const downloadAssignmentTemplate = async (): Promise<void> => {
  const session = readSession()
  const response = await fetch(`${baseUrl}/api/users/assign-form/template`, {
    headers: session ? { Authorization: `Bearer ${session.tokens.accessToken}` } : {},
  })

  if (!response.ok) {
    throw await toApiError(response)
  }

  const blob = await response.blob()
  const url = URL.createObjectURL(blob)
  const link = document.createElement('a')
  link.href = url
  link.download = 'form-assignments.csv'
  link.click()
  URL.revokeObjectURL(url)
}

export const importUsersBulk = async (file: File): Promise<UserImportResult> => {
  const session = readSession()
  const form = new FormData()
  form.append('file', file)

  const response = await fetch(`${baseUrl}/api/users/import/bulk`, {
    method: 'POST',
    headers: session ? { Authorization: `Bearer ${session.tokens.accessToken}` } : {},
    body: form,
  })

  if (!response.ok) {
    throw await toApiError(response)
  }

  return (await response.json()) as UserImportResult
}

export const downloadUserImportTemplate = async (): Promise<void> => {
  const session = readSession()
  const response = await fetch(`${baseUrl}/api/users/import/template`, {
    headers: session ? { Authorization: `Bearer ${session.tokens.accessToken}` } : {},
  })

  if (!response.ok) {
    throw await toApiError(response)
  }

  const blob = await response.blob()
  const url = URL.createObjectURL(blob)
  const link = document.createElement('a')
  link.href = url
  link.download = 'user-import.csv'
  link.click()
  URL.revokeObjectURL(url)
}

export const listCampaigns = () => request<Campaign[]>('/api/campaigns')

export const getCampaignStats = () => request<CampaignStats>('/api/campaigns/stats')

export const getCampaignOptions = () => request<CampaignOptions>('/api/campaigns/options')

export const createCampaign = (body: CampaignBody) =>
  request<Campaign>('/api/campaigns', { method: 'POST', body })

export const updateCampaign = (id: string, body: CampaignBody) =>
  request<Campaign>(`/api/campaigns/${id}`, { method: 'PUT', body })

export const deleteCampaign = (id: string) =>
  request<void>(`/api/campaigns/${id}`, { method: 'DELETE' })

export const launchCampaign = (id: string) =>
  request<CampaignLaunch>(`/api/campaigns/${id}/launch`, { method: 'POST' })

export const cancelCampaign = (id: string, reason: string | null) =>
  request<Campaign>(`/api/campaigns/${id}/cancel`, { method: 'POST', body: { reason } })

export const listEmailRules = () => request<EmailRule[]>('/api/campaigns/automation')

export const createEmailRule = (body: EmailRuleBody) =>
  request<EmailRule>('/api/campaigns/automation', { method: 'POST', body })

export const updateEmailRule = (id: string, body: EmailRuleBody) =>
  request<EmailRule>(`/api/campaigns/automation/${id}`, { method: 'PUT', body })

export const deleteEmailRule = (id: string) =>
  request<void>(`/api/campaigns/automation/${id}`, { method: 'DELETE' })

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
