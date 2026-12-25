const reloadedAtKey = "featbit:chunk-reload-at"
const retryWindowMs = 10_000

// After a deployment, an open tab can still ask for page files from the
// previous build, which no longer exist. Vite reports that as
// `vite:preloadError`; reload once to pick up the new build. If a reload for
// this already happened moments ago, let the error reach the error boundary
// instead of reloading in a loop.
export function reloadOnChunkLoadError() {
  window.addEventListener("vite:preloadError", (event) => {
    try {
      const reloadedAt = Number(sessionStorage.getItem(reloadedAtKey))
      if (reloadedAt && Date.now() - reloadedAt < retryWindowMs) return
      sessionStorage.setItem(reloadedAtKey, String(Date.now()))
    } catch {
      // Without session storage a loop cannot be ruled out, so don't reload.
      return
    }
    event.preventDefault()
    window.location.reload()
  })
}
