import { useEffect, useRef, useState } from 'react'
import { ApiError } from '../api/client'
import { useAuth } from '../auth/context'
import { navigate, useQueryParam } from '../router'

export function VerifyPage() {
  const { completeSignIn } = useAuth()
  const token = useQueryParam('token')
  const [error, setError] = useState('')
  const started = useRef(false)

  useEffect(() => {
    if (started.current || !token) {
      return
    }

    started.current = true

    completeSignIn(token)
      .then(() => navigate('/dashboard', { replace: true }))
      .catch((caught: unknown) => {
        setError(
          caught instanceof ApiError
            ? caught.message
            : 'This sign-in link could not be verified. It may have expired or already been used.',
        )
      })
  }, [completeSignIn, token])

  const message = token
    ? error
    : 'This sign-in link is missing its token.'

  return (
    <div className="auth">
      <section className="auth__card">
        <p className="eyebrow">PMS-2027</p>
        <h1>{message ? 'Link not accepted' : 'Signing you in'}</h1>

        {message ? (
          <>
            <p className="error" role="alert">
              {message}
            </p>
            <button type="button" className="button" onClick={() => navigate('/sign-in', { replace: true })}>
              Request a new link
            </button>
          </>
        ) : (
          <p className="muted" role="status">
            Verifying your single-use link...
          </p>
        )}
      </section>
    </div>
  )
}
