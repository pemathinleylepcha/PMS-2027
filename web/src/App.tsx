import { useEffect, useState } from 'react'
import {
  getAppraisalStates,
  getSystemInfo,
  type AppraisalState,
  type SystemInfo,
} from './api/client'
import './App.css'

type Loadable<T> =
  | { state: 'loading' }
  | { state: 'ready'; data: T }
  | { state: 'error'; message: string }

function App() {
  const [info, setInfo] = useState<Loadable<SystemInfo>>({ state: 'loading' })
  const [states, setStates] = useState<Loadable<AppraisalState[]>>({
    state: 'loading',
  })

  useEffect(() => {
    let cancelled = false

    getSystemInfo()
      .then((data) => !cancelled && setInfo({ state: 'ready', data }))
      .catch(
        (error: unknown) =>
          !cancelled &&
          setInfo({
            state: 'error',
            message: error instanceof Error ? error.message : 'Unknown error',
          }),
      )

    getAppraisalStates()
      .then((data) => !cancelled && setStates({ state: 'ready', data }))
      .catch(
        (error: unknown) =>
          !cancelled &&
          setStates({
            state: 'error',
            message: error instanceof Error ? error.message : 'Unknown error',
          }),
      )

    return () => {
      cancelled = true
    }
  }, [])

  return (
    <main className="shell">
      <header className="masthead">
        <h1>PMS-2027</h1>
        <p>Faculty performance management · dynamic form platform</p>
      </header>

      <section className="panel" aria-labelledby="api-heading">
        <h2 id="api-heading">API status</h2>
        {info.state === 'loading' && <p className="muted">Contacting API…</p>}
        {info.state === 'error' && (
          <p className="error">API unreachable — {info.message}</p>
        )}
        {info.state === 'ready' && (
          <dl className="facts">
            <div>
              <dt>Service</dt>
              <dd>{info.data.name}</dd>
            </div>
            <div>
              <dt>Version</dt>
              <dd>{info.data.version}</dd>
            </div>
            <div>
              <dt>Environment</dt>
              <dd>{info.data.environment}</dd>
            </div>
            <div>
              <dt>Server time (UTC)</dt>
              <dd>{new Date(info.data.serverTimeUtc).toISOString()}</dd>
            </div>
          </dl>
        )}
      </section>

      <section className="panel" aria-labelledby="workflow-heading">
        <h2 id="workflow-heading">Appraisal workflow</h2>
        <p className="muted">
          Served by the API so the UI never duplicates the state machine.
        </p>
        {states.state === 'loading' && <p className="muted">Loading states…</p>}
        {states.state === 'error' && (
          <p className="error">Could not load states — {states.message}</p>
        )}
        {states.state === 'ready' && (
          <table className="states">
            <thead>
              <tr>
                <th scope="col">State</th>
                <th scope="col">Allowed next</th>
              </tr>
            </thead>
            <tbody>
              {states.data.map((state) => (
                <tr key={state.status}>
                  <th scope="row">
                    {state.status}
                    {state.isTerminal && <span className="tag">terminal</span>}
                  </th>
                  <td>
                    {state.nextStates.length > 0 ? (
                      state.nextStates.join(' · ')
                    ) : (
                      <span className="muted">—</span>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </section>
    </main>
  )
}

export default App
