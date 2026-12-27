import { useEffect, useState } from 'react'

export function usePathname(): string {
  const [pathname, setPathname] = useState(() => window.location.pathname)

  useEffect(() => {
    const onPopState = () => setPathname(window.location.pathname)

    window.addEventListener('popstate', onPopState)

    return () => window.removeEventListener('popstate', onPopState)
  }, [])

  return pathname
}

export function navigate(to: string, options: { replace?: boolean } = {}): void {
  if (options.replace) {
    window.history.replaceState(null, '', to)
  } else {
    window.history.pushState(null, '', to)
  }

  window.dispatchEvent(new PopStateEvent('popstate'))
}

export function useQueryParam(name: string): string | null {
  const [value, setValue] = useState(() => new URLSearchParams(window.location.search).get(name))

  useEffect(() => {
    const onPopState = () => setValue(new URLSearchParams(window.location.search).get(name))

    window.addEventListener('popstate', onPopState)

    return () => window.removeEventListener('popstate', onPopState)
  }, [name])

  return value
}
