import { useState } from 'react'
import { useAuth } from '../auth/context'
import { ApiError } from '../api/client'

export function SignInPage() {
  const { requestLink } = useAuth()
  const [email, setEmail] = useState('')
  const [status, setStatus] = useState<'idle' | 'sending' | 'sent'>('idle')
  const [message, setMessage] = useState('')
  const [error, setError] = useState('')

  const onSubmit = async (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    setError('')
    setStatus('sending')

    try {
      const confirmation = await requestLink(email.trim())

      setMessage(confirmation)
      setStatus('sent')
    } catch (caught) {
      setStatus('idle')
      setError(caught instanceof ApiError ? caught.message : 'The sign-in link could not be requested.')
    }
  }

  return (
    <div className="auth">
      <section className="auth__card">
        <p className="eyebrow">PMS-2027</p>
        <h1>Sign in</h1>
        <p className="muted">
          Enter your institutional address. We email a single-use link — there is no password to
          remember or reset.
        </p>

        {status === 'sent' ? (
          <div className="notice notice--success" role="status">
            <strong>Check your inbox.</strong>
            <p>{message}</p>
            <p className="muted">
              In development the link is written to the API log instead of being delivered.
            </p>
            <button type="button" className="button button--ghost" onClick={() => setStatus('idle')}>
              Use a different address
            </button>
          </div>
        ) : (
          <form className="stack" onSubmit={onSubmit}>
            <label className="field">
              <span className="field__label">Email address</span>
              <input
                type="email"
                name="email"
                autoComplete="email"
                required
                maxLength={320}
                placeholder="faculty@pms.local"
                value={email}
                onChange={(event) => setEmail(event.target.value)}
              />
            </label>

            {error && (
              <p className="error" role="alert">
                {error}
              </p>
            )}

            <button type="submit" className="button" disabled={status === 'sending'}>
              {status === 'sending' ? 'Sending link...' : 'Email me a sign-in link'}
            </button>
          </form>
        )}

        <p className="auth__hint">
          Seeded accounts: faculty@pms.local, hod@pms.local, dean@pms.local, hr@pms.local,
          vc@pms.local, admin@pms.local
        </p>
      </section>
    </div>
  )
}
