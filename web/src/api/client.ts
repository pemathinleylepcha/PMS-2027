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

async function getJson<T>(path: string): Promise<T> {
  const response = await fetch(`${baseUrl}${path}`, {
    headers: { Accept: 'application/json' },
  })

  if (!response.ok) {
    throw new Error(`${response.status} ${response.statusText}`)
  }

  return (await response.json()) as T
}

export const getSystemInfo = () => getJson<SystemInfo>('/api/system/info')

export const getAppraisalStates = () =>
  getJson<AppraisalState[]>('/api/system/appraisal-states')
