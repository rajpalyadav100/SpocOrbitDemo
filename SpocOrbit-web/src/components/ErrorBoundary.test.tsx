import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from '../features/auth/authSlice';
import { PublicLayout } from './PublicLayout';
import { ErrorBoundary } from './ErrorBoundary';

// A page that crashes while `crash.on` is true; the message must never reach the screen.
const crash = { on: true };
function FlakyPage() {
  if (crash.on) throw new Error('DB timeout at SqlConnection.Open (secret stack)');
  return <p>Page content</p>;
}

function renderPublic() {
  const store = configureStore({ reducer: { auth: authReducer } });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={['/flaky']}>
        <Routes>
          <Route element={<PublicLayout />}>
            <Route path="/flaky" element={<FlakyPage />} />
            <Route path="/" element={<p>Home stub</p>} />
          </Route>
        </Routes>
      </MemoryRouter>
    </Provider>,
  );
}

const retryButton = () => screen.getAllByRole('button', { name: 'Try Again' })[1];

// FE-500-001
describe('ErrorBoundary with the 500 fallback', () => {
  beforeEach(() => {
    crash.on = true;
    vi.spyOn(console, 'error').mockImplementation(() => {});
  });
  afterEach(() => vi.restoreAllMocks());

  it('shows the branded 500 page between the shared header and footer, without error details', () => {
    renderPublic();
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('Server Error');
    expect(screen.getByRole('banner')).toBeInTheDocument();
    expect(screen.getByRole('contentinfo')).toBeInTheDocument();
    expect(screen.queryByText(/DB timeout|SqlConnection|stack/)).not.toBeInTheDocument();
  });

  it('keeps the page and shows the generic message when a retry fails, and recovers when one succeeds', () => {
    renderPublic();

    fireEvent.click(retryButton());
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('Server Error');
    expect(screen.getByRole('status')).toHaveTextContent('We’re still having trouble.');

    crash.on = false;
    fireEvent.click(retryButton());
    expect(screen.getByText('Page content')).toBeInTheDocument();
  });

  it('clears the error when the user navigates away', () => {
    renderPublic();
    fireEvent.click(screen.getByRole('link', { name: 'Go to Home' }));
    expect(screen.getByText('Home stub')).toBeInTheDocument();
  });

  it('without a fallback keeps the original generic card', () => {
    render(
      <ErrorBoundary>
        <FlakyPage />
      </ErrorBoundary>,
    );
    expect(screen.getByRole('alert')).toHaveTextContent('Something went wrong');
  });
});
