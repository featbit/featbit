import { StrictMode } from "react"
import { createRoot } from "react-dom/client"

import { App } from "@/app/app"
import { reloadOnChunkLoadError } from "@/lib/reload-on-chunk-error"
import "./index.css"
import "./styles/global-overrides.css"

reloadOnChunkLoadError()

createRoot(document.getElementById("root")!).render(
  <StrictMode>
    <App />
  </StrictMode>
)
