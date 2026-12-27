import { useState } from 'react'
import {
  createEmailRule,
  deleteEmailRule,
  listEmailRules,
  updateEmailRule,
  type EmailRule,
  type EmailRuleBody,
  type EmailTrigger,
} from '../../api/client'
import { useAsync } from '../../hooks/useAsync'
import { formatDateTime } from '../../lib/format'

const triggers: { value: EmailTrigger; label: string; hint: string }[] = [
  { value: 'CampaignInvite', label: 'Campaign invite', hint: 'When a round is launched' },
  { value: 'SubmissionReminder', label: 'Submission reminder', hint: 'Before the due date' },
  { value: 'SubmissionReceived', label: 'Submission received', hint: 'To the appraiser' },
  { value: 'AppraisalApproved', label: 'Appraisal approved', hint: 'To the faculty member' },
  { value: 'AppraisalRejected', label: 'Appraisal rejected', hint: 'Back to the faculty member' },
]

const emptyForm = {
  name: '',
  trigger: 'SubmissionReminder' as EmailTrigger,
  delayDays: 3,
  subject: '',
  bodyTemplate: '',
  isEnabled: true,
}

export function AutomationTab() {
  const rules = useAsync(listEmailRules, [])
  const [form, setForm] = useState(emptyForm)
  const [editing, setEditing] = useState<string | null>(null)
  const [busy, setBusy] = useState<string | null>(null)
  const [message, setMessage] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)

  const reset = () => {
    setForm(emptyForm)
    setEditing(null)
  }

  const onSubmit = async (event: React.FormEvent) => {
    event.preventDefault()
    setBusy('save')
    setError(null)
    setMessage(null)

    const body: EmailRuleBody = {
      name: form.name.trim(),
      trigger: form.trigger,
      delayDays: form.delayDays,
      subject: form.subject.trim(),
      bodyTemplate: form.bodyTemplate,
      isEnabled: form.isEnabled,
    }

    try {
      if (editing) {
        await updateEmailRule(editing, body)
        setMessage(`Updated "${body.name}".`)
      } else {
        await createEmailRule(body)
        setMessage(`Created "${body.name}".`)
      }

      reset()
      rules.reload()
    } catch (caught) {
      setError(caught instanceof Error ? caught.message : 'Could not save the rule.')
    } finally {
      setBusy(null)
    }
  }

  const onEdit = (rule: EmailRule) => {
    setEditing(rule.id)
    setForm({
      name: rule.name,
      trigger: rule.trigger,
      delayDays: rule.delayDays,
      subject: rule.subject,
      bodyTemplate: rule.bodyTemplate,
      isEnabled: rule.isEnabled,
    })
    window.scrollTo({ top: document.body.scrollHeight, behavior: 'smooth' })
  }

  const onToggle = async (rule: EmailRule) => {
    setBusy(rule.id)
    setError(null)
    setMessage(null)

    try {
      await updateEmailRule(rule.id, {
        name: rule.name,
        trigger: rule.trigger,
        delayDays: rule.delayDays,
        subject: rule.subject,
        bodyTemplate: rule.bodyTemplate,
        isEnabled: !rule.isEnabled,
      })
      setMessage(`${rule.isEnabled ? 'Disabled' : 'Enabled'} "${rule.name}".`)
      rules.reload()
    } catch (caught) {
      setError(caught instanceof Error ? caught.message : 'Could not change the rule.')
    } finally {
      setBusy(null)
    }
  }

  const onDelete = async (rule: EmailRule) => {
    if (!window.confirm(`Delete the rule "${rule.name}"?`)) {
      return
    }

    setBusy(rule.id)
    setError(null)
    setMessage(null)

    try {
      await deleteEmailRule(rule.id)
      setMessage(`Deleted "${rule.name}".`)
      if (editing === rule.id) {
        reset()
      }
      rules.reload()
    } catch (caught) {
      setError(caught instanceof Error ? caught.message : 'Could not delete the rule.')
    } finally {
      setBusy(null)
    }
  }

  const enabled = rules.result.state === 'ready'
    ? rules.result.data.filter((rule) => rule.isEnabled).length
    : null

  return (
    <>
      <section className="stats" aria-label="Automation summary">
        <article className="stat">
          <span className="stat__label">Rules</span>
          <strong className="stat__value">{rules.result.state === 'ready' ? rules.result.data.length : '—'}</strong>
          <span className="stat__hint">Every workflow email</span>
        </article>
        <article className="stat">
          <span className="stat__label">Enabled</span>
          <strong className="stat__value">{enabled ?? '—'}</strong>
          <span className="stat__hint">Currently firing</span>
        </article>
        <article className="stat">
          <span className="stat__label">Sent</span>
          <strong className="stat__value">
            {rules.result.state === 'ready'
              ? rules.result.data.reduce((total, rule) => total + rule.sentCount, 0)
              : '—'}
          </strong>
          <span className="stat__hint">Across every rule</span>
        </article>
      </section>

      {message && <p className="notice notice--success">{message}</p>}
      {error && <p className="error">{error}</p>}

      <section className="panel" aria-labelledby="rules-heading">
        <div className="panel__head">
          <h2 id="rules-heading">Automation rules</h2>
          <span className="muted">Bodies accept {'{{placeholders}}'} the sender fills from the event.</span>
        </div>

        {rules.result.state === 'loading' && <p className="muted">Loading rules...</p>}
        {rules.result.state === 'error' && (
          <p className="error">Could not load rules — {rules.result.message}</p>
        )}
        {rules.result.state === 'ready' && rules.result.data.length === 0 && (
          <p className="muted">No rules yet. Add one below.</p>
        )}
        {rules.result.state === 'ready' && rules.result.data.length > 0 && (
          <table className="table">
            <thead>
              <tr>
                <th scope="col">Name</th>
                <th scope="col">Trigger</th>
                <th scope="col">Delay</th>
                <th scope="col">Subject</th>
                <th scope="col">State</th>
                <th scope="col">Sent</th>
                <th scope="col" />
              </tr>
            </thead>
            <tbody>
              {rules.result.data.map((rule) => (
                <tr key={rule.id}>
                  <th scope="row">{rule.name}</th>
                  <td>{triggers.find((item) => item.value === rule.trigger)?.label ?? rule.trigger}</td>
                  <td>{rule.delayDays === 0 ? 'Immediate' : `${rule.delayDays} day(s)`}</td>
                  <td>{rule.subject}</td>
                  <td>
                    <span className={rule.isEnabled ? 'badge badge--ok' : 'badge'}>
                      {rule.isEnabled ? 'Enabled' : 'Disabled'}
                    </span>
                  </td>
                  <td>
                    {rule.sentCount}
                    {rule.lastSentAt && <span className="admin-sub">{formatDateTime(rule.lastSentAt)}</span>}
                  </td>
                  <td className="table__actions">
                    <button type="button" className="link" onClick={() => onEdit(rule)}>
                      Edit
                    </button>
                    <button
                      type="button"
                      className="link"
                      disabled={busy === rule.id}
                      onClick={() => void onToggle(rule)}
                    >
                      {rule.isEnabled ? 'Disable' : 'Enable'}
                    </button>
                    <button
                      type="button"
                      className="link"
                      disabled={busy === rule.id}
                      onClick={() => void onDelete(rule)}
                    >
                      Delete
                    </button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </section>

      <section className="panel" aria-labelledby="rule-form-heading">
        <div className="panel__head">
          <h2 id="rule-form-heading">{editing ? 'Edit rule' : 'New rule'}</h2>
          {editing && (
            <button type="button" className="link" onClick={reset}>
              Cancel edit
            </button>
          )}
        </div>

        <form className="admin-form" onSubmit={(event) => void onSubmit(event)}>
          <label className="field">
            <span className="field__label">Name</span>
            <input
              required
              value={form.name}
              onChange={(event) => setForm({ ...form, name: event.target.value })}
              placeholder="Reminder three days before the due date"
            />
          </label>
          <label className="field">
            <span className="field__label">Trigger</span>
            <select
              value={form.trigger}
              onChange={(event) => setForm({ ...form, trigger: event.target.value as EmailTrigger })}
            >
              {triggers.map((trigger) => (
                <option key={trigger.value} value={trigger.value}>
                  {trigger.label} — {trigger.hint}
                </option>
              ))}
            </select>
          </label>
          <label className="field">
            <span className="field__label">Delay (days)</span>
            <input
              type="number"
              min={0}
              max={365}
              value={form.delayDays}
              onChange={(event) => setForm({ ...form, delayDays: Number(event.target.value) })}
            />
          </label>
          <label className="field">
            <span className="field__label">Subject</span>
            <input
              required
              value={form.subject}
              onChange={(event) => setForm({ ...form, subject: event.target.value })}
              placeholder="Your appraisal is due soon"
            />
          </label>
          <label className="field field--wide">
            <span className="field__label">Body</span>
            <textarea
              required
              rows={5}
              value={form.bodyTemplate}
              onChange={(event) => setForm({ ...form, bodyTemplate: event.target.value })}
              placeholder={'Dear {{fullName}},\n\nYour appraisal is due on {{dueDate}}.'}
            />
          </label>
          <label className="checkbox field--wide">
            <input
              type="checkbox"
              checked={form.isEnabled}
              onChange={(event) => setForm({ ...form, isEnabled: event.target.checked })}
            />
            <span>Enabled</span>
          </label>

          <div className="admin-form__actions">
            <button type="submit" className="button" disabled={busy === 'save'}>
              {busy === 'save' ? 'Saving...' : editing ? 'Save rule' : 'Create rule'}
            </button>
          </div>
        </form>
      </section>
    </>
  )
}
