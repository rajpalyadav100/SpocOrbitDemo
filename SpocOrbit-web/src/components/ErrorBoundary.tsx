import { Component, type ErrorInfo, type ReactNode } from 'react';

/** FE-500-001: what a custom fallback receives. `retry` re-renders the children; `failedRetries` counts retries that threw again. */
export interface ErrorFallbackContext {
  retry: () => void;
  failedRetries: number;
}

interface Props {
  children: ReactNode;
  /** FE-500-001: custom fallback (the branded 500 page). Omitted → the original generic card below. */
  fallback?: (ctx: ErrorFallbackContext) => ReactNode;
  /** FE-500-001: when this changes (e.g. the route's pathname) a caught error is cleared, so navigating away recovers. */
  resetKey?: string;
}

interface State {
  error: Error | null;
  /** True between a retry and the next successful/failed render of the children. */
  retried: boolean;
  failedRetries: number;
}

/// DG-LAUNCH-001 error-state review: without this, any unhandled render error in any page
/// (a null-pointer on an unexpected API shape, a bad prop, etc.) white-screens the whole app with
/// no recovery path — the single worst possible error UX. React only supports this via a class
/// component (no hook equivalent exists).
export class ErrorBoundary extends Component<Props, State> {
  state: State = { error: null, retried: false, failedRetries: 0 };

  static getDerivedStateFromError(error: Error): Partial<State> {
    return { error };
  }

  componentDidCatch(error: Error, info: ErrorInfo) {
    // eslint-disable-next-line no-console
    console.error('Unhandled render error', error, info.componentStack);
    // FE-500-001: a retry that throws again counts as a failed retry (shown as a generic message, never auto-retried).
    if (this.state.retried) this.setState((s) => ({ retried: false, failedRetries: s.failedRetries + 1 }));
  }

  componentDidUpdate(prev: Props) {
    if (prev.resetKey !== this.props.resetKey && (this.state.error || this.state.failedRetries)) {
      this.setState({ error: null, retried: false, failedRetries: 0 });
    } else if (this.state.retried && !this.state.error) {
      // The retry rendered the children successfully: back to a clean state.
      this.setState({ retried: false, failedRetries: 0 });
    }
  }

  private retry = () => {
    this.setState({ error: null, retried: true });
  };

  private handleReload = () => {
    this.setState({ error: null });
    window.location.assign('/');
  };

  render() {
    if (this.state.error) {
      if (this.props.fallback) {
        return this.props.fallback({ retry: this.retry, failedRetries: this.state.failedRetries });
      }
      return (
        <div className="so-error-boundary" role="alert">
          <div className="so-error-boundary__card">
            <h1 className="so-error-boundary__title">Something went wrong</h1>
            <p className="so-text-muted">
              This page hit an unexpected error. Your data is safe — reloading usually fixes it.
            </p>
            {import.meta.env.DEV && (
              <pre className="so-small text-danger text-start" style={{ whiteSpace: 'pre-wrap' }}>
                {this.state.error.message}
              </pre>
            )}
            <button type="button" className="btn so-btn so-btn-primary" onClick={this.handleReload}>
              Reload SpocOrbit
            </button>
          </div>
        </div>
      );
    }

    return this.props.children;
  }
}
