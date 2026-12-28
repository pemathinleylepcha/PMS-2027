import { uploadContentUrl } from '../api/client'

interface ProofShape {
  kind?: unknown
  url?: unknown
  fileId?: unknown
  fileName?: unknown
}

function asProof(value: unknown): ProofShape | null {
  if (value === null || typeof value !== 'object' || Array.isArray(value)) {
    return null
  }

  const record = value as ProofShape

  return record.kind === 'link' || record.kind === 'upload' ? record : null
}

/**
 * Renders a proof answer: a link opens in a new tab, an upload links to the download endpoint. Anything
 * that is not a proof object falls back to plain text so a malformed answer is still visible.
 */
export function ProofValue({ value }: { value: unknown }) {
  const proof = asProof(value)

  if (!proof) {
    return <>{formatPlain(value)}</>
  }

  if (proof.kind === 'link') {
    const url = typeof proof.url === 'string' ? proof.url : ''

    if (url.length === 0) {
      return <span className="muted">No link given</span>
    }

    return (
      <a className="proof" href={url} target="_blank" rel="noreferrer noopener">
        {url}
      </a>
    )
  }

  const fileId = typeof proof.fileId === 'string' ? proof.fileId : ''

  if (fileId.length === 0) {
    return <span className="muted">No file attached</span>
  }

  const fileName = typeof proof.fileName === 'string' && proof.fileName.length > 0 ? proof.fileName : 'Download file'

  return (
    <a className="proof" href={uploadContentUrl(fileId)} target="_blank" rel="noreferrer noopener">
      {fileName}
    </a>
  )
}

function formatPlain(value: unknown): string {
  if (value === null || value === undefined) {
    return '—'
  }

  if (typeof value === 'boolean') {
    return value ? 'Yes' : 'No'
  }

  if (typeof value === 'object') {
    return JSON.stringify(value)
  }

  return String(value)
}
