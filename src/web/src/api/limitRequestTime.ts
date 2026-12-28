const REQUEST_TIME_LIMIT_MS = 20_000

/** Gives up a request that gets no answer, which would otherwise hold back every change waiting behind it. */
export const limitRequestTime = () => ({ signal: AbortSignal.timeout(REQUEST_TIME_LIMIT_MS) })
