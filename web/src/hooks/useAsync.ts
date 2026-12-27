import { useCallback, useEffect, useState } from 'react'

export type Loadable<T> =
  | { state: 'loading' }
  | { state: 'ready'; data: T }
  | { state: 'error'; message: string }

export function useAsync<T>(load: () => Promise<T>, deps: readonly unknown[]) {
  const [nonce, setNonce] = useState(0)
  const key = JSON.stringify([...deps, nonce])
  const [entry, setEntry] = useState<{ key: string; result: Loadable<T> }>({
    key: '',
    result: { state: 'loading' },
  })

  const reload = useCallback(() => setNonce((value) => value + 1), [])

  useEffect(() => {
    let cancelled = false

    load()
      .then((data) => {
        if (!cancelled) {
          setEntry({ key, result: { state: 'ready', data } })
        }
      })
      .catch((error: unknown) => {
        if (!cancelled) {
          setEntry({
            key,
            result: {
              state: 'error',
              message: error instanceof Error ? error.message : 'Unknown error',
            },
          })
        }
      })

    return () => {
      cancelled = true
    }
    // key encodes the caller's deps and the reload counter.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [key])

  const result: Loadable<T> = entry.key === key ? entry.result : { state: 'loading' }

  return { result, reload }
}
