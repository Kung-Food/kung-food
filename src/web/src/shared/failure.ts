import { ApiProblem } from '@/api'

export interface Failure {
  kind: 'notFound' | 'problem' | 'unreachable'
  message: string
}

export function toFailure(error: unknown): Failure {
  if (error instanceof ApiProblem) {
    return {
      kind: error.status === 404 ? 'notFound' : 'problem',
      message: error.detail ?? 'Something went wrong. Try again.',
    }
  }
  return { kind: 'unreachable', message: 'Could not reach Kung Food. Check your connection and try again.' }
}
