import { useState } from 'react'
import { ApiError, uploadProof, type FormFieldSchema } from '../api/client'

interface FieldInputProps {
  field: FormFieldSchema
  value: unknown
  error?: string[]
  onChange: (value: unknown) => void
}

export function FieldInput({ field, value, error, onChange }: FieldInputProps) {
  const describedBy = error?.length ? `${field.name}-error` : undefined
  const invalid = error?.length ? true : undefined

  return (
    <div className={error?.length ? 'answer is-invalid' : 'answer'}>
      {renderControl(field, value, onChange, invalid, describedBy)}
      {error?.map((message) => (
        <p key={message} className="answer__error" id={`${field.name}-error`}>
          {message}
        </p>
      ))}
    </div>
  )
}

function renderControl(
  field: FormFieldSchema,
  value: unknown,
  onChange: (value: unknown) => void,
  invalid: boolean | undefined,
  describedBy: string | undefined,
) {
  const common = {
    id: field.name,
    name: field.name,
    'aria-invalid': invalid,
    'aria-describedby': describedBy,
    required: field.required,
  }

  switch (field.type) {
    case 'textarea':
    case 'remark':
      return (
        <textarea
          {...common}
          rows={3}
          maxLength={field.maxLength}
          value={asText(value)}
          onChange={(event) => onChange(event.target.value)}
        />
      )
    case 'number':
    case 'input-number':
      return (
        <input
          {...common}
          type="number"
          inputMode="decimal"
          min={field.maxMarks !== undefined ? 0 : undefined}
          max={field.maxMarks}
          step={field.maxMarks !== undefined ? 0.5 : 'any'}
          value={asText(value)}
          onChange={(event) => onChange(event.target.value)}
        />
      )
    case 'select':
      return (
        <select {...common} value={asText(value)} onChange={(event) => onChange(event.target.value)}>
          <option value="">Select...</option>
          {(field.options ?? []).map((option) => (
            <option key={option} value={option}>
              {option}
            </option>
          ))}
        </select>
      )
    case 'checkbox':
      return (
        <label className="checkbox">
          <input
            {...common}
            type="checkbox"
            checked={value === true}
            onChange={(event) => onChange(event.target.checked)}
          />
          <span>Yes</span>
        </label>
      )
    case 'date':
      return (
        <input
          {...common}
          type="date"
          value={asText(value)}
          onChange={(event) => onChange(event.target.value)}
        />
      )
    case 'email':
      return (
        <input
          {...common}
          type="email"
          maxLength={field.maxLength}
          value={asText(value)}
          onChange={(event) => onChange(event.target.value)}
        />
      )
    case 'proof':
      return <ProofInput field={field} value={value} onChange={onChange} invalid={invalid} describedBy={describedBy} />
    default:
      return (
        <input
          {...common}
          type="text"
          maxLength={field.maxLength}
          value={asText(value)}
          onChange={(event) => onChange(event.target.value)}
        />
      )
  }
}

interface ProofValue {
  kind: 'upload' | 'link'
  fileId?: string
  fileName?: string
  url?: string
}

function ProofInput({
  field,
  value,
  onChange,
  invalid,
  describedBy,
}: {
  field: FormFieldSchema
  value: unknown
  onChange: (value: unknown) => void
  invalid: boolean | undefined
  describedBy: string | undefined
}) {
  const modes = field.proofModes ?? ['upload', 'link']
  const proof = isProofValue(value) ? value : null
  const [uploading, setUploading] = useState(false)
  const [uploadError, setUploadError] = useState('')

  const onFile = async (file: File | undefined) => {
    if (!file) {
      return
    }

    setUploading(true)
    setUploadError('')

    try {
      const uploaded = await uploadProof(file)

      onChange({ kind: 'upload', fileId: uploaded.id, fileName: uploaded.fileName })
    } catch (caught) {
      setUploadError(caught instanceof ApiError ? caught.message : 'The file could not be uploaded.')
    } finally {
      setUploading(false)
    }
  }

  return (
    <div className="proof">
      {modes.includes('link') && (
        <input
          id={field.name}
          name={field.name}
          type="url"
          placeholder="https://example.org/reference"
          aria-invalid={invalid}
          aria-describedby={describedBy}
          value={proof?.kind === 'link' ? (proof.url ?? '') : ''}
          onChange={(event) => onChange({ kind: 'link', url: event.target.value })}
        />
      )}

      {modes.includes('upload') && (
        <div className="proof__upload">
          <input
            id={`${field.name}-file`}
            name={`${field.name}-file`}
            type="file"
            accept=".pdf,.doc,.docx,.odt,.rtf,.txt,.xls,.xlsx,.ods,.csv,.ppt,.pptx,.odp,.png,.jpg,.jpeg,.gif,.webp,.bmp,.tif,.tiff,.svg,application/pdf,image/*"
            onChange={(event) => void onFile(event.target.files?.[0])}
          />
          {uploading && <span className="muted">Uploading...</span>}
          {proof?.kind === 'upload' && proof.fileName && (
            <span className="proof__file">Attached: {proof.fileName}</span>
          )}
        </div>
      )}

      {uploadError && <p className="answer__error">{uploadError}</p>}
    </div>
  )
}

function isProofValue(value: unknown): value is ProofValue {
  return typeof value === 'object' && value !== null && 'kind' in value
}

function asText(value: unknown): string {
  if (value === undefined || value === null) {
    return ''
  }

  return typeof value === 'string' ? value : String(value)
}
