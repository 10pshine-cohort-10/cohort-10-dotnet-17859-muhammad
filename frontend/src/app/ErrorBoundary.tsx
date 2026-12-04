import { Component, type ReactNode } from 'react'

interface ErrorBoundaryProps {
  children: ReactNode
}

interface ErrorBoundaryState {
  hasError: boolean
}

export class ErrorBoundary extends Component<ErrorBoundaryProps, ErrorBoundaryState>
{
  state: ErrorBoundaryState = { hasError: false }

  static getDerivedStateFromError(): ErrorBoundaryState {
    return { hasError: true }
  }

  componentDidCatch(error: unknown): void {
    console.error('Unhandled UI error', error)
  }

  render() {
    if (this.state.hasError) {
      return (
        <div className="grid min-h-dvh place-items-center px-6">
          <div className="w-full max-w-[420px]">
            <h1 className="text-[26px] font-semibold tracking-[-0.02em]">
              Something went wrong.
            </h1>
            <p className="mt-2 text-sm text-muted">
              The page hit an unexpected error. Your data is safe on the server.
            </p>
            <button
              type="button"
              className={buttonClass}
              onClick={() => window.location.assign('/')}
            >
              Back to today
            </button>
          </div>
        </div>
      )
    }

    return this.props.children
  }
}

const buttonClass =
  'mt-6 inline-flex h-10 items-center rounded-sm border border-line bg-surface px-4 text-sm font-medium text-ink hover:border-line-strong'
