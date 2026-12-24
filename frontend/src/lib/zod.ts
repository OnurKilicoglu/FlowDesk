import { z } from 'zod'

// Zod otherwise probes `new Function`, which the Content-Security-Policy blocks and reports.
// Must run before any schema is built, so import z from here rather than from 'zod'.
z.config({ jitless: true })

export { z }
